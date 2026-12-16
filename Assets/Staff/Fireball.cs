using UnityEngine;

/// <summary>
/// A fireball in flight. FireballSpell creates and launches these.
/// It flies straight, and every frame checks the path it just travelled, so it can't skip through
/// a target even at high speed. It passes through the force field (the shield has no collider).
/// </summary>
public class Fireball : MonoBehaviour
{
    public float speed = 35f;
    public float damage = 15f;

    [Tooltip("Size of the fireball for hit tests, in meters.")]
    public float radius = 0.25f;

    [Tooltip("Seconds before it fizzles out if it hits nothing.")]
    public float lifetime = 6f;

    [Tooltip("Optional: effect spawned where it hits. Empty = a quick flash.")]
    public GameObject impactPrefab;

    private Vector3 direction = Vector3.forward;
    private Transform ignoreRoot;
    private float age;

    private static readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    public void Launch(Vector3 launchDirection, Transform ownerRoot)
    {
        direction = launchDirection.normalized;
        ignoreRoot = ownerRoot;
        transform.rotation = Quaternion.LookRotation(direction);
    }

    void Update()
    {
        age += Time.deltaTime;

        if (age > lifetime)
        {
            Destroy(gameObject);
            return;
        }

        float stepLength = speed * Time.deltaTime;
        Vector3 from = transform.position;
        Vector3 to = from + direction * stepLength;

        float bestDistance = float.MaxValue;
        Damageable victim = null;
        bool hitSomething = false;

        // Things that can be hurt (the dragon).
        Damageable target;
        float fraction;

        if (Damageable.Raycast(from, to, radius, out target, out fraction))
        {
            victim = target;
            bestDistance = fraction * stepLength;
            hitSomething = true;
        }

        // The world (walls, ground). Triggers and the shooter's own body don't count.
        int count = Physics.SphereCastNonAlloc(from, radius, direction, hitBuffer, stepLength,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hitBuffer[i];

            if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot))
                continue;

            Damageable owner = hit.collider.GetComponentInParent<Damageable>();

            // Never explode on our own side.
            if (owner != null && !owner.hitByPlayerSpells)
                continue;

            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                victim = owner;
                hitSomething = true;
            }
        }

        if (hitSomething)
        {
            Impact(from + direction * bestDistance, victim);
            return;
        }

        transform.position = to;
    }

    void Impact(Vector3 point, Damageable victim)
    {
        if (victim != null)
            victim.TakeDamage(damage);

        if (impactPrefab != null)
        {
            GameObject effect = Instantiate(impactPrefab, point, Quaternion.identity);
            Destroy(effect, 4f);
        }
        else
        {
            SpawnFlash(point);
        }

        Destroy(gameObject);
    }

    // A simple orange flash so hits are visible before real effects are added.
    void SpawnFlash(Vector3 point)
    {
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        SpellFx.RemoveCollider(flash);
        flash.transform.position = point;
        flash.transform.localScale = Vector3.one * 2.5f;

        Material material = SpellFx.GetUnlit(new Color(1f, 0.6f, 0.15f, 0.8f));

        if (material != null)
            flash.GetComponent<Renderer>().sharedMaterial = material;

        Destroy(flash, 0.15f);
    }
}
