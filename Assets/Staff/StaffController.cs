using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The staff. E switches spell. The cast button (left mouse) casts the selected one:
/// click for a fireball, hold for the force field.
/// Put this on the player (or any object), then add the spell scripts next to it.
/// </summary>
public class StaffController : MonoBehaviour
{
    [Header("Spells")]
    [Tooltip("Leave empty to use every Spell script on this object, in the order they appear.")]
    public List<Spell> spells = new List<Spell>();

    [Header("Aiming")]
    [Tooltip("Spells aim where this camera looks. Empty = the main camera.")]
    public Camera aimCamera;

    [Tooltip("Where spells leave the staff. Empty = just in front of and below the camera.")]
    public Transform castPoint;

    public float maxAimDistance = 300f;

    [Header("Input")]
    [Tooltip("Lets you throw a fireball with right mouse even while the shield spell is selected, " +
             "so you can test shooting out through your own shield.")]
    public bool rightClickQuickFireball = true;

    public bool showHud = true;

    public Spell Current { get; private set; }

    private int currentIndex = -1;
    private bool wasHeld;
    private bool suppressUntilRelease;
    private bool externalCastHeld;
    private FireballSpell quickFireball;

    private GUIStyle hudStyle;

    void Start()
    {
        if (spells.Count == 0)
            GetComponents<Spell>(spells);

        spells.RemoveAll(s => s == null);

        foreach (Spell spell in spells)
            spell.Bind(this);

        if (spells.Count == 0)
        {
            Debug.LogWarning("[Staff] No spells found. Add FireballSpell / ForceFieldSpell to this object.", this);
            return;
        }

        Select(0);
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
            NextSpell();

        if (rightClickQuickFireball && mouse != null && mouse.rightButton.wasPressedThisFrame)
        {
            if (quickFireball == null)
                quickFireball = GetComponent<FireballSpell>();

            if (quickFireball != null)
                quickFireball.OnCastPressed();
        }

        bool held = externalCastHeld || (mouse != null && mouse.leftButton.isPressed);

        // After switching spells with the button still down, wait for it to be let go first.
        if (suppressUntilRelease)
        {
            if (!held)
                suppressUntilRelease = false;

            held = false;
        }

        if (Current != null)
        {
            if (held && !wasHeld)
                Current.OnCastPressed();

            if (held)
                Current.OnCastHeld(Time.deltaTime);

            if (!held && wasHeld)
                Current.OnCastReleased();
        }

        wasHeld = held;
    }

    void OnDisable()
    {
        // Never leave a held spell (the shield) switched on.
        if (Current != null && wasHeld)
            Current.OnCastReleased();

        wasHeld = false;
    }

    // --------------------------------------------------------------- spells

    /// <summary>Selects the next spell. Called by the E key; also usable from a UI button.</summary>
    public void NextSpell()
    {
        if (spells.Count == 0)
            return;

        Select((currentIndex + 1) % spells.Count);
    }

    public void Select(int index)
    {
        if (index < 0 || index >= spells.Count)
            return;

        if (Current != null)
        {
            if (wasHeld)
                Current.OnCastReleased();

            Current.OnUnequipped();
        }

        // If the cast button is still down, the new spell must not fire until it is released and pressed again.
        suppressUntilRelease = wasHeld;
        wasHeld = false;

        currentIndex = index;
        Current = spells[index];
        Current.OnEquipped();
    }

    /// <summary>For touch buttons or glasses controllers: tell the staff the cast button is down / up.</summary>
    public void SetCastHeld(bool held)
    {
        externalCastHeld = held;
    }

    // --------------------------------------------------------------- aiming

    public Camera AimCamera
    {
        get { return aimCamera != null ? aimCamera : Camera.main; }
    }

    /// <summary>Where a spell appears: the tip of the staff.</summary>
    public Vector3 CastOrigin
    {
        get
        {
            if (castPoint != null)
                return castPoint.position;

            Camera cam = AimCamera;

            if (cam != null)
            {
                Transform t = cam.transform;
                return t.position + t.forward * 0.6f + t.right * 0.3f - t.up * 0.2f;
            }

            return transform.position + Vector3.up * 1.5f;
        }
    }

    /// <summary>The spot in the world the player is aiming at (the middle of the view).</summary>
    public Vector3 GetAimPoint()
    {
        Camera cam = AimCamera;

        if (cam == null)
            return transform.position + transform.forward * maxAimDistance;

        Vector3 origin = cam.transform.position;
        Vector3 direction = cam.transform.forward;
        Vector3 end = origin + direction * maxAimDistance;
        float best = maxAimDistance;

        Damageable target;
        float fraction;

        if (Damageable.Raycast(origin, end, 0f, out target, out fraction))
            best = fraction * maxAimDistance;

        RaycastHit hit;

        if (Physics.Raycast(origin, direction, out hit, best, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && !hit.collider.transform.IsChildOf(transform.root))
        {
            best = hit.distance;
        }

        return origin + direction * best;
    }

    /// <summary>Direction from the staff tip toward whatever the player is looking at.</summary>
    public Vector3 AimDirectionFrom(Vector3 origin)
    {
        Vector3 toPoint = GetAimPoint() - origin;

        if (toPoint.sqrMagnitude < 4f)
        {
            Camera cam = AimCamera;
            return cam != null ? cam.transform.forward : transform.forward;
        }

        return toPoint.normalized;
    }

    // ------------------------------------------------------------------ hud

    void OnGUI()
    {
        if (!showHud || spells.Count == 0 || !Application.isPlaying)
            return;

        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label);
            hudStyle.fontSize = 28;
            hudStyle.alignment = TextAnchor.MiddleCenter;
            hudStyle.fontStyle = FontStyle.Bold;
        }

        string line = "";

        for (int i = 0; i < spells.Count; i++)
        {
            if (i > 0)
                line += "      ";

            line += i == currentIndex ? "[ " + spells[i].spellName + " ]" : spells[i].spellName;
        }

        Color old = GUI.color;

        GUI.color = Current != null ? Color.Lerp(Color.white, Current.color, 0.7f) : Color.white;
        GUI.Label(new Rect(0f, Screen.height - 120f, Screen.width, 40f), line, hudStyle);

        string second = "E: switch spell     Left mouse: cast";

        if (Current != null && Current.Status.Length > 0)
            second = Current.Status + "     " + second;

        GUI.color = Color.white;
        GUI.Label(new Rect(0f, Screen.height - 80f, Screen.width, 40f), second, hudStyle);

        GUI.color = old;
    }
}
