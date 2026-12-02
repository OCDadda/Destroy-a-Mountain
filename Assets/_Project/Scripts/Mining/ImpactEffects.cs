using UnityEngine;

namespace DestroyAMountain.Mining
{
    /// <summary>
    /// Pooled impact VFX: one world-space ParticleSystem for chips and one for dust.
    /// Particles are emitted on demand (no GameObject per effect) and capped by maxParticles,
    /// so even thousands of hits per second cannot grow memory.
    /// </summary>
    public sealed class ImpactEffects : MonoBehaviour
    {
        private ParticleSystem _chips;
        private ParticleSystem _dust;

        /// <summary>0 = off, 1 = low, 2 = high.</summary>
        public int Quality { get; set; } = 2;

        public void Build(Material particleMaterial)
        {
            _chips = Create("Chips", particleMaterial, 600, 0.9f, 1.8f, true);
            _dust = Create("Dust", particleMaterial, 150, 1.4f, -0.05f, false);
        }

        private ParticleSystem Create(string name, Material mat, int max, float lifetime, float gravity, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = max;
            main.startLifetime = lifetime;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, collide ? 0.6f : 0f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(collide ? 1f : 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            color.color = g;

            if (collide)
            {
                var c = ps.collision;
                c.enabled = true;
                c.type = ParticleSystemCollisionType.World;
                c.quality = ParticleSystemCollisionQuality.Low;
                c.bounce = 0.25f;
                c.dampen = 0.4f;
                c.lifetimeLoss = 0.15f;
            }

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }

        public void Hit(Vector3 point, Vector3 normal, Color color, bool destroyed)
        {
            if (Quality <= 0 || _chips == null) return;
            int chips = (destroyed ? 14 : 5) * Quality / 2 + 1;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < chips; i++)
            {
                p.position = point + normal * 0.05f;
                p.velocity = (normal + Random.insideUnitSphere * 0.9f).normalized * Random.Range(2f, 5.5f);
                p.startSize = Random.Range(0.07f, destroyed ? 0.22f : 0.14f);
                p.startColor = Color.Lerp(color, Color.black, Random.Range(0f, 0.25f));
                p.startLifetime = Random.Range(0.5f, 1.1f);
                _chips.Emit(p, 1);
            }
            if (destroyed)
            {
                int dust = 2 * Quality;
                for (int i = 0; i < dust; i++)
                {
                    p.position = point + Random.insideUnitSphere * 0.4f;
                    p.velocity = Random.insideUnitSphere * 0.6f + Vector3.up * 0.4f;
                    p.startSize = Random.Range(0.6f, 1.2f);
                    p.startColor = Color.Lerp(color, new Color(0.85f, 0.82f, 0.76f), 0.6f);
                    p.startLifetime = Random.Range(1f, 1.6f);
                    _dust.Emit(p, 1);
                }
            }
        }

        /// <summary>Big puff used by mass events (explosions, lasers). Cheap: a fixed number of particles.</summary>
        public void Burst(Vector3 point, float radius, Color color)
        {
            if (Quality <= 0 || _dust == null) return;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            int n = 12 * Quality;
            for (int i = 0; i < n; i++)
            {
                p.position = point + Random.insideUnitSphere * radius;
                p.velocity = Random.insideUnitSphere * 2f + Vector3.up * 1.5f;
                p.startSize = Random.Range(radius * 0.3f, radius * 0.7f);
                p.startColor = Color.Lerp(color, new Color(0.9f, 0.88f, 0.82f), 0.5f);
                p.startLifetime = Random.Range(1.2f, 2f);
                _dust.Emit(p, 1);
            }
        }
    }
}
