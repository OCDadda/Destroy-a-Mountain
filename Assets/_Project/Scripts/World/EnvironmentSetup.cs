using DestroyAMountain.Mountain;
using UnityEngine;
using UnityEngine.Rendering;

namespace DestroyAMountain.World
{
    /// <summary>
    /// Stylized outdoor look built at runtime (sun, trilight ambient, fog, ground, sky fallback),
    /// so the game looks right even in an empty scene. Scene-authored lighting takes precedence
    /// when <see cref="overrideSceneLighting"/> is false.
    /// </summary>
    public sealed class EnvironmentSetup : MonoBehaviour
    {
        public bool overrideSceneLighting = true;
        public Color skyColor = new Color(0.53f, 0.76f, 0.96f);
        public Color equatorColor = new Color(0.72f, 0.80f, 0.86f);
        public Color groundAmbient = new Color(0.36f, 0.33f, 0.30f);
        public Color groundColor = new Color(0.40f, 0.66f, 0.33f);
        public Color sunColor = new Color(1f, 0.95f, 0.85f);

        public Light Sun { get; private set; }

        public void Build(MountainDefinitionData def, Material litTemplate, Material skybox)
        {
            float size = Mathf.Max(def.Width, def.Depth);

            if (overrideSceneLighting)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = skyColor;
                RenderSettings.ambientEquatorColor = equatorColor;
                RenderSettings.ambientGroundColor = groundAmbient;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Color.Lerp(skyColor, Color.white, 0.25f);
                RenderSettings.fogStartDistance = size * 1.2f;
                RenderSettings.fogEndDistance = size * 4.5f;
                if (skybox != null) RenderSettings.skybox = skybox;
            }

            Sun = FindSun();
            if (Sun == null)
            {
                var go = new GameObject("Sun");
                Sun = go.AddComponent<Light>();
                Sun.type = LightType.Directional;
            }
            if (overrideSceneLighting)
            {
                Sun.color = sunColor;
                Sun.intensity = 1.25f;
                Sun.shadows = LightShadows.Soft;
                Sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
                RenderSettings.sun = Sun;
            }

            BuildGround(def, size, litTemplate);
        }

        private static Light FindSun()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) return l;
            return null;
        }

        private void BuildGround(MountainDefinitionData def, float size, Material litTemplate)
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); // has a MeshCollider
            ground.name = "Ground";
            ground.transform.SetParent(transform, false);
            float extent = size * 6f;
            ground.transform.localScale = new Vector3(extent / 10f, 1f, extent / 10f);
            ground.transform.position = new Vector3(def.Width * 0.5f, 0f, def.Depth * 0.5f);
            var r = ground.GetComponent<MeshRenderer>();
            if (litTemplate != null)
            {
                var m = new Material(litTemplate) { name = "GroundMaterial", mainTexture = null, color = groundColor };
                r.sharedMaterial = m;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
