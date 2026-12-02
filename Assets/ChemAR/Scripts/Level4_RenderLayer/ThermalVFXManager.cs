using ChemAR.Core;
using ChemAR.UI;
using UnityEngine;

namespace ChemAR.Render
{
    public class ThermalVFXManager : MonoBehaviour
    {
        public static ThermalVFXManager Instance { get; private set; }

        private static Material cachedParticleMaterial;
        private static Texture2D cachedSoftCircleTexture;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);
        }

        private static Texture2D GetSoftCircleTexture()
        {
            if (cachedSoftCircleTexture != null) return cachedSoftCircleTexture;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float center = (size - 1) * 0.5f;
            float invRadius = 1f / center;
            var pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - center) * invRadius;
                    float dy = (y - center) * invRadius;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - dist);
                    alpha = alpha * alpha; // Smooth radial glow falloff
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            cachedSoftCircleTexture = tex;
            return cachedSoftCircleTexture;
        }

        private static Material GetParticleMaterial()
        {
            if (cachedParticleMaterial != null) return cachedParticleMaterial;

            Material baseMat = Resources.Load<Material>("Materials/ChemAR_ParticleMaterial");
            if (baseMat != null)
            {
                cachedParticleMaterial = new Material(baseMat);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");

                if (shader != null)
                {
                    cachedParticleMaterial = new Material(shader);
                }
                else
                {
                    cachedParticleMaterial = ProceduralMeshHelper.GetTransparentMaterial(Color.white);
                }
            }

            var circleTex = GetSoftCircleTexture();
            cachedParticleMaterial.mainTexture = circleTex;
            if (cachedParticleMaterial.HasProperty("_BaseMap")) cachedParticleMaterial.SetTexture("_BaseMap", circleTex);
            if (cachedParticleMaterial.HasProperty("_MainTex")) cachedParticleMaterial.SetTexture("_MainTex", circleTex);
            if (cachedParticleMaterial.HasProperty("_BaseColor")) cachedParticleMaterial.SetColor("_BaseColor", Color.white);
            if (cachedParticleMaterial.HasProperty("_Color")) cachedParticleMaterial.SetColor("_Color", Color.white);
            if (cachedParticleMaterial.HasProperty("_Surface")) cachedParticleMaterial.SetFloat("_Surface", 1f);
            if (cachedParticleMaterial.HasProperty("_Blend")) cachedParticleMaterial.SetFloat("_Blend", 0f);
            if (cachedParticleMaterial.HasProperty("_ColorMode")) cachedParticleMaterial.SetFloat("_ColorMode", 0f);
            if (cachedParticleMaterial.HasProperty("_SrcBlend")) cachedParticleMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (cachedParticleMaterial.HasProperty("_DstBlend")) cachedParticleMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (cachedParticleMaterial.HasProperty("_ZWrite")) cachedParticleMaterial.SetInt("_ZWrite", 0);
            cachedParticleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            cachedParticleMaterial.renderQueue = 3000;

            return cachedParticleMaterial;
        }

        private static void ConfigureRenderer(ParticleSystem ps)
        {
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetParticleMaterial();
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
        }

        public void TriggerThermalEffect(ReactionData reaction, Vector3 worldPosition)
        {
            var vfxContainer = new GameObject($"VFX_{reaction.reactionId}_{reaction.ThermalNature}");
            vfxContainer.transform.position = worldPosition;
            vfxContainer.transform.localScale = Vector3.one * ChemARUIManager.CurrentScale;

            if (reaction.ThermalNature == ThermalType.Exothermic)
            {
                CreateExothermicVFX(vfxContainer, reaction.primaryVfxColor, Mathf.Abs(reaction.deltaEnthalpy));
            }
            else
            {
                CreateEndothermicVFX(vfxContainer, reaction.primaryVfxColor, Mathf.Abs(reaction.deltaEnthalpy));
            }

            Destroy(vfxContainer, 2.0f);
        }

        private void CreateExothermicVFX(GameObject parent, Color baseColor, float energyMagnitude)
        {
            // 1. Shockwave Heat Ring
            var ringGo = new GameObject("HeatShockwave");
            ringGo.transform.SetParent(parent.transform, false);
            var psRing = ringGo.AddComponent<ParticleSystem>();
            ConfigureRenderer(psRing);
            var mainRing = psRing.main;
            mainRing.duration = 0.8f;
            mainRing.loop = false;
            mainRing.startLifetime = 0.45f;
            mainRing.startSpeed = 0.40f;
            mainRing.startSize = 0.028f;
            mainRing.startColor = new Color(1f, 0.6f, 0.1f, 0.85f);
            mainRing.simulationSpace = ParticleSystemSimulationSpace.World;

            var shapeRing = psRing.shape;
            shapeRing.shapeType = ParticleSystemShapeType.Circle;
            shapeRing.radius = 0.025f;

            var emissionRing = psRing.emission;
            emissionRing.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 14) });

            // 2. Rising Hot Steam / Sparks
            var sparksGo = new GameObject("ThermalSparks");
            sparksGo.transform.SetParent(parent.transform, false);
            var psSparks = sparksGo.AddComponent<ParticleSystem>();
            ConfigureRenderer(psSparks);
            var mainSparks = psSparks.main;
            mainSparks.duration = 1.2f;
            mainSparks.loop = false;
            mainSparks.startLifetime = 0.85f;
            mainSparks.startSpeed = 0.30f;
            mainSparks.startSize = 0.022f;
            mainSparks.gravityModifier = -0.15f;
            mainSparks.startColor = baseColor;
            mainSparks.simulationSpace = ParticleSystemSimulationSpace.World;

            var shapeSparks = psSparks.shape;
            shapeSparks.shapeType = ParticleSystemShapeType.Sphere;
            shapeSparks.radius = 0.035f;

            var emissionSparks = psSparks.emission;
            emissionSparks.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 18) });

            var colSparks = psSparks.colorOverLifetime;
            colSparks.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(baseColor, 0.4f), new GradientColorKey(Color.red, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) }
            );
            colSparks.color = grad;

            psRing.Play();
            psSparks.Play();
        }

        private void CreateEndothermicVFX(GameObject parent, Color baseColor, float energyMagnitude)
        {
            // Cold Inward Frost Vortex
            var frostGo = new GameObject("FrostBurst");
            frostGo.transform.SetParent(parent.transform, false);
            var psFrost = frostGo.AddComponent<ParticleSystem>();
            ConfigureRenderer(psFrost);
            var mainFrost = psFrost.main;
            mainFrost.duration = 1.5f;
            mainFrost.loop = false;
            mainFrost.startLifetime = 1.0f;
            mainFrost.startSpeed = -0.18f;
            mainFrost.startSize = 0.024f;
            mainFrost.gravityModifier = 0.08f;
            mainFrost.startColor = new Color(0.3f, 0.85f, 1f, 0.85f);
            mainFrost.simulationSpace = ParticleSystemSimulationSpace.World;

            var shapeFrost = psFrost.shape;
            shapeFrost.shapeType = ParticleSystemShapeType.Sphere;
            shapeFrost.radius = 0.05f;

            var emissionFrost = psFrost.emission;
            emissionFrost.SetBursts(new[] { new ParticleSystem.Burst(0.0f, 18) });

            var colFrost = psFrost.colorOverLifetime;
            colFrost.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.5f, 0.9f, 1f), 0f), new GradientColorKey(new Color(0.1f, 0.4f, 0.9f), 0.7f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.65f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            colFrost.color = grad;

            psFrost.Play();
        }
    }
}
