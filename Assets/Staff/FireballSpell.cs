using UnityEngine;

/// <summary>Click to throw a fireball at whatever you are looking at.</summary>
public class FireballSpell : Spell
{
    [Header("Fireball")]
    [Tooltip("Optional: your own fireball effect. Empty = a glowing orange ball is built in code.")]
    public GameObject fireballPrefab;

    [Tooltip("Optional: effect spawned where the fireball hits.")]
    public GameObject impactPrefab;

    public float damage = 15f;
    public float speed = 35f;

    [Tooltip("Seconds between fireballs.")]
    public float cooldown = 0.6f;

    [Tooltip("Size of the placeholder ball.")]
    public float placeholderSize = 0.45f;

    private float nextFireTime;

    void Reset()
    {
        spellName = "Fireball";
        color = new Color(1f, 0.45f, 0.1f, 1f);
    }

    public override void OnCastPressed()
    {
        if (staff == null || Time.time < nextFireTime)
            return;

        nextFireTime = Time.time + cooldown;

        Camera cam = staff.AimCamera;

        if (cam == null)
            return;

        Vector3 origin = staff.CastOrigin;
        Vector3 direction = cam.transform.forward;

        GameObject go;

        if (fireballPrefab != null)
            go = Instantiate(fireballPrefab, origin, Quaternion.LookRotation(direction));
        else
            go = BuildPlaceholderFireball(origin, direction);

        Fireball ball = go.GetComponent<Fireball>();

        if (ball == null)
            ball = go.AddComponent<Fireball>();

        ball.damage = damage;
        ball.speed = speed;
        ball.impactPrefab = impactPrefab;
        ball.Launch(direction, staff.transform.root);
    }

    GameObject BuildPlaceholderFireball(Vector3 origin, Vector3 direction)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Fireball";
        SpellFx.RemoveCollider(go);
        go.transform.position = origin;
        go.transform.rotation = Quaternion.LookRotation(direction);
        go.transform.localScale = Vector3.one * placeholderSize;

        Material material = SpellFx.GetUnlit(new Color(1f, 0.7f, 0.2f, 1f));

        if (material != null)
            go.GetComponent<Renderer>().sharedMaterial = material;

        TrailRenderer trail = go.AddComponent<TrailRenderer>();
        trail.time = 0.3f;
        trail.startWidth = placeholderSize;
        trail.endWidth = 0f;
        trail.startColor = new Color(1f, 0.6f, 0.1f, 0.9f);
        trail.endColor = new Color(1f, 0.2f, 0f, 0f);

        if (material != null)
            trail.sharedMaterial = material;

        return go;
    }
}
