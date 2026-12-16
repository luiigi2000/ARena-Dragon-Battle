using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Viture.XR.Samples.StarterAssets;

/// <summary>
/// VITURE's Quick Actions menu (Home, Record, Stream) normally opens when you look up just 18
/// degrees, which kept happening while watching the dragon. This keeps the menu (you need its Home
/// button to leave the game) but only opens it when you look well up (30 degrees) and hold it there for a moment.
/// </summary>
static class DisableQuickActions
{
    const float LookUpDegrees = 30f;   // VITURE default is 18, which the dragon kept triggering
    const float CloseBelowDegrees = 22f;
    const float HoldSeconds = 1f;      // how long you must keep looking up before it opens

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Apply();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Apply();
    }

    static void Apply()
    {
        foreach (VitureQuickActions menu in Object.FindObjectsByType<VitureQuickActions>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            menu.enabled = true;
            Set(menu, "m_LookUpAngleThreshold", LookUpDegrees);
            Set(menu, "m_LookDownAngleThreshold", CloseBelowDegrees);
            Set(menu, "m_ActivationDelay", HoldSeconds);
        }
    }

    static void Set(VitureQuickActions menu, string field, float value)
    {
        FieldInfo f = typeof(VitureQuickActions).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
        if (f != null)
            f.SetValue(menu, value);
    }
}
