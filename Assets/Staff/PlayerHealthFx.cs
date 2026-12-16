using UnityEngine;

/// <summary>
/// Makes the player's health visible on the glasses (on-screen GUI doesn't show there):
/// a health bar low in your view, an orange flash when the fire hits you, and when health runs
/// out the view stays tinted (GameFlow shows the YOU DIED screen).
/// DragonBossAI adds this to the player's Damageable automatically.
/// </summary>
[RequireComponent(typeof(Damageable))]
public class PlayerHealthFx : MonoBehaviour
{
    Damageable health;
    Material glow;
    Transform barRoot;
    Transform barFill;
    Material barMaterial;
    Renderer hurtFlash;
    Material hurtMaterial;
    float hurt;
    bool dead;

    void Awake()
    {
        health = GetComponent<Damageable>();
    }

    void OnEnable()
    {
        health.onDamaged.AddListener(OnDamaged);
        health.onDied.AddListener(OnDied);
    }

    void OnDisable()
    {
        health.onDamaged.RemoveListener(OnDamaged);
        health.onDied.RemoveListener(OnDied);
    }

    void OnDestroy()
    {
        if (barRoot != null) Destroy(barRoot.gameObject);
        if (hurtFlash != null) Destroy(hurtFlash.gameObject);
        if (barMaterial != null) Destroy(barMaterial);
        if (hurtMaterial != null) Destroy(hurtMaterial);
    }

    void OnDamaged()
    {
        hurt = 1f;
    }

    void OnDied()
    {
        if (dead)
            return;

        dead = true; // GameFlow shows the YOU DIED / play again screen
    }

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return;

        EnsureVisuals();

        Transform head = cam.transform;

        // Health bar: low in your view, a little left, always facing you.
        barRoot.SetPositionAndRotation(
            head.position + head.forward * 1.5f - head.up * 0.42f - head.right * 0.35f,
            Quaternion.LookRotation(head.forward, head.up));

        float h = health.maxHealth > 0f ? Mathf.Clamp01(health.Health / health.maxHealth) : 0f;
        barFill.localScale = new Vector3(0.4f * h, 0.035f, 1f);
        barFill.localPosition = new Vector3(-0.2f + 0.2f * h, 0f, 0f);
        Color barColor = Color.Lerp(new Color(1f, 0.2f, 0.1f), new Color(0.2f, 1f, 0.35f), h);
        SetColor(barMaterial, barColor * (h < 0.3f ? 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * 10f) : 1f));

        // Orange flash over your view when the fire hits you.
        hurt = Mathf.MoveTowards(hurt, dead ? 0.35f : 0f, Time.unscaledDeltaTime * 2.5f);
        hurtFlash.gameObject.SetActive(hurt > 0.01f);
        hurtFlash.transform.SetPositionAndRotation(head.position + head.forward * 0.6f, Quaternion.LookRotation(head.forward, head.up));
        SetColor(hurtMaterial, new Color(1f, 0.35f, 0.05f) * (0.45f * hurt));
    }

    void EnsureVisuals()
    {
        if (barRoot != null)
            return;

        glow = FindGlowMaterial();

        barRoot = new GameObject("Player Health Bar").transform;

        Transform back = Quad("Back", barRoot, new Color(0.3f, 0.3f, 0.3f), out _);
        back.localScale = new Vector3(0.42f, 0.05f, 1f);
        back.localPosition = new Vector3(0f, 0f, 0.001f);

        barFill = Quad("Fill", barRoot, Color.green, out barMaterial);

        hurtFlash = Quad("Hurt Flash", null, Color.black, out hurtMaterial).GetComponent<Renderer>();
        hurtFlash.transform.localScale = new Vector3(3f, 2f, 1f);
        hurtFlash.gameObject.SetActive(false);
    }

    Transform Quad(string name, Transform parent, Color color, out Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        if (parent != null)
            go.transform.SetParent(parent, false);

        Renderer r = go.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        material = glow != null ? new Material(glow) : SpellFx.MakeUnlit(color);
        if (material != null)
        {
            // A plain white texture, so it's a solid block of colour rather than a soft blob.
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", Texture2D.whiteTexture);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
            SetColor(material, color);
            r.sharedMaterial = material;
        }

        return go.transform;
    }

    static void SetColor(Material m, Color c)
    {
        if (m == null)
            return;
        c.a = 1f;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    // The dragon fire's additive material: it is known to show up on the glasses.
    static Material FindGlowMaterial()
    {
        FireBreathFx fire = FindAnyObjectByType<FireBreathFx>();
        return fire != null ? fire.additiveMaterial : null;
    }
}
