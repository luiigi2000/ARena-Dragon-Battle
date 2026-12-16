using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pair (first time only) and connect to the neckband's wireless debugging, without the command line.
/// The numbers come from Settings > System > Developer options > Wireless debugging on the neckband.
/// </summary>
class ConnectWindow : EditorWindow
{
    string message;
    string pairAddress = "";
    string pairCode = "";
    string connectAddress = "";
    string status = "";

    public static void Open(string message)
    {
        var window = GetWindow<ConnectWindow>(true, "Connect to Glasses");
        window.message = message;
        window.minSize = new Vector2(420, 330);

        string saved = EditorPrefs.GetString(BuildAndInstall.AddressKey, "");
        if (string.IsNullOrEmpty(window.connectAddress))
            window.connectAddress = saved;
        window.Show();
    }

    void OnGUI()
    {
        if (!string.IsNullOrEmpty(message))
            EditorGUILayout.HelpBox(message, MessageType.Warning);

        EditorGUILayout.LabelField("1. Pair (only the first time)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("On the neckband: Wireless debugging > Pair device with pairing code. Type the IP address:port and the code it shows.", MessageType.None);
        pairAddress = EditorGUILayout.TextField("IP address:port", pairAddress);
        pairCode = EditorGUILayout.TextField("Pairing code", pairCode);
        if (GUILayout.Button("Pair"))
            Run(() =>
            {
                var r = BuildAndInstall.RunAdb(adb, "pair " + pairAddress.Trim() + " " + pairCode.Trim(), 20);
                status = r.output.Trim();
                // Pairing uses a different port from connecting, but the IP is the same.
                if (r.output.Contains("Successfully paired") && string.IsNullOrEmpty(connectAddress))
                    connectAddress = pairAddress.Split(':')[0] + ":";
            });

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("2. Connect", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Use the IP address & Port shown at the top of the Wireless debugging screen. The port changes whenever wireless debugging is turned back on.", MessageType.None);
        connectAddress = EditorGUILayout.TextField("IP address:port", connectAddress);
        if (GUILayout.Button("Connect"))
            Run(() =>
            {
                string device = BuildAndInstall.TryConnect(adb, connectAddress.Trim());
                status = device != null
                    ? "Connected to " + device + ". Press Ctrl+Alt+B to build and install."
                    : "Couldn't connect to " + connectAddress + ". Check the IP and port, and that you've paired.";
            });

        if (!string.IsNullOrEmpty(status))
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox(status, MessageType.Info);
        }
    }

    string adb;

    void Run(Action action)
    {
        adb = BuildAndInstall.FindAdb();
        if (adb == null)
            return;

        try
        {
            EditorUtility.DisplayProgressBar("ARena", "Talking to the glasses...", 0.5f);
            action();
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }
}
