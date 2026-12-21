using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class VfxManager : MonoBehaviour
    {
        private ParticleSystem _sandPs;
        private ParticleSystem _waterPs;
        private ParticleSystem _buildPs;
        private ParticleSystem _collapsePs;
        private ParticleSystem _sparklePs;
        private ParticleSystem _foamPs;

        public void Initialize(VisualAssetCatalogSO catalog)
        {
            if (catalog == null) return;
            _sandPs = CreateBurstSystem("PS_Sand", catalog.ParticleSandMat, 0.22f, 0.55f, 3.2f, 0.45f, 6.5f);
            _waterPs = CreateBurstSystem("PS_Water", catalog.ParticleWaterMat, 0.18f, 0.50f, 3.4f, 0.45f, 7.0f);
            _buildPs = CreateBurstSystem("PS_BuildDust", catalog.ParticleDustMat, 0.34f, 0.48f, 1.9f, 0.30f, 1.2f);
            _collapsePs = CreateBurstSystem("PS_Collapse", catalog.ParticleDustMat, 0.46f, 0.72f, 2.2f, 0.55f, 2.0f);
            _sparklePs = CreateBurstSystem("PS_Sparkle", catalog.ParticleSparkleMat, 0.28f, 0.65f, 2.6f, 0.38f, -1.2f);
            _foamPs = CreateBurstSystem("PS_WaveFoam", catalog.ParticleFoamMat, 0.42f, 0.60f, 1.6f, 0.35f, 1.8f);
        }

        private ParticleSystem CreateBurstSystem(string name, Material mat, float size, float lifetime, float speed, float spread, float gravity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.55f, speed * 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.25f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;

            var em = ps.emission;
            em.enabled = false;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = spread;

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            if (mat != null) rend.sharedMaterial = mat;
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        public void PlaySandDig(Vector3 pos) => EmitAt(_sandPs, pos, 8);
        public void PlayWaterSplash(Vector3 pos) => EmitAt(_waterPs, pos, 10);
        public void PlayBuildPop(Vector3 pos) { EmitAt(_buildPs, pos, 10); EmitAt(_sandPs, pos, 6); }
        public void PlayCollapseDust(Vector3 pos) => EmitAt(_collapsePs, pos, 16);
        public void PlaySparkle(Vector3 pos, int count = 12) => EmitAt(_sparklePs, pos, count);
        public void PlayWaveFoam(Vector3 pos) => EmitAt(_foamPs, pos, 5);

        private static void EmitAt(ParticleSystem ps, Vector3 pos, int count)
        {
            if (ps == null) return;
            ps.transform.position = pos + new Vector3(0f, 0.22f, 0f);
            ps.Emit(count);
        }
    }
}
