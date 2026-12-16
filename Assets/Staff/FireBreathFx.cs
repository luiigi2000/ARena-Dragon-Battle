using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The dragon's fire breath, made to read on see-through glasses: a bright additive stream of
/// flame from the mouth to the players. Started and stopped by DragonBossAI's onFireStart /
/// onFireEnd events. Put it on the same GameObject as DragonBossAI.
///
/// The old Vefects fire under the mouth is switched off: it was built for a small ground fire,
/// was mostly invisible on the glasses, and its thousands of huge overlapping particles caused
/// the frame drops while the dragon breathed fire.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(DragonBossAI))]
public class FireBreathFx : MonoBehaviour
{
    [Tooltip("Additive particle material for the flames (M_DragonFire_Additive).")]
    public Material additiveMaterial;

    [Tooltip("Turn off the original Vefects fire under the mouth. Leave on: it is expensive and hard to see.")]
    public bool disableOriginalFire = true;

    [Tooltip("Stop the flames this many meters short of the players so they don't fill the view.")]
    public float stopShort = 12f;

    [Tooltip("Keep these bright and saturated. Dark colours are invisible on the glasses.")]
    public Color coreColor = new Color(1f, 0.95f, 0.6f);  // yellow-white
    public Color edgeColor = new Color(1f, 0.45f, 0.05f); // bright orange

    [Tooltip("Seconds a flame takes to travel from the mouth to the players.")]
    public float lifetime = 1.2f;
    [Tooltip("Flame size (m) at the mouth.")]
    public float startSize = 4f;
    [Tooltip("Flame size (m) where it reaches the players.")]
    public float endSize = 2.5f;
    [Tooltip("Flames per second. Each one costs fill rate, so raise carefully.")]
    public float rate = 22f;
    [Range(1f, 30f)] public float coneAngle = 4f;

    DragonBossAI dragon;
    Transform mouth;
    ParticleSystem jet;
    ParticleSystem.MainModule jetMain;
    ParticleSystem splash; // flames bursting off the shield wall

    void Awake()
    {
        dragon = GetComponent<DragonBossAI>();
        mouth = dragon.fireEffect != null ? dragon.fireEffect.transform : transform;

        if (disableOriginalFire && dragon.fireEffect != null)
            dragon.fireEffect.gameObject.SetActive(false); // its transform still marks the mouth

        BuildJet();
    }

    void OnEnable()
    {
        dragon.onFireStart.AddListener(StartJet);
        dragon.onFireEnd.AddListener(StopJet);
    }

    void OnDisable()
    {
        dragon.onFireStart.RemoveListener(StartJet);
        dragon.onFireEnd.RemoveListener(StopJet);
        StopJet();
    }

    void OnDestroy()
    {
        if (jet != null)
            Destroy(jet.gameObject);
        if (splash != null)
            Destroy(splash.gameObject);
    }

    void StartJet()
    {
        if (jet == null)
            return;

        AimJet();
        jet.Play();
    }

    void StopJet()
    {
        if (jet != null)
            jet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (splash != null)
            splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void LateUpdate()
    {
        if (jet != null && jet.isEmitting)
            AimJet();
    }

    // Follows the mouth, points at the players and sets the speed so the flames end just short of them.
    void AimJet()
    {
        Vector3 origin = mouth.position;
        Vector3 hitPoint;

        // A raised shield you're facing: the flames go straight into the middle of it and burst off it.
        if (FindShield(origin, out hitPoint))
        {
            Vector3 toWall = hitPoint - origin;
            float distance = toWall.magnitude;
            jet.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(toWall));
            jetMain.startSpeed = Mathf.Max(1f, distance) / lifetime;

            if (splash != null)
            {
                Vector3 back = -toWall / Mathf.Max(0.01f, distance);
                splash.transform.SetPositionAndRotation(hitPoint + back * 0.2f, Quaternion.LookRotation(back));
                if (!splash.isEmitting)
                    splash.Play();
            }
            return;
        }

        Vector3 toTarget = dragon.player != null ? dragon.player.position - origin : mouth.forward * 40f;
        float reach = toTarget.magnitude;

        jet.transform.SetPositionAndRotation(origin, reach > 0.01f ? Quaternion.LookRotation(toTarget) : mouth.rotation);
        jetMain.startSpeed = Mathf.Max(1f, reach - stopShort) / lifetime;

        if (splash != null && splash.isEmitting)
            splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    // The nearest raised shield that blocks fire from 'from', and where the fire hits it.
    static bool FindShield(Vector3 from, out Vector3 hitPoint)
    {
        hitPoint = Vector3.zero;
        float best = float.MaxValue;

        foreach (ForceFieldShield shield in ForceFieldShield.All)
        {
            Vector3 p;
            if (shield != null && shield.TryGetBlockPoint(from, out p))
            {
                float d = (p - from).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    hitPoint = p;
                }
            }
        }

        return best < float.MaxValue;
    }

    void BuildJet()
    {
        Material material = additiveMaterial != null ? additiveMaterial : MakeFallbackMaterial();
        if (material == null)
        {
            Debug.LogWarning("[FireBreathFx] Assign M_DragonFire_Additive to Additive Material.", this);
            return;
        }

        // Not parented to the dragon: its bones are scaled non-uniformly, which would squash the flames.
        GameObject go = new GameObject("Dragon Flame Jet");
        jet = go.AddComponent<ParticleSystem>();
        jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        jetMain = jet.main;
        jetMain.playOnAwake = false;
        jetMain.loop = true;
        jetMain.duration = 1f;
        jetMain.startLifetime = lifetime;
        jetMain.startSize = startSize;
        jetMain.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        jetMain.startColor = new ParticleSystem.MinMaxGradient(coreColor, edgeColor);
        jetMain.simulationSpace = ParticleSystemSimulationSpace.World;
        jetMain.scalingMode = ParticleSystemScalingMode.Local;
        jetMain.maxParticles = Mathf.CeilToInt(rate * lifetime) + 10;

        ParticleSystem.EmissionModule emission = jet.emission;
        emission.rateOverTime = rate;

        ParticleSystem.ShapeModule shape = jet.shape;
        shape.shapeType = ParticleSystemShapeType.Cone; // emits along local +Z
        shape.angle = coneAngle;
        shape.radius = 0.5f;

        // Grows from startSize at the mouth to endSize at the players.
        float endRatio = endSize / Mathf.Max(0.01f, startSize);
        float peak = Mathf.Max(1f, endRatio);
        ParticleSystem.SizeOverLifetimeModule size = jet.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(peak, AnimationCurve.Linear(0f, 1f / peak, 1f, endRatio / peak));

        // Bright the whole way, only fading right at the end. No dark tones.
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(coreColor, 0.3f), new GradientColorKey(edgeColor, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule col = jet.colorOverLifetime;
        col.enabled = true;
        col.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = material;
        psr.maxParticleSize = 0.15f; // each flame covers at most 15% of the screen: big flames up close are what made it lag
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;

        BuildSplash(material);
    }

    // Bright flames spraying out sideways where the fire hits the shield.
    void BuildSplash(Material material)
    {
        GameObject go = new GameObject("Dragon Flame Splash");
        splash = go.AddComponent<ParticleSystem>();
        splash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = splash.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, coreColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 60;

        ParticleSystem.EmissionModule emission = splash.emission;
        emission.rateOverTime = 60f;

        ParticleSystem.ShapeModule shape = splash.shape;
        shape.shapeType = ParticleSystemShapeType.Cone; // sprays back toward the dragon and out to the sides
        shape.angle = 80f;
        shape.radius = 0.3f;

        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(coreColor, 0.4f), new GradientColorKey(edgeColor, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule col = splash.colorOverLifetime;
        col.enabled = true;
        col.color = g;

        ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
        psr.renderMode = ParticleSystemRenderMode.Billboard;
        psr.sharedMaterial = material;
        psr.maxParticleSize = 0.12f;
        psr.shadowCastingMode = ShadowCastingMode.Off;
        psr.receiveShadows = false;
    }

    // Only used if no material is assigned. Sprites/Default is always included in builds.
    static Material MakeFallbackMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        return shader != null ? new Material(shader) : null;
    }

    /// <summary>Configures a URP Particles/Unlit material as Transparent + Additive.</summary>
    public static void SetupUrpAdditive(Material m)
    {
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SoftParticlesEnabled", 0f);
        m.DisableKeyword("_SOFTPARTICLES_ON");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
    }
}
