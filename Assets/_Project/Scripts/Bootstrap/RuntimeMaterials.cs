using UnityEngine;

namespace DestroyAMountain.Bootstrap
{
    /// <summary>
    /// Fallback materials when the scene was not prepared by the setup wizard.
    /// In builds, prefer the material assets created by "Destroy a Mountain/Setup Project":
    /// Shader.Find only works for shaders that are included in the build.
    /// </summary>
    public static class RuntimeMaterials
    {
        public static Material Lit()
        {
            var shader = Find("Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit", "Standard");
            var m = new Material(shader) { name = "RuntimeLit" };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.08f);
            return m;
        }

        public static Material Particles()
        {
            var shader = Find("Universal Render Pipeline/Particles/Unlit", "Particles/Standard Unlit", "Sprites/Default");
            return new Material(shader) { name = "RuntimeParticles" };
        }

        public static Material Lines()
        {
            var shader = Find("Sprites/Default", "Universal Render Pipeline/Unlit", "Unlit/Color");
            return new Material(shader) { name = "RuntimeLines" };
        }

        private static Shader Find(params string[] names)
        {
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (s != null) return s;
            }
            Debug.LogWarning("[Materials] None of the shaders were found: " + string.Join(", ", names));
            return Shader.Find("Hidden/InternalErrorShader");
        }
    }
}
