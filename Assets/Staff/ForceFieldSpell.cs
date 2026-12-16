using UnityEngine;

/// <summary>
/// Hold the cast button to keep a force field up around you and your team. Let go and it drops.
/// The dragon's fire wears it down, and it breaks if it takes too much.
/// Fireballs fired from inside pass straight through it.
/// </summary>
public class ForceFieldSpell : Spell
{
    [Header("Force field")]
    [Tooltip("Optional: a ForceFieldShield you set up yourself. Empty = one is created for you.")]
    public ForceFieldShield shield;

    [Tooltip("Dome material (M_ShieldRim): a glowing rim that shows up on the see-through glasses.")]
    public Material shieldMaterial;

    [Tooltip("Dome size in meters. Big enough to cover everyone standing together.")]
    public float radius = 3.5f;

    [Tooltip("How much fire it can take before it breaks.")]
    public float shieldHealth = 100f;

    public float regenPerSecond = 15f;

    [Tooltip("Seconds it can't be raised after breaking.")]
    public float brokenLockSeconds = 6f;

    void Reset()
    {
        spellName = "Force Field";
        color = new Color(0.3f, 0.75f, 1f, 1f);
    }

    public override string Status
    {
        get
        {
            if (shield == null)
                return "Shield ready";

            if (shield.IsBroken)
                return "Shield BROKEN " + Mathf.CeilToInt(shield.BrokenSecondsLeft) + "s";

            return "Shield " + Mathf.RoundToInt(shield.Health01 * 100f) + "%";
        }
    }

    public override void OnCastPressed()
    {
        EnsureShield();
        shield.Raise();
    }

    public override void OnCastHeld(float deltaTime)
    {
        EnsureShield();

        // Still holding after it broke and came back: put it straight up again.
        if (!shield.IsUp && !shield.IsBroken)
            shield.Raise();
    }

    public override void OnCastReleased()
    {
        if (shield != null)
            shield.Lower();
    }

    public override void OnUnequipped()
    {
        if (shield != null)
            shield.Lower();
    }

    void OnDisable()
    {
        if (shield != null)
            shield.Lower();
    }

    void EnsureShield()
    {
        if (shield == null)
        {
            GameObject go = new GameObject("Force Field Shield");
            shield = go.AddComponent<ForceFieldShield>();
            shield.radius = radius;
            shield.maxHealth = shieldHealth;
            shield.regenPerSecond = regenPerSecond;
            shield.brokenLockSeconds = brokenLockSeconds;
            shield.ResetHealth();

            if (shieldMaterial != null)
                shield.SetMaterial(shieldMaterial);
        }

        if (shield.follow == null && staff != null && staff.AimCamera != null)
            shield.follow = staff.AimCamera.transform;
    }
}
