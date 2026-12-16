using System.Collections.Generic;
using UnityEngine;

/// <summary>Small helpers for the placeholder visuals (spheres) the spells build in code.</summary>
public static class SpellFx
{
    private static readonly Dictionary<Color, Material> shared = new Dictionary<Color, Material>();

    /// <summary>A new flat, see-through-capable material. Use when you will change its colour.</summary>
    public static Material MakeUnlit(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");

        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        if (shader == null)
            return null;

        Material material = new Material(shader);
        material.color = color;
        return material;
    }

    /// <summary>
    /// A shared material for this colour, made once and reused, so fireballs and flashes don't
    /// create (and leak) a new material every time. Don't change its colour.
    /// </summary>
    public static Material GetUnlit(Color color)
    {
        Material material;

        if (!shared.TryGetValue(color, out material) || material == null)
        {
            material = MakeUnlit(color);
            shared[color] = material;
        }

        return material;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        shared.Clear();
    }

    /// <summary>Primitives come with a collider. Placeholder visuals must not have one, or they push the player around.</summary>
    public static void RemoveCollider(GameObject go)
    {
        Collider collider = go.GetComponent<Collider>();

        if (collider != null)
            Object.Destroy(collider);
    }
}
