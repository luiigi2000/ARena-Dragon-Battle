using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Hands;
using System.Collections.Generic;

/// <summary>
/// Start, win and replay screens that show on the glasses: a big glowing title in the distance
/// and two glowing buttons floating within arm's reach that you tap with a fingertip.
///   Start: the game waits, frozen. START or LEAVE GAME.
///   Win: shown a few seconds after the dragon dies. PLAY AGAIN or LEAVE GAME.
///   Lose: shown when the fire kills you; the game freezes. PLAY AGAIN or LEAVE GAME.
/// In the editor: Space (or click) presses the first button, Escape leaves.
/// Playing again reloads the scene and goes straight into the fight.
/// Adds itself to any scene with a dragon, so nothing needs setting up.
/// </summary>
public class GameFlow : MonoBehaviour
{
    enum State { Start, Playing, Won, Lost }

    const float WinDelay = 3.5f;        // seconds to watch the dragon fall first
    const float ButtonDelay = 1f;       // seconds before buttons react, so a stray hand doesn't press them
    const float ButtonDistance = 0.45f; // m in front of your eyes: an easy reach
    const float ButtonDrop = 0.07f;     // m below eye level
    const float ButtonGap = 0.11f;      // m from centre to each button
    const float ButtonWidth = 0.17f, ButtonHeight = 0.075f;

    static bool skipStartScreen; // set when you choose play again

    State state;
    DragonBossAI dragon;
    Damageable dragonHealth;
    Damageable playerHealth;
    float stateTime;          // unscaled time the current screen appeared
    float dragonDiedAt = -1f;
    float fightBanner;        // "FIGHT!" fade

    // Screen layout, fixed in the world where you were looking when it appeared (so you can reach the buttons).
    Vector3 anchorPos;
    Quaternion anchorRot;
    bool anchored;
    float lookedAwaySince = -1f;

    TextMesh title;
    TextMesh subtitle;
    TouchButton primary;   // START / PLAY AGAIN
    TouchButton leave;     // LEAVE GAME
    Material glow;
    Texture2D buttonTexture;

    XRHandSubsystem hands;
    static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AddToScene();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AddToScene();
    }

    static void AddToScene()
    {
        if (FindAnyObjectByType<GameFlow>() != null || FindAnyObjectByType<DragonBossAI>() == null)
            return;

        new GameObject("Game Flow").AddComponent<GameFlow>();
    }

    void Start()
    {
        dragon = FindAnyObjectByType<DragonBossAI>();

        if (skipStartScreen)
        {
            skipStartScreen = false;
            BeginFight();
        }
        else
        {
            Enter(State.Start);
        }
    }

    void OnDestroy()
    {
        if (title != null) Destroy(title.gameObject);
        if (subtitle != null) Destroy(subtitle.gameObject);
        if (primary != null) primary.Destroy();
        if (leave != null) leave.Destroy();
        if (buttonTexture != null) Destroy(buttonTexture);
        Time.timeScale = 1f;
        SetPlayerControls(true);
    }

    void Update()
    {
        FindHealth();

        switch (state)
        {
            case State.Playing:
                if (playerHealth != null && playerHealth.IsDead)
                {
                    Enter(State.Lost);
                }
                else if (dragonHealth != null && dragonHealth.IsDead)
                {
                    if (dragonDiedAt < 0f)
                        dragonDiedAt = Time.unscaledTime;
                    else if (Time.unscaledTime - dragonDiedAt > WinDelay)
                        Enter(State.Won);
                }
                break;

            default:
                UpdateScreenInput();
                break;
        }

        UpdateScreen();
    }

    void UpdateScreenInput()
    {
        if (primary == null)
            return;

        bool ready = Time.unscaledTime - stateTime > ButtonDelay;
        GetFingertips(out Vector3? leftTip, out Vector3? rightTip);

        bool primaryPressed = primary.UpdateTouch(leftTip, rightTip, ready);
        bool leavePressed = leave.UpdateTouch(leftTip, rightTip, ready);

        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (ready && keyboard != null && keyboard.spaceKey.wasPressedThisFrame) primaryPressed = true;
        if (ready && mouse != null && mouse.leftButton.wasPressedThisFrame) primaryPressed = true;
        if (ready && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) leavePressed = true;

        if (primaryPressed)
        {
            if (state == State.Start)
                BeginFight();
            else
                PlayAgain();
        }
        else if (leavePressed)
        {
            Leave();
        }
    }

    void BeginFight()
    {
        state = State.Playing;
        stateTime = Time.unscaledTime;
        Time.timeScale = 1f;
        SetPlayerControls(true);
        fightBanner = 1f;
        anchored = false;
    }

    void Enter(State next)
    {
        state = next;
        stateTime = Time.unscaledTime;
        anchored = false;

        // Start and lose freeze the world; win lets the dragon finish falling.
        Time.timeScale = next == State.Won ? 1f : 0f;
        SetPlayerControls(false);
    }

    void PlayAgain()
    {
        skipStartScreen = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Leave()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // No fireballs or shield while a screen is up.
    void SetPlayerControls(bool on)
    {
        foreach (HandGestureSpellInput input in FindObjectsByType<HandGestureSpellInput>(FindObjectsSortMode.None))
            input.enabled = on;
        foreach (StaffController staff in FindObjectsByType<StaffController>(FindObjectsSortMode.None))
            staff.enabled = on;
    }

    void FindHealth()
    {
        if (dragon == null)
            dragon = FindAnyObjectByType<DragonBossAI>();

        if (dragonHealth == null && dragon != null)
            dragonHealth = dragon.GetComponent<Damageable>();

        if (playerHealth == null && dragon != null)
            playerHealth = dragon.team;
    }

    void GetFingertips(out Vector3? left, out Vector3? right)
    {
        left = right = null;

        if (hands == null || !hands.running)
        {
            subsystems.Clear();
            SubsystemManager.GetSubsystems(subsystems);
            hands = null;
            foreach (XRHandSubsystem s in subsystems)
                if (s.running) { hands = s; break; }
        }

        if (hands == null)
            return;

        left = IndexTip(hands.leftHand);
        right = IndexTip(hands.rightHand);
    }

    // Joint poses are relative to the XR rig, so turn them into world space like the camera.
    Vector3? IndexTip(XRHand hand)
    {
        if (!hand.isTracked || !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose pose))
            return null;

        Camera cam = Camera.main;
        Transform rig = cam != null ? cam.transform.parent : null;
        return rig != null ? rig.TransformPoint(pose.position) : pose.position;
    }

    // ------------------------------------------------------------ screens

    void UpdateScreen()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        EnsureVisuals();

        string big = "", small = "", primaryLabel = "";
        Color color = Color.cyan;
        bool buttons = true;

        switch (state)
        {
            case State.Start:
                big = "DRAGON ARENA";
                small = "Right pinch: fireball      Left pinch: shield\nTap a button with your finger";
                primaryLabel = "START";
                color = new Color(1f, 0.6f, 0.1f);
                break;

            case State.Playing:
                buttons = false;
                fightBanner = Mathf.MoveTowards(fightBanner, 0f, Time.unscaledDeltaTime * 0.8f);
                if (fightBanner > 0f)
                {
                    big = "FIGHT!";
                    color = new Color(1f, 0.6f, 0.1f) * fightBanner;
                }
                break;

            case State.Won:
                big = "YOU WIN!";
                small = "The dragon is defeated";
                primaryLabel = "PLAY AGAIN";
                color = new Color(1f, 0.85f, 0.2f);
                break;

            case State.Lost:
                big = "YOU DIED";
                primaryLabel = "PLAY AGAIN";
                color = new Color(1f, 0.25f, 0.1f);
                break;
        }

        Transform head = cam.transform;
        UpdateAnchor(head);

        bool show = big.Length > 0;
        title.gameObject.SetActive(show);
        subtitle.gameObject.SetActive(show && small.Length > 0);
        primary.SetVisible(buttons);
        leave.SetVisible(buttons);

        if (show)
        {
            // FIGHT! follows your view; the screens stay put in front of you.
            Vector3 basePos = state == State.Playing ? head.position : anchorPos;
            Quaternion rot = state == State.Playing ? Quaternion.LookRotation(head.forward, Vector3.up) : anchorRot;

            title.transform.SetPositionAndRotation(basePos + rot * new Vector3(0f, 0.35f, 3f), rot);
            subtitle.transform.SetPositionAndRotation(basePos + rot * new Vector3(0f, 0.3f, 3f), rot);
            title.text = big;
            title.color = color;
            subtitle.text = small;
            subtitle.color = new Color(0.4f, 0.9f, 1f);
        }

        if (buttons)
        {
            primary.SetLabel(primaryLabel);
            primary.Place(anchorPos + anchorRot * new Vector3(-ButtonGap, -ButtonDrop, ButtonDistance), anchorRot);
            leave.Place(anchorPos + anchorRot * new Vector3(ButtonGap, -ButtonDrop, ButtonDistance), anchorRot);
        }
    }

    // Fix the screen where you're looking. If you look well away from it for a moment, bring it back in front of you.
    void UpdateAnchor(Transform head)
    {
        Quaternion level = Quaternion.LookRotation(Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized + Vector3.forward * 1e-4f, Vector3.up);

        if (!anchored)
        {
            anchorPos = head.position;
            anchorRot = level;
            anchored = true;
            lookedAwaySince = -1f;
            return;
        }

        if (Quaternion.Angle(level, anchorRot) > 45f)
        {
            if (lookedAwaySince < 0f)
                lookedAwaySince = Time.unscaledTime;
            else if (Time.unscaledTime - lookedAwaySince > 0.6f)
                anchored = false;
        }
        else
        {
            lookedAwaySince = -1f;
        }
    }

    void EnsureVisuals()
    {
        if (title != null)
            return;

        title = MakeText("Screen Title", 120, 0.012f, TextAnchor.LowerCenter);
        subtitle = MakeText("Screen Subtitle", 56, 0.007f, TextAnchor.UpperCenter);

        FireBreathFx fire = FindAnyObjectByType<FireBreathFx>();
        glow = fire != null ? fire.additiveMaterial : null;
        buttonTexture = MakeButtonTexture();

        primary = new TouchButton("START", new Color(0.2f, 1f, 0.45f), glow, buttonTexture);
        leave = new TouchButton("LEAVE GAME", new Color(1f, 0.35f, 0.15f), glow, buttonTexture);
    }

    // Bright border, faint fill.
    static Texture2D MakeButtonTexture()
    {
        const int w = 128, h = 56, border = 5;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Button", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                pixels[y * w + x] = new Color32(255, 255, 255, edge < border ? (byte)255 : (byte)55);
            }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    static TextMesh MakeText(string name, int size, float charSize, TextAnchor anchor)
    {
        GameObject go = new GameObject(name);
        TextMesh t = go.AddComponent<TextMesh>();
        t.fontSize = size;
        t.characterSize = charSize;
        t.anchor = anchor;
        t.alignment = TextAlignment.Center;
        t.richText = true;

        Font font = null;
        try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        if (font == null)
            try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
        if (font != null)
        {
            t.font = font;
            go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        go.SetActive(false);
        return t;
    }

    /// <summary>A glowing panel with a label that you press by pushing a fingertip into it.</summary>
    class TouchButton
    {
        readonly GameObject root;
        readonly TextMesh label;
        readonly Material material;
        readonly Color color;
        bool wasTouched = true; // a finger has to arrive, not already be there
        float pressedFlash;

        public TouchButton(string text, Color color, Material glow, Texture2D texture)
        {
            this.color = color;
            root = new GameObject("Button " + text);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(root.transform, false);
            quad.transform.localScale = new Vector3(ButtonWidth, ButtonHeight, 1f);
            Renderer r = quad.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            material = glow != null ? new Material(glow) : SpellFx.MakeUnlit(color);
            if (material != null)
            {
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
                if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
                r.sharedMaterial = material;
            }

            label = MakeText("Label", 60, 0.0032f, TextAnchor.MiddleCenter);
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 0f, -0.002f);
            label.text = text;
            label.color = Color.white;
            label.gameObject.SetActive(true);

            root.SetActive(false);
        }

        public void SetLabel(string text)
        {
            if (label.text != text)
                label.text = text;
        }

        public void SetVisible(bool visible)
        {
            if (root.activeSelf != visible)
            {
                root.SetActive(visible);
                wasTouched = true;
            }
        }

        public void Place(Vector3 position, Quaternion rotation)
        {
            root.transform.SetPositionAndRotation(position, rotation);
        }

        // Returns true on the frame a fingertip pushes into the button.
        public bool UpdateTouch(Vector3? leftTip, Vector3? rightTip, bool ready)
        {
            float nearest = float.MaxValue;
            bool touched = Touching(leftTip, ref nearest) | Touching(rightTip, ref nearest);
            bool pressed = touched && !wasTouched && ready;
            wasTouched = touched;

            if (pressed)
                pressedFlash = 1f;
            pressedFlash = Mathf.MoveTowards(pressedFlash, 0f, Time.unscaledDeltaTime * 3f);

            // Brighter as your finger gets close, white flash when pressed.
            float hover = Mathf.Clamp01(1f - (nearest - 0.02f) / 0.15f);
            Color c = color * (0.7f + 0.8f * hover) + Color.white * pressedFlash;
            c.a = 1f;
            if (material != null)
            {
                if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", c);
                if (material.HasProperty("_Color")) material.SetColor("_Color", c);
            }

            return pressed;
        }

        bool Touching(Vector3? tip, ref float nearest)
        {
            if (!tip.HasValue || !root.activeInHierarchy)
                return false;

            Vector3 local = root.transform.InverseTransformPoint(tip.Value);
            float outside = Mathf.Max(0f, Mathf.Abs(local.x) - ButtonWidth * 0.5f) + Mathf.Max(0f, Mathf.Abs(local.y) - ButtonHeight * 0.5f);
            nearest = Mathf.Min(nearest, outside + Mathf.Abs(local.z));

            // On the panel (with a little slack), from 4 cm in front to 6 cm behind it.
            return Mathf.Abs(local.x) < ButtonWidth * 0.5f + 0.015f &&
                   Mathf.Abs(local.y) < ButtonHeight * 0.5f + 0.015f &&
                   local.z > -0.04f && local.z < 0.06f;
        }

        public void Destroy()
        {
            if (material != null) Object.Destroy(material);
            if (root != null) Object.Destroy(root);
        }
    }
}
