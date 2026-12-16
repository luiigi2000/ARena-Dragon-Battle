using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes sure M_DragonFire_Additive uses URP's Particles/Unlit shader set to Transparent + Additive.
/// The material file was written by hand outside Unity, so this checks it once the editor loads
/// and fixes it if needed. Safe to delete once the material looks right.
/// </summary>
[InitializeOnLoad]
static class DragonFireMaterialSetup
{
    const string MaterialPath = "Assets/Staff/M_DragonFire_Additive.mat";
    const string ShaderName = "Universal Render Pipeline/Particles/Unlit";

    static DragonFireMaterialSetup()
    {
        EditorApplication.delayCall += Check;
    }

    [MenuItem("Tools/Dragon Fire/Fix Additive Fire Material")]
    static void Check()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        Shader shader = Shader.Find(ShaderName);

        if (material == null || shader == null)
            return;

        bool ok = material.shader == shader &&
                  Mathf.Approximately(material.GetFloat("_Surface"), 1f) &&
                  Mathf.Approximately(material.GetFloat("_Blend"), 2f) &&
                  Mathf.Approximately(material.GetFloat("_DstBlend"), 1f);

        if (ok)
            return;

        Texture texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : null;

        material.shader = shader;
        FireBreathFx.SetupUrpAdditive(material);

        if (texture != null)
            material.SetTexture("_BaseMap", texture);

        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log("[Dragon Fire] Set " + MaterialPath + " to URP Particles/Unlit, Transparent, Additive.", material);
    }
}
