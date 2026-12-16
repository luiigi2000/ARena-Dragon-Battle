using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// One click: builds the APK, installs it on the VITURE neckband over wireless debugging, and starts the game.
/// Menu: ARena > Build and Install to Glasses (Ctrl+Alt+B).
///
/// Finding the neckband, in order: a device adb is already connected to, the neckband's wireless
/// debugging service found on the network (adb mdns), then the last address you connected to.
/// If none works, the Connect window opens so you can pair or type the address once.
/// </summary>
static class BuildAndInstall
{
    public const string AddressKey = "ARena.AdbAddress";
    const string ApkPath = "Builds/ARena.apk"; // relative to the project folder

    [MenuItem("ARena/Build and Install to Glasses %&b", priority = 0)]
    static void BuildAndInstallToGlasses()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            EditorUtility.DisplayDialog("ARena", "Switch the platform to Android in File > Build Settings first.", "OK");
            return;
        }

        string adb = FindAdb();
        if (adb == null)
            return;

        if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        string device;
        try
        {
            EditorUtility.DisplayProgressBar("ARena", "Looking for the glasses...", 0f);
            device = FindDevice(adb);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        if (device == null)
        {
            string list = RunAdb(adb, "devices", 15).output.Trim();
            Debug.LogWarning("[Build] Couldn't reach the glasses. adb devices:\n" + list);
            ConnectWindow.Open("Couldn't reach the glasses. Check Wireless debugging is on, then pair or connect below, and press Ctrl+Alt+B again.");
            return;
        }

        if (!BuildApk())
            return;

        try
        {
            string apk = Path.GetFullPath(ApkPath);
            EditorUtility.DisplayProgressBar("ARena", "Installing on the glasses (" + device + ")...", 0.5f);
            var install = RunAdb(adb, "-s " + device + " install -r \"" + apk + "\"", 300);
            if (install.code != 0 || !install.output.Contains("Success"))
            {
                Debug.LogError("[Build] Install failed:\n" + install.output);
                EditorUtility.ClearProgressBar();
                EditorUtility.DisplayDialog("ARena", "Install failed:\n\n" + install.output.Trim(), "OK");
                return;
            }

            EditorUtility.DisplayProgressBar("ARena", "Starting the game...", 0.9f);
            string package = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
            RunAdb(adb, "-s " + device + " shell am force-stop " + package, 15);
            RunAdb(adb, "-s " + device + " shell monkey -p " + package + " -c android.intent.category.LAUNCHER 1", 15);

            Debug.Log("[Build] Installed and started " + package + " on " + device + ".");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    [MenuItem("ARena/Connect to Glasses...", priority = 1)]
    static void OpenConnectWindow()
    {
        ConnectWindow.Open(null);
    }

    static bool BuildApk()
    {
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            string active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (string.IsNullOrEmpty(active))
            {
                EditorUtility.DisplayDialog("ARena", "Add your scene in File > Build Settings first.", "OK");
                return false;
            }
            scenes = new[] { active };
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ApkPath)));
        EditorUserBuildSettings.buildAppBundle = false; // an .apk, not an .aab

        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });

        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError("[Build] Build " + report.summary.result + " with " + report.summary.totalErrors + " errors. See the Console above.");
            return false;
        }

        Debug.Log("[Build] Built " + ApkPath + " (" + string.Join(", ", scenes) + ") in " + report.summary.totalTime.TotalSeconds.ToString("0") + " s.");
        return true;
    }

    static string FindDevice(string adb)
    {
        // 1. Already connected.
        string ready = ReadyDevices(adb).FirstOrDefault();
        if (ready != null)
            return ready;

        // 2. The neckband advertises its wireless debugging port on the network (the port changes
        //    every time wireless debugging is switched on, so this saves typing it).
        foreach (string address in MdnsConnectAddresses(adb))
        {
            string device = TryConnect(adb, address);
            if (device != null)
                return device;
        }

        // 3. The last address that worked.
        string saved = EditorPrefs.GetString(AddressKey, "");
        return string.IsNullOrEmpty(saved) ? null : TryConnect(adb, saved);
    }

    public static string TryConnect(string adb, string address)
    {
        RunAdb(adb, "connect " + address, 15);
        if (!ReadyDevices(adb).Contains(address))
            return null;

        EditorPrefs.SetString(AddressKey, address);
        return address;
    }

    static string[] MdnsConnectAddresses(string adb)
    {
        var result = RunAdb(adb, "mdns services", 10);
        return result.output.Split('\n')
            .Where(l => l.Contains("_adb-tls-connect"))
            .Select(l => Regex.Match(l, @"\d+\.\d+\.\d+\.\d+:\d+"))
            .Where(m => m.Success)
            .Select(m => m.Value)
            .Distinct()
            .ToArray();
    }

    static string[] ReadyDevices(string adb)
    {
        return RunAdb(adb, "devices", 15).output.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.EndsWith("\tdevice") || l.EndsWith(" device"))
            .Select(l => l.Split('\t', ' ')[0])
            .ToArray();
    }

    // Your own adb (the one you use from cmd) if it's there, otherwise the one in Unity's Android module.
    static readonly string[] OwnAdbPaths =
    {
        @"C:\Users\zacha\OneDrive\Documents\platform-tools(ADB)\platform-tools\adb.exe",
    };

    public static string FindAdb()
    {
        foreach (string own in OwnAdbPaths)
            if (File.Exists(own))
                return own;

        string sdk = null;
        Type settings = Type.GetType("UnityEditor.Android.AndroidExternalToolsSettings, UnityEditor.Android.Extensions");
        if (settings != null)
            sdk = settings.GetProperty("sdkRootPath")?.GetValue(null) as string;

        if (string.IsNullOrEmpty(sdk))
            sdk = EditorPrefs.GetString("AndroidSdkRoot", "");

        string adb = string.IsNullOrEmpty(sdk) ? null : Path.Combine(sdk, "platform-tools", Application.platform == RuntimePlatform.WindowsEditor ? "adb.exe" : "adb");
        if (adb == null || !File.Exists(adb))
        {
            EditorUtility.DisplayDialog("ARena", "Couldn't find adb. Expected it at:\n" + OwnAdbPaths[0], "OK");
            return null;
        }
        return adb;
    }

    public static (int code, string output) RunAdb(string adb, string args, int timeoutSeconds)
    {
        var psi = new ProcessStartInfo(adb, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        using (Process p = Process.Start(psi))
        {
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutSeconds * 1000))
            {
                try { p.Kill(); } catch { }
                return (-1, "adb " + args + " timed out");
            }
            return (p.ExitCode, stdout.Result + stderr.Result);
        }
    }
}
