using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A big glowing barrier wall that appears in front of you while the shield is held up.
/// It turns with your head so it stays between you and whatever you face. The dragon's fire hits
/// it instead of the team and wears it down; when its health runs out it breaks and can't be
/// raised again for a few seconds. It has no collider, so your own fireballs pass straight through.
/// ForceFieldSpell raises and lowers it.
/// </summary>
public class ForceFieldShield : MonoBehaviour
{
    /// <summary>All shields in the scene (the dragon checks these to see if its fire is blocked).</summary>
    public static readonly List<ForceFieldShield> All = new List<ForceFieldShield>();

    // Sized to fit inside the glasses' view (about 40 x 23 degrees) so you can see all four edges.
    [Header("Barrier size")]
    [Tooltip("How far in front of your eyes the wall stands (m).")]
    public float wallDistance = 6.5f;
    [Tooltip("Wall width (m).")]
    public float wallWidth = 3.4f;
    [Tooltip("Wall height (m). Most of it is below eye level so it covers your body too.")]
    public float wallHeight = 3.3f;
    [Tooltip("How much of the wall is above eye level (m).")]
    public float wallAboveEyes = 1.3f;
    [Tooltip("How fast the wall swings round to follow your head.")]
    public float turnSpeed = 8f;

    [HideInInspector] public float radius = 3.5f; // old dome size, kept so ForceFieldSpell still compiles

    [Header("Strength")]
    public float maxHealth = 100f;

    [Header("Recovery")]
    [Tooltip("Health regained per second while the shield is lowered and not being hit.")]
    public float regenPerSecond = 15f;

    [Tooltip("Seconds after the last hit before it starts recovering.")]
    public float regenDelay = 1.5f;

    [Tooltip("Seconds it can't be raised after breaking. Then it comes back at full health.")]
    public float brokenLockSeconds = 6f;

    [Header("Look")]
    public Color wallColor = new Color(0.25f, 0.8f, 1f, 1f);         // bright cyan
    public Color wallDamagedColor = new Color(1f, 0.35f, 0.15f, 1f); // bright orange-red

    [Tooltip("Barrier material (M_ShieldRim). Empty = a plain one.")]
    public Material shieldMaterial;

    [Header("Position")]
    [Tooltip("The wall stands in front of this (set automatically to the player's camera).")]
    public Transform follow;

    [Header("Events")]
    public UnityEvent onBroken = new UnityEvent();
    public UnityEvent onRestored = new UnityEvent();

    public float Health { get; private set; }
    public bool IsUp { get; private set; }
    public bool IsBroken { get; private set; }

    public float Health01
    {
        get { return maxHealth > 0f ? Mathf.Clamp01(Health / maxHealth) : 0f; }
    }

    public float BrokenSecondsLeft
    {
        get { return IsBroken ? Mathf.Max(0f, brokenUntil - Time.time) : 0f; }
    }

    private GameObject visual;
    private MeshRenderer visualRenderer;
    private Mesh mesh;
    private Material ownedMaterial;
    private Texture2D wallTexture;
    private float brokenUntil;
    private float lastHitTime = -100f;
    private float flash;
    private float lastBlockTime = -100f;
    private float appear;
    private Vector4 builtFor; // size the mesh was built for, so it rebuilds if you change it

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        All.Clear();
    }

    void Awake()
    {
        Health = maxHealth;
        BuildVisual();
    }

    void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
        IsUp = false;

        if (visual != null)
            visual.SetActive(false);
    }

    void OnDestroy()
    {
        if (ownedMaterial != null) Destroy(ownedMaterial);
        if (wallTexture != null) Destroy(wallTexture);
        if (mesh != null) Destroy(mesh);
    }

    /// <summary>Call after changing maxHealth from code.</summary>
    public void ResetHealth()
    {
        Health = maxHealth;
    }

    /// <summary>Puts the shield up. Returns false if it is broken.</summary>
    public bool Raise()
    {
        if (IsBroken)
            return false;

        if (!IsUp)
        {
            IsUp = true;
            appear = 0f;
            SnapToHead(); // appear straight in front, not swinging in from where it was last
        }

        if (visual != null)
            visual.SetActive(true);

        return true;
    }

    public void Lower()
    {
        IsUp = false;

        if (visual != null)
            visual.SetActive(false);
    }

    /// <summary>The dragon's fire calls this. Does nothing if the shield isn't up.</summary>
    public void TakeDamage(float amount)
    {
        if (!IsUp || amount <= 0f)
            return;

        Health -= amount;
        lastHitTime = Time.time;
        lastBlockTime = Time.time;
        flash = 1f;

        if (Health <= 0f)
            Break();
    }

    /// <summary>
    /// Is fire coming from 'from' blocked? It is whenever the wall is up and you are facing the
    /// fire (within the wall's width plus some leeway), whatever height the dragon is at.
    /// distance is how far the fire travels before it hits the wall.
    /// </summary>
    public bool Intercepts(Vector3 from, Vector3 to, out float distance)
    {
        distance = 0f;
        Vector3 point;

        if (!TryGetBlockPoint(from, out point))
            return false;

        distance = Vector3.Distance(from, point);
        return true;
    }

    /// <summary>Where on the wall fire from 'from' hits it: on the wall, in line with the fire, at chest height.</summary>
    public bool TryGetBlockPoint(Vector3 from, out Vector3 point)
    {
        point = Vector3.zero;

        if (!IsUp)
            return false;

        Vector3 local = transform.InverseTransformPoint(from);
        if (local.x * local.x + local.z * local.z <= wallDistance * wallDistance)
            return false; // already inside the wall

        float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        if (Mathf.Abs(angle) > HalfArcDegrees + 12f)
            return false;

        float clamped = Mathf.Clamp(angle, -HalfArcDegrees, HalfArcDegrees) * Mathf.Deg2Rad;
        float y = wallAboveEyes - wallHeight * 0.4f;
        point = transform.TransformPoint(new Vector3(Mathf.Sin(clamped) * wallDistance, y, Mathf.Cos(clamped) * wallDistance));
        return true;
    }

    /// <summary>True while the dragon's fire is hitting it.</summary>
    public bool IsBlocking
    {
        get { return IsUp && Time.time - lastBlockTime < 0.15f; }
    }

    float HalfArcDegrees
    {
        get { return Mathf.Min(80f, wallWidth * 0.5f / Mathf.Max(0.1f, wallDistance) * Mathf.Rad2Deg); }
    }

    void Break()
    {
        Health = 0f;
        IsBroken = true;
        brokenUntil = Time.time + brokenLockSeconds;
        Lower();

        if (onBroken != null)
            onBroken.Invoke();
    }

    void Update()
    {
        if (IsBroken)
        {
            if (Time.time >= brokenUntil)
            {
                IsBroken = false;
                Health = maxHealth;

                if (onRestored != null)
                    onRestored.Invoke();
            }
        }
        else if (!IsUp && Health < maxHealth && Time.time - lastHitTime >= regenDelay)
        {
            Health = Mathf.Min(maxHealth, Health + regenPerSecond * Time.deltaTime);
        }
    }

    void LateUpdate()
    {
        if (!IsUp)
            return;

        // Stand at the eyes, facing where the head faces (level, so looking up or down doesn't tilt it).
        Transform head = Head;
        if (head != null)
        {
            transform.position = head.position;
            Quaternion target = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        if (builtFor != SizeKey)
            BuildMesh();

        UpdateLook();
    }

    Vector4 SizeKey
    {
        get { return new Vector4(wallDistance, wallWidth, wallHeight, wallAboveEyes); }
    }

    Transform Head
    {
        get
        {
            if (follow != null)
                return follow;

            Camera cam = Camera.main;
            return cam != null ? cam.transform : null;
        }
    }

    void SnapToHead()
    {
        Transform head = Head;
        if (head != null)
            transform.SetPositionAndRotation(head.position, Quaternion.Euler(0f, head.eulerAngles.y, 0f));
    }

    // ----------------------------------------------------------------- look

    void BuildVisual()
    {
        visual = new GameObject("Shield Barrier");
        visual.transform.SetParent(transform, false);
        visual.AddComponent<MeshFilter>();
        visualRenderer = visual.AddComponent<MeshRenderer>();
        visualRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        visualRenderer.receiveShadows = false;

        wallTexture = MakeWallTexture();
        BuildMesh();
        ApplyMaterial();
        visual.SetActive(false);
    }

    // A curved panel round the eyes, wallDistance away.
    void BuildMesh()
    {
        const int columns = 24;
        float halfArc = HalfArcDegrees * Mathf.Deg2Rad;
        float top = wallAboveEyes;
        float bottom = wallAboveEyes - wallHeight;

        var vertices = new Vector3[(columns + 1) * 2];
        var uvs = new Vector2[vertices.Length];
        var colors = new Color[vertices.Length];
        var triangles = new int[columns * 6];

        for (int i = 0; i <= columns; i++)
        {
            float u = i / (float)columns;
            float angle = Mathf.Lerp(-halfArc, halfArc, u);
            float x = Mathf.Sin(angle) * wallDistance;
            float z = Mathf.Cos(angle) * wallDistance;

            vertices[i * 2] = new Vector3(x, bottom, z);
            vertices[i * 2 + 1] = new Vector3(x, top, z);
            uvs[i * 2] = new Vector2(u, 0f);
            uvs[i * 2 + 1] = new Vector2(u, 1f);
            colors[i * 2] = colors[i * 2 + 1] = Color.white;
        }

        for (int i = 0; i < columns; i++)
        {
            int v = i * 2;
            int t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v + 2; triangles[t + 4] = v + 1; triangles[t + 5] = v + 3;
        }

        if (mesh == null)
        {
            mesh = new Mesh { name = "Shield Barrier" };
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        mesh.Clear();
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.colors = colors;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();

        builtFor = SizeKey;
    }

    // A classic shield shape (flat top with rounded corners, sides curving in to a point at the
    // bottom): bright border, grid lines, faint fill. Additive, so the alpha is the brightness.
    static Texture2D MakeWallTexture()
    {
        const int w = 256, h = 256, cell = 32, line = 2;
        const float border = 0.035f;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Shield Barrier", wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                byte a = 0;

                if (InsideShield(u, v, 0f))
                {
                    bool grid = x % cell < line || y % cell < line;
                    a = !InsideShield(u, v, border) ? (byte)255 : grid ? (byte)140 : (byte)45;
                }

                pixels[y * w + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    // u across 0..1, v up 0..1. inset shrinks the shape, for drawing the border.
    static bool InsideShield(float u, float v, float inset)
    {
        float dx = Mathf.Abs(u - 0.5f);
        float top = 1f - inset;
        float shoulder = 0.5f; // below here the sides curve in to the point
        float halfWidth;

        if (v > top || v < inset * 2.5f)
            return false;

        if (v >= shoulder)
        {
            halfWidth = 0.5f - inset;

            // Rounded top corners.
            float r = 0.12f;
            float cx = halfWidth - r, cy = top - r;
            if (dx > cx && v > cy)
                return (dx - cx) * (dx - cx) + (v - cy) * (v - cy) <= r * r;
        }
        else
        {
            float t = v / shoulder; // 0 at the point, 1 at the shoulder
            halfWidth = 0.5f * Mathf.Sqrt(1f - (1f - t) * (1f - t)) - inset;
        }

        return dx <= halfWidth;
    }

    /// <summary>Use a different barrier material (ForceFieldSpell calls this right after creating the shield).</summary>
    public void SetMaterial(Material material)
    {
        shieldMaterial = material;
        ApplyMaterial();
    }

    void ApplyMaterial()
    {
        if (visualRenderer == null)
            return;

        bool useAsset = shieldMaterial != null && shieldMaterial.shader != null && shieldMaterial.shader.isSupported;
        if (shieldMaterial != null && !useAsset)
            Debug.LogWarning("[Shield] The barrier material's shader isn't supported here, so a plain one is used.", this);

        Material material = useAsset ? new Material(shieldMaterial) : SpellFx.MakeUnlit(wallColor);
        if (material == null)
            return;

        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", wallTexture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", wallTexture);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f); // visible from both sides

        if (ownedMaterial != null)
            Destroy(ownedMaterial);

        ownedMaterial = material;
        visualRenderer.sharedMaterial = material;
    }

    void UpdateLook()
    {
        if (ownedMaterial == null)
            return;

        appear = Mathf.MoveTowards(appear, 1f, Time.deltaTime / 0.15f);
        flash = Mathf.MoveTowards(flash, 0f, 4f * Time.deltaTime);

        // Cyan when healthy, shifting to orange-red as it takes damage, with a gentle pulse.
        Color c = Color.Lerp(wallDamagedColor, wallColor, Health01);
        c *= (0.85f + 0.15f * Mathf.Sin(Time.time * 6f)) * appear;

        // While it's blocking fire: blazing white-hot, flickering fast, so you can see it working.
        if (IsBlocking)
        {
            float flicker = 0.75f + 0.25f * Mathf.Sin(Time.time * 40f);
            c = Color.Lerp(c, Color.white, 0.55f) * (2.2f * flicker);
        }
        else
        {
            c += Color.white * flash * 0.8f;
        }
        c.a = 1f;

        if (ownedMaterial.HasProperty("_BaseColor")) ownedMaterial.SetColor("_BaseColor", c);
        if (ownedMaterial.HasProperty("_Color")) ownedMaterial.SetColor("_Color", c);
    }
}
