using UnityEngine;
using UnityEngine.Rendering;

namespace NoteBuddy.UnityGame
{
    // A single bounded particle buffer can accept bursts at many points on the same stage.
    // The existing radial dust shader generates its soft sprite from the billboard UVs.
    internal sealed class AtelierMotes : MonoBehaviour
    {
        private ParticleSystem particles;
        private Material material;
        internal int Count => particles.particleCount;

        internal static AtelierMotes Create(Transform parent, string title, int capacity, bool drift = false,
            Texture2D sprite = null)
        {
            var root = new GameObject(title) { layer = parent.gameObject.layer };
            root.transform.SetParent(parent, false);
            var motes = root.AddComponent<AtelierMotes>();
            var system = motes.particles = root.AddComponent<ParticleSystem>();
            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = capacity;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            if (drift)
            {
                var noise = system.noise;
                noise.enabled = true;
                noise.strength = .115f;
                noise.quality = ParticleSystemNoiseQuality.Low;
                noise.frequency = .7f;
                noise.scrollSpeed = .32f;
            }
            var size = system.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0, .1f), new Keyframe(.25f, 1f),
                new Keyframe(.62f, .8f), new Keyframe(1, 0));
            size.size = new ParticleSystem.MinMaxCurve(1, curve);
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            // Snow and leaves use their own alpha. Existing dust and sparks stay additive.
            renderer.sharedMaterial = motes.material = sprite
                ? new Material(UnityEngine.UI.Graphic.defaultGraphicMaterial) {
                    mainTexture = sprite, renderQueue = (int)RenderQueue.Transparent + 10 }
                : new Material(Resources.Load<Shader>("Hideout/WindowDust"));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            system.Play(false);
            return motes;
        }

        internal void Emit(Vector3 local, Vector3 velocity, Color color, float radius, float lifetime,
            float angle = 0, float spin = 0)
        {
            particles.Emit(new ParticleSystem.EmitParams {
                position = local, velocity = velocity, startSize = radius, startLifetime = lifetime, startColor = color,
                rotation = angle, angularVelocity = spin
            }, 1);
        }

        internal void SetSprite(Texture2D texture) => material.mainTexture = texture;

        internal void SetEmitting(bool active)
        {
            if (!active)
            {
                if (!particles.isStopped || particles.particleCount > 0)
                    particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            else if (!particles.isPlaying) particles.Play(false);
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
