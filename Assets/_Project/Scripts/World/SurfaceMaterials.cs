using System.Collections.Generic;
using Joak.Core;
using UnityEngine;

namespace Joak.World
{
    /// <summary>Renk başına tek bir paylaşılan URP Lit malzeme.</summary>
    public static class SurfaceMaterials
    {
        private static readonly Dictionary<(Color, float, float), Material> cache =
            new Dictionary<(Color, float, float), Material>();

        public static Material Get(Color color, float smoothness = 0.12f, float metallic = 0f)
        {
            var key = (color, smoothness, metallic);
            if (cache.TryGetValue(key, out Material material) && material != null) return material;

            Material template = GameManager.Instance != null && GameManager.Instance.Bindings != null
                ? GameManager.Instance.Bindings.surfaceMaterial
                : null;
            material = template != null
                ? new Material(template)
                : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = color;
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.enableInstancing = true;
            cache[key] = material;
            return material;
        }
    }
}
