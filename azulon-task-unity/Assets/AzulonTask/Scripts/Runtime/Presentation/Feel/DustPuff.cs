using UnityEngine;

namespace AzulonTask.Feel
{
    /// <summary>A ring of soft dust that bursts out where something lands. One shared particle system, built in code.</summary>
    public sealed class DustPuff : MonoBehaviour
    {
        [SerializeField] private Color _color = new(0.92f, 0.88f, 0.8f, 0.75f);
        [SerializeField, Min(1)] private int _count = 14;

        private ParticleSystem _particles;

        public static DustPuff Create(Transform parent, Material material)
        {
            var host = new GameObject("Dust Puff");
            host.transform.SetParent(parent, false);
            var puff = host.AddComponent<DustPuff>();
            puff.Build(material);
            return puff;
        }

        /// <summary>Bursts dust around a footprint of the given half size, on a surface facing <paramref name="up"/>.</summary>
        public void Play(Vector3 position, Vector3 up, Vector2 halfSize)
        {
            if (_particles == null)
                return;

            var rotation = Quaternion.FromToRotation(Vector3.up, up);
            for (var i = 0; i < _count; i++)
            {
                var angle = (i + Random.value * 0.5f) / _count * Mathf.PI * 2f;
                var around = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var edge = new Vector3(around.x * halfSize.x, 0f, around.z * halfSize.y);
                var emit = new ParticleSystem.EmitParams
                {
                    position = position + rotation * (edge + Vector3.up * 0.03f),
                    velocity = rotation * (around * Random.Range(0.6f, 1.3f) + Vector3.up * Random.Range(0.15f, 0.45f)),
                    startSize = Random.Range(0.12f, 0.24f),
                    startLifetime = Random.Range(0.35f, 0.6f),
                    startColor = _color,
                };
                _particles.Emit(emit, 1);
            }
        }

        private void Build(Material material)
        {
            _particles = gameObject.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.05f;
            main.maxParticles = 256;

            var emission = _particles.emission;
            emission.enabled = false;
            var shape = _particles.shape;
            shape.enabled = false;

            var limit = _particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.12f;
            limit.limit = 0f;

            var size = _particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.6f)));

            var fade = _particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}
