using System.Collections.Generic;
using ChemAR.Core;
using ChemAR.UI;
using UnityEngine;

namespace ChemAR.Render
{
    public class ThermalVFXManager : MonoBehaviour
    {
        public static ThermalVFXManager Instance { get; private set; }

        [Header("VFX Library & Audio")]
        [SerializeField] private ChemARVFXLibrarySO vfxLibrary;
        [SerializeField] private bool enableFireAudio = false;
        [SerializeField] private bool enableDynamicLights = true;

        private readonly Dictionary<(Texture2D tex, bool additive), Material> materialCache = new();
        private static Texture2D cachedFallbackCircleTexture;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            if (vfxLibrary == null)
            {
                vfxLibrary = Resources.Load<ChemARVFXLibrarySO>("ChemAR_VFXLibrary");
            }

            EnsureCameraPostProcessingEnabled();
        }

        /// <summary>
        /// Ensures HDR Bloom in SampleSceneProfile can illuminate additive fire/spark VFX on URP cameras.
        /// Uses reflection so ChemAR.Core does not require a hard URP asmdef reference.
        /// </summary>
        private static void EnsureCameraPostProcessingEnabled()
        {
            var cam = Camera.main;
            if (cam == null) return;

            var urpCamData = cam.GetComponent("UniversalAdditionalCameraData");
            if (urpCamData == null) return;

            var prop = urpCamData.GetType().GetProperty("renderPostProcessing");
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(urpCamData, true);
            }
        }

        private ChemARVFXLibrarySO GetLibrary()
        {
            if (vfxLibrary == null)
            {
                vfxLibrary = Resources.Load<ChemARVFXLibrarySO>("ChemAR_VFXLibrary");
            }
            return vfxLibrary;
        }

        private static Texture2D GetFallbackSoftCircleTexture()
        {
            if (cachedFallbackCircleTexture != null) return cachedFallbackCircleTexture;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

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
                    alpha = alpha * alpha;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            cachedFallbackCircleTexture = tex;
            return cachedFallbackCircleTexture;
        }

        private Material GetParticleMaterial(Texture2D texture, bool additive)
        {
            Texture2D tex = texture != null ? texture : GetFallbackSoftCircleTexture();
            var key = (tex, additive);
            if (materialCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            Material mat;
            Material baseMat = Resources.Load<Material>("Materials/ChemAR_ParticleMaterial");
            if (baseMat != null)
            {
                mat = new Material(baseMat);
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
                mat = shader != null
                    ? new Material(shader)
                    : ProceduralMeshHelper.GetTransparentMaterial(Color.white);
            }

            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);

            if (additive)
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive in URP Particles/Unlit
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.EnableKeyword("_BLENDMODE_ADD");
            }
            else
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // Alpha blend
                if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_BLENDMODE_ADD");
            }

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = additive ? 3050 : 3000;

            materialCache[key] = mat;
            return mat;
        }

        private ParticleSystem CreateLayer(
            Transform parent,
            string name,
            Texture2D texture,
            bool additive,
            ParticleSystemRenderMode renderMode = ParticleSystemRenderMode.Billboard)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.playOnAwake = false;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = GetParticleMaterial(texture, additive);
                renderer.renderMode = renderMode;
                if (renderMode == ParticleSystemRenderMode.Stretch)
                {
                    renderer.velocityScale = 0.016f;
                    renderer.lengthScale = 1.20f;
                }
            }

            return ps;
        }

        /// <summary>
        /// Triggers a self-cleaning reaction VFX burst at worldPosition (used when no persistent handle is tracked).
        /// </summary>
        public void TriggerThermalEffect(ReactionData reaction, Vector3 worldPosition)
        {
            var handle = StartReactionEffect(reaction, worldPosition);
            if (handle != null)
            {
                StartCoroutine(AutoStopAfterDelay(handle, reaction.reactionType == ReactionType.Combustion ? 3.5f : 2.2f));
            }
        }

        /// <summary>
        /// Spawns a realistic multi-layered VFX attached to the reaction lifecycle.
        /// Call StopReactionEffect(handle) when the cards dissociate.
        /// </summary>
        public GameObject StartReactionEffect(ReactionData reaction, Vector3 worldPosition)
        {
            if (reaction == null) return null;

            var container = new GameObject($"VFX_{reaction.reactionId}_{reaction.reactionType}");
            container.transform.position = worldPosition;
            container.transform.localScale = Vector3.one * ChemARUIManager.CurrentScale;

            float enthalpyMag = Mathf.Abs(reaction.deltaEnthalpy);
            float intensity = Mathf.Clamp(Mathf.InverseLerp(20f, 1200f, enthalpyMag), 0.15f, 1.0f);

            if (reaction.ThermalNature == ThermalType.Endothermic || reaction.reactionType == ReactionType.ThermalDissociation)
            {
                BuildEndothermicVFX(container.transform, reaction, intensity);
            }
            else if (reaction.reactionType == ReactionType.Combustion)
            {
                BuildCombustionVFX(container.transform, reaction, intensity);
            }
            else if (reaction.reactionType == ReactionType.AcidBaseNeutralization)
            {
                BuildNeutralizationVFX(container.transform, reaction, intensity);
            }
            else
            {
                BuildExothermicSynthesisVFX(container.transform, reaction, intensity);
            }

            return container;
        }

        public void StopReactionEffect(GameObject vfxHandle)
        {
            if (vfxHandle == null) return;

            var systems = vfxHandle.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null)
                {
                    systems[i].Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
            }

            var lights = vfxHandle.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null) lights[i].enabled = false;
            }

            var audios = vfxHandle.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < audios.Length; i++)
            {
                if (audios[i] != null) audios[i].Stop();
            }

            Destroy(vfxHandle, 1.8f);
        }

        private System.Collections.IEnumerator AutoStopAfterDelay(GameObject handle, float delay)
        {
            yield return new WaitForSeconds(delay);
            StopReactionEffect(handle);
        }

        // =====================================================================
        // 1. COMBUSTION (Vefects Free Fire URP + Kenney Ignition Sparks/Smoke)
        // =====================================================================
        private void BuildCombustionVFX(Transform parent, ReactionData reaction, float intensity)
        {
            var lib = GetLibrary();
            GetCombustionPalette(reaction, out Color coreColor, out Color secondaryColor, out Color sparkColor, out float hdrBoost, out float fireScaleMult);

            // A) Instantiate Vefects URP Fire Prefab if available
            GameObject firePrefab = lib != null ? (lib.fireSmallSmokePrefab ?? lib.fireSmallPrefab) : null;
            if (firePrefab != null)
            {
                var fireGo = Instantiate(firePrefab, parent);
                fireGo.name = "Vefects_CombustionFire";
                fireGo.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                fireGo.transform.localRotation = Quaternion.identity;
                float arScale = Mathf.Lerp(0.165f, 0.225f, intensity) * fireScaleMult;
                fireGo.transform.localScale = Vector3.one * arScale;

                ConfigureVefectsFireForAR(fireGo, coreColor, secondaryColor, sparkColor, hdrBoost);
            }

            // A2) Dense Alpha-Blended Volumetric Flame Body (guarantees vivid flames even against bright white paper/monitors)
            BuildKenneyFlameBody(parent, lib, coreColor, secondaryColor, intensity);

            // B) Ignition Flash (Kenney flare_01)
            Texture2D flareTex = lib != null ? lib.flareTexture : null;
            var psFlash = CreateLayer(parent, "IgnitionFlash", flareTex, additive: true);
            psFlash.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainF = psFlash.main;
            mainF.duration = 0.45f;
            mainF.loop = false;
            mainF.startLifetime = 0.35f;
            mainF.startSpeed = 0f;
            mainF.startSize = Mathf.Lerp(0.09f, 0.16f, intensity);
            mainF.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mainF.startColor = Color.Lerp(coreColor, Color.white, 0.55f) * hdrBoost;
            var shapeF = psFlash.shape;
            shapeF.enabled = false;
            var emF = psFlash.emission;
            emF.rateOverTime = 0f;
            emF.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });

            var sizeF = psFlash.sizeOverLifetime;
            sizeF.enabled = true;
            sizeF.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1.35f));

            var colF = psFlash.colorOverLifetime;
            colF.enabled = true;
            colF.color = BuildFadeGradient(Color.white, coreColor, 0.95f);
            psFlash.Play();

            // C) Directional Embers / Sparks (Kenney trace_01_rotated, crisp glowing embers)
            Texture2D sparkTex = lib != null ? (lib.traceTexture ?? lib.sparkTexture) : null;
            var psSparks = CreateLayer(parent, "CombustionSparks", sparkTex, additive: true, ParticleSystemRenderMode.Stretch);
            psSparks.transform.localPosition = new Vector3(0f, 0.040f, 0f);
            var mainS = psSparks.main;
            mainS.duration = 1.5f;
            mainS.loop = true;
            mainS.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.85f);
            mainS.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            mainS.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.009f);
            mainS.gravityModifier = -0.14f;
            mainS.startColor = new Color(sparkColor.r, sparkColor.g, sparkColor.b, 1f);

            var shapeS = psSparks.shape;
            shapeS.shapeType = ParticleSystemShapeType.Cone;
            shapeS.angle = 26f;
            shapeS.radius = 0.022f;
            shapeS.rotation = new Vector3(-90f, 0f, 0f);

            var emS = psSparks.emission;
            emS.rateOverTime = (reaction.reactionId == "R_Fe2O3" || reaction.reactionId == "R_MgO") ? 18f : 8f;
            emS.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(10 + 10 * intensity)) });

            var noiseS = psSparks.noise;
            noiseS.enabled = true;
            noiseS.strength = 0.25f;
            noiseS.frequency = 2.5f;

            var colS = psSparks.colorOverLifetime;
            colS.enabled = true;
            colS.color = BuildFadeGradient(Color.white, sparkColor, 1f);
            psSparks.Play();

            // D) Soft Rising Smoke Plume (Kenney smoke_04, Alpha Blended)
            Texture2D smokeTex = lib != null ? lib.smokeTexture : null;
            var psSmoke = CreateLayer(parent, "CombustionSmoke", smokeTex, additive: false);
            psSmoke.transform.localPosition = new Vector3(0f, 0.075f, 0f);
            var mainSm = psSmoke.main;
            mainSm.duration = 2.0f;
            mainSm.loop = true;
            mainSm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            mainSm.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            mainSm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.065f);
            mainSm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mainSm.gravityModifier = -0.05f;
            mainSm.startColor = reaction.reactionId == "R_MgO"
                ? new Color(0.92f, 0.94f, 0.96f, 0.35f) // MgO produces white MgO smoke!
                : new Color(0.28f, 0.26f, 0.25f, 0.26f);

            var shapeSm = psSmoke.shape;
            shapeSm.shapeType = ParticleSystemShapeType.Cone;
            shapeSm.angle = 16f;
            shapeSm.radius = 0.02f;
            shapeSm.rotation = new Vector3(-90f, 0f, 0f);

            var emSm = psSmoke.emission;
            emSm.rateOverTime = 7f;

            var sizeSm = psSmoke.sizeOverLifetime;
            sizeSm.enabled = true;
            sizeSm.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.45f, 1f, 1.55f));

            var rotSm = psSmoke.rotationOverLifetime;
            rotSm.enabled = true;
            rotSm.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            var colSm = psSmoke.colorOverLifetime;
            colSm.enabled = true;
            colSm.color = BuildSmokeGradient(mainSm.startColor.color);
            psSmoke.Play();

            // E) Flickering Warm Point Light
            if (enableDynamicLights)
            {
                AddDynamicPointLight(parent, coreColor, Mathf.Lerp(1.1f, 2.0f, intensity), 0.35f, flicker: true);
            }
        }

        private void ConfigureVefectsFireForAR(GameObject fireGo, Color coreColor, Color secondaryColor, Color sparkColor, float hdrBoost)
        {
            var audios = fireGo.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < audios.Length; i++)
            {
                if (audios[i] == null) continue;
                if (!enableFireAudio)
                {
                    audios[i].Stop();
                    audios[i].enabled = false;
                }
                else
                {
                    audios[i].volume = 0.18f;
                }
            }

            var transforms = fireGo.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                var t = transforms[i];
                if (t == null) continue;

                // Disable Heat Distortion on mobile AR because Mobile_RPAsset has RequireOpaqueTexture = false
                string lowerName = t.name.ToLowerInvariant();
                if (lowerName.Contains("distortion") || lowerName.Contains("haze"))
                {
                    t.gameObject.SetActive(false);
                    continue;
                }

                // Soften Dark Background slightly so it doesn't look too heavy over white AR cards
                if (lowerName.Contains("dark background"))
                {
                    t.localScale *= 0.72f;
                }
            }

            var systems = fireGo.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                var ps = systems[i];
                if (ps == null || !ps.gameObject.activeInHierarchy) continue;

                // Disable DepthFade on mobile AR (Mobile_RPAsset has RequireDepthTexture = false, which otherwise makes Vefects alpha = 0!)
                var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
                if (psRenderer != null && psRenderer.sharedMaterial != null)
                {
                    var clonedMat = new Material(psRenderer.sharedMaterial);
                    if (clonedMat.HasProperty("_DepthFade")) clonedMat.SetFloat("_DepthFade", 0f);
                    if (clonedMat.HasProperty("_Opacity_DepthFade")) clonedMat.SetFloat("_Opacity_DepthFade", 0f);
                    psRenderer.sharedMaterial = clonedMat;
                }

                var main = ps.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;

                string n = ps.gameObject.name.ToLowerInvariant();
                if (n.Contains("secondary"))
                {
                    main.startColor = new Color(secondaryColor.r, secondaryColor.g, secondaryColor.b, 1f);
                }
                else if (n.Contains("flame") || ps.gameObject == fireGo)
                {
                    main.startColor = new Color(coreColor.r, coreColor.g, coreColor.b, 1f);
                }
                else if (n.Contains("spark"))
                {
                    main.startColor = new Color(sparkColor.r, sparkColor.g, sparkColor.b, 1f);
                }

                var lights = ps.lights;
                if (lights.enabled)
                {
                    lights.enabled = enableDynamicLights;
                    lights.maxLights = 1;
                    lights.rangeMultiplier = 0.4f;
                }
            }
        }

        private void BuildKenneyFlameBody(Transform parent, ChemARVFXLibrarySO lib, Color coreColor, Color secondaryColor, float intensity)
        {
            Texture2D flameTex = lib != null ? (lib.flameTexture ?? lib.flameAltTexture) : null;
            Texture2D flameAltTex = lib != null ? (lib.flameAltTexture ?? lib.flameTexture) : null;

            // Outer alpha-blended flame tongues (clearly visible even against white paper / monitor)
            var psOuter = CreateLayer(parent, "FlameBodyOuter", flameTex, additive: false);
            psOuter.transform.localPosition = new Vector3(0f, 0.025f, 0f);

            var mainO = psOuter.main;
            mainO.duration = 1.6f;
            mainO.loop = true;
            mainO.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.72f);
            mainO.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            mainO.startSize = new ParticleSystem.MinMaxCurve(0.070f, 0.115f * (0.9f + 0.35f * intensity));
            mainO.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            mainO.gravityModifier = -0.08f;
            mainO.startColor = Color.white;

            var shapeO = psOuter.shape;
            shapeO.shapeType = ParticleSystemShapeType.Cone;
            shapeO.angle = 12f;
            shapeO.radius = 0.022f;
            shapeO.rotation = new Vector3(-90f, 0f, 0f);

            var emO = psOuter.emission;
            emO.rateOverTime = 24f;
            emO.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            var noiseO = psOuter.noise;
            noiseO.enabled = true;
            noiseO.strength = 0.045f;
            noiseO.frequency = 3.2f;

            var sizeO = psOuter.sizeOverLifetime;
            sizeO.enabled = true;
            sizeO.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.25f, 1.0f),
                new Keyframe(1f, 0.15f)));

            var colO = psOuter.colorOverLifetime;
            colO.enabled = true;
            var gradO = new Gradient();
            gradO.SetKeys(
                new[] {
                    new GradientColorKey(secondaryColor, 0f),
                    new GradientColorKey(coreColor, 0.45f),
                    new GradientColorKey(Color.Lerp(coreColor, new Color(0.75f, 0.15f, 0.02f), 0.55f), 1f)
                },
                new[] {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.92f, 0.14f),
                    new GradientAlphaKey(0.75f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            colO.color = new ParticleSystem.MinMaxGradient(gradO);
            psOuter.Play();

            // Inner bright flame core
            var psInner = CreateLayer(parent, "FlameBodyInner", flameAltTex, additive: true);
            psInner.transform.localPosition = new Vector3(0f, 0.025f, 0f);

            var mainI = psInner.main;
            mainI.duration = 1.6f;
            mainI.loop = true;
            mainI.startLifetime = new ParticleSystem.MinMaxCurve(0.32f, 0.52f);
            mainI.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            mainI.startSize = new ParticleSystem.MinMaxCurve(0.040f, 0.068f * (0.9f + 0.3f * intensity));
            mainI.startRotation = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            mainI.startColor = Color.white;

            var shapeI = psInner.shape;
            shapeI.shapeType = ParticleSystemShapeType.Cone;
            shapeI.angle = 8f;
            shapeI.radius = 0.014f;
            shapeI.rotation = new Vector3(-90f, 0f, 0f);

            var emI = psInner.emission;
            emI.rateOverTime = 18f;

            var sizeI = psInner.sizeOverLifetime;
            sizeI.enabled = true;
            sizeI.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f),
                new Keyframe(0.3f, 1.0f),
                new Keyframe(1f, 0.1f)));

            var colI = psInner.colorOverLifetime;
            colI.enabled = true;
            colI.color = BuildFadeGradient(Color.white, secondaryColor, 0.90f);
            psInner.Play();
        }

        private static void GetCombustionPalette(
            ReactionData reaction,
            out Color coreColor,
            out Color secondaryColor,
            out Color sparkColor,
            out float hdrBoost,
            out float fireScaleMult)
        {
            switch (reaction.reactionId)
            {
                case "R_MgO": // Magnesium burns with blinding white-silver light
                    coreColor = new Color(1.0f, 0.98f, 0.92f, 1f);
                    secondaryColor = new Color(0.85f, 0.95f, 1.0f, 1f);
                    sparkColor = new Color(1.0f, 0.97f, 0.85f, 1f);
                    hdrBoost = 2.1f;
                    fireScaleMult = 1.15f;
                    return;

                case "R_CH4_Combustion": // Methane: blue inner base + hot orange-amber plume
                    coreColor = new Color(1.0f, 0.55f, 0.15f, 1f);
                    secondaryColor = new Color(0.20f, 0.72f, 1.0f, 1f);
                    sparkColor = new Color(1.0f, 0.78f, 0.30f, 1f);
                    hdrBoost = 1.75f;
                    fireScaleMult = 1.12f;
                    return;

                case "R_SO2": // Sulfur: characteristic blue-violet + golden-amber flame
                    coreColor = new Color(0.35f, 0.55f, 1.0f, 1f);
                    secondaryColor = new Color(1.0f, 0.78f, 0.18f, 1f);
                    sparkColor = new Color(0.65f, 0.80f, 1.0f, 1f);
                    hdrBoost = 1.6f;
                    fireScaleMult = 0.98f;
                    return;

                case "R_Fe2O3": // Iron oxidation: orange-red ember fire & heavy sparks
                    coreColor = new Color(1.0f, 0.36f, 0.08f, 1f);
                    secondaryColor = new Color(1.0f, 0.62f, 0.15f, 1f);
                    sparkColor = new Color(1.0f, 0.72f, 0.25f, 1f);
                    hdrBoost = 1.7f;
                    fireScaleMult = 1.05f;
                    return;

                case "R_CaO": // Calcium: brick-red / coral-orange flame
                    coreColor = new Color(1.0f, 0.32f, 0.18f, 1f);
                    secondaryColor = new Color(1.0f, 0.58f, 0.25f, 1f);
                    sparkColor = new Color(1.0f, 0.55f, 0.30f, 1f);
                    hdrBoost = 1.6f;
                    fireScaleMult = 1.02f;
                    return;

                default: // Carbon & generic combustion
                    coreColor = new Color(1.0f, 0.48f, 0.12f, 1f);
                    secondaryColor = new Color(1.0f, 0.76f, 0.22f, 1f);
                    sparkColor = new Color(1.0f, 0.80f, 0.35f, 1f);
                    hdrBoost = 1.6f;
                    fireScaleMult = 1.0f;
                    return;
            }
        }

        // =====================================================================
        // 2. EXOTHERMIC DIRECT SYNTHESIS (Shockwave + Stretched Sparks + Vapor)
        // =====================================================================
        private void BuildExothermicSynthesisVFX(Transform parent, ReactionData reaction, float intensity)
        {
            var lib = GetLibrary();
            Color baseCol = reaction.primaryVfxColor;
            Color brightCol = Color.Lerp(baseCol, Color.white, 0.45f);
            float hdr = Mathf.Lerp(1.25f, 1.85f, intensity);

            // 1) Central Energy Flash (Kenney flare_01)
            Texture2D flareTex = lib != null ? (lib.flareTexture ?? lib.glowTexture) : null;
            var psFlash = CreateLayer(parent, "SynthesisFlash", flareTex, additive: true);
            psFlash.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainF = psFlash.main;
            mainF.duration = 0.5f;
            mainF.loop = false;
            mainF.startLifetime = 0.42f;
            mainF.startSpeed = 0f;
            mainF.startSize = Mathf.Lerp(0.08f, 0.14f, intensity);
            mainF.startColor = brightCol * hdr;
            var shapeF = psFlash.shape;
            shapeF.enabled = false;
            var emF = psFlash.emission;
            emF.rateOverTime = 0f;
            emF.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });

            var sizeF = psFlash.sizeOverLifetime;
            sizeF.enabled = true;
            sizeF.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.4f));

            var colF = psFlash.colorOverLifetime;
            colF.enabled = true;
            colF.color = BuildFadeGradient(Color.white, baseCol, 0.95f);
            psFlash.Play();

            // 2) Expanding Thermal Ring (Kenney circle_04)
            Texture2D ringTex = lib != null ? lib.ringTexture : null;
            var psRing = CreateLayer(parent, "HeatShockwave", ringTex, additive: true);
            psRing.transform.localPosition = new Vector3(0f, 0.045f, 0f);
            var mainR = psRing.main;
            mainR.duration = 0.7f;
            mainR.loop = false;
            mainR.startLifetime = 0.50f;
            mainR.startSpeed = 0.02f;
            mainR.startSize = Mathf.Lerp(0.09f, 0.145f, intensity);
            mainR.startColor = baseCol * hdr;
            var shapeR = psRing.shape;
            shapeR.enabled = false;
            var emR = psRing.emission;
            emR.rateOverTime = 0f;
            emR.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });

            var sizeR = psRing.sizeOverLifetime;
            sizeR.enabled = true;
            sizeR.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.2f, 1f, 1.35f));

            var colR = psRing.colorOverLifetime;
            colR.enabled = true;
            colR.color = BuildFadeGradient(brightCol, baseCol, 0.85f);
            psRing.Play();

            // 3) Stretched High-Energy Sparks (Kenney trace_01_rotated)
            Texture2D sparkTex = lib != null ? (lib.traceTexture ?? lib.sparkTexture) : null;
            var psSparks = CreateLayer(parent, "ThermalSparks", sparkTex, additive: true, ParticleSystemRenderMode.Stretch);
            psSparks.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainS = psSparks.main;
            mainS.duration = 1.2f;
            mainS.loop = intensity >= 0.35f;
            mainS.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            mainS.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, Mathf.Lerp(0.32f, 0.52f, intensity));
            mainS.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.022f);
            mainS.gravityModifier = -0.10f;
            mainS.startColor = brightCol * hdr;

            var shapeS = psSparks.shape;
            shapeS.shapeType = ParticleSystemShapeType.Sphere;
            shapeS.radius = 0.028f;

            var emS = psSparks.emission;
            emS.rateOverTime = intensity >= 0.35f ? Mathf.Lerp(4f, 10f, intensity) : 0f;
            emS.SetBursts(new[] { new ParticleSystem.Burst(0.02f, (short)Mathf.RoundToInt(14 + 16 * intensity)) });

            var noiseS = psSparks.noise;
            noiseS.enabled = true;
            noiseS.strength = 0.18f;
            noiseS.frequency = 2.2f;

            var colS = psSparks.colorOverLifetime;
            colS.enabled = true;
            colS.color = BuildFadeGradient(Color.white, baseCol, 1.0f);
            psSparks.Play();

            // 4) Rising Warm Vapor / Steam (Kenney smoke_07)
            Texture2D mistTex = lib != null ? (lib.softMistTexture ?? lib.smokeTexture) : null;
            var psVapor = CreateLayer(parent, "ThermalVapor", mistTex, additive: false);
            psVapor.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainV = psVapor.main;
            mainV.duration = 1.6f;
            mainV.loop = true;
            mainV.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            mainV.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            mainV.startSize = new ParticleSystem.MinMaxCurve(0.032f, 0.058f);
            mainV.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mainV.gravityModifier = -0.05f;
            mainV.startColor = new Color(
                Mathf.Lerp(0.85f, baseCol.r, 0.25f),
                Mathf.Lerp(0.88f, baseCol.g, 0.25f),
                Mathf.Lerp(0.92f, baseCol.b, 0.25f),
                0.28f);

            var shapeV = psVapor.shape;
            shapeV.shapeType = ParticleSystemShapeType.Cone;
            shapeV.angle = 20f;
            shapeV.radius = 0.025f;
            shapeV.rotation = new Vector3(-90f, 0f, 0f);

            var emV = psVapor.emission;
            emV.rateOverTime = 5f;
            emV.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 8) });

            var sizeV = psVapor.sizeOverLifetime;
            sizeV.enabled = true;
            sizeV.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));

            var colV = psVapor.colorOverLifetime;
            colV.enabled = true;
            colV.color = BuildSmokeGradient(mainV.startColor.color);
            psVapor.Play();

            if (enableDynamicLights && intensity >= 0.25f)
            {
                AddDynamicPointLight(parent, baseCol, Mathf.Lerp(0.6f, 1.3f, intensity), 0.30f, flicker: false, pulseDecaySeconds: 0.7f);
            }
        }

        // =====================================================================
        // 3. ACID-BASE NEUTRALIZATION (Effervescent Bubbles + Warm Mist)
        // =====================================================================
        private void BuildNeutralizationVFX(Transform parent, ReactionData reaction, float intensity)
        {
            var lib = GetLibrary();
            Color baseCol = reaction.primaryVfxColor;

            // 1) Effervescent Rising Bubbles (Kenney circle_03)
            Texture2D bubbleTex = lib != null ? (lib.bubbleTexture ?? lib.ringTexture) : null;
            var psBubbles = CreateLayer(parent, "EffervescenceBubbles", bubbleTex, additive: true);
            psBubbles.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            var mainB = psBubbles.main;
            mainB.duration = 1.6f;
            mainB.loop = true;
            mainB.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.25f);
            mainB.startSpeed = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            mainB.startSize = new ParticleSystem.MinMaxCurve(0.010f, 0.024f);
            mainB.gravityModifier = -0.10f;
            mainB.startColor = Color.Lerp(baseCol, Color.white, 0.45f) * 1.3f;

            var shapeB = psBubbles.shape;
            shapeB.shapeType = ParticleSystemShapeType.Cone;
            shapeB.angle = 6f;
            shapeB.radius = 0.048f;
            shapeB.length = 0.02f;
            shapeB.rotation = new Vector3(-90f, 0f, 0f);

            var emB = psBubbles.emission;
            emB.rateOverTime = 16f;
            emB.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var noiseB = psBubbles.noise;
            noiseB.enabled = true;
            noiseB.strength = 0.09f;
            noiseB.frequency = 3.0f;

            var sizeB = psBubbles.sizeOverLifetime;
            sizeB.enabled = true;
            sizeB.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.35f),
                new Keyframe(0.75f, 1.0f),
                new Keyframe(1f, 0.05f)));

            var colB = psBubbles.colorOverLifetime;
            colB.enabled = true;
            colB.color = BuildFadeGradient(Color.white, baseCol, 0.9f);
            psBubbles.Play();

            // 2) Soft Reaction Steam (Kenney smoke_07)
            Texture2D mistTex = lib != null ? (lib.softMistTexture ?? lib.smokeTexture) : null;
            var psMist = CreateLayer(parent, "NeutralizationMist", mistTex, additive: false);
            psMist.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            var mainM = psMist.main;
            mainM.duration = 1.6f;
            mainM.loop = true;
            mainM.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.5f);
            mainM.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            mainM.startSize = new ParticleSystem.MinMaxCurve(0.036f, 0.062f);
            mainM.gravityModifier = -0.04f;
            mainM.startColor = new Color(0.88f, 0.96f, 1.0f, 0.25f);

            var shapeM = psMist.shape;
            shapeM.shapeType = ParticleSystemShapeType.Cone;
            shapeM.angle = 24f;
            shapeM.radius = 0.03f;
            shapeM.rotation = new Vector3(-90f, 0f, 0f);

            var emM = psMist.emission;
            emM.rateOverTime = 5f;

            var colM = psMist.colorOverLifetime;
            colM.enabled = true;
            colM.color = BuildSmokeGradient(mainM.startColor.color);
            psMist.Play();
        }

        // =====================================================================
        // 4. ENDOTHERMIC / THERMAL DISSOCIATION (Inward Frost Vortex + Cold Mist)
        // =====================================================================
        private void BuildEndothermicVFX(Transform parent, ReactionData reaction, float intensity)
        {
            var lib = GetLibrary();
            Color iceCyan = new Color(0.30f, 0.88f, 1.0f, 1f);
            Color deepBlue = new Color(0.15f, 0.48f, 1.0f, 1f);

            // 1) Inward Energy Absorption Vortex (Kenney twirl_02)
            Texture2D vortexTex = lib != null ? (lib.vortexTexture ?? lib.magicTexture) : null;
            var psVortex = CreateLayer(parent, "EndoColdVortex", vortexTex, additive: true);
            psVortex.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainV = psVortex.main;
            mainV.duration = 1.6f;
            mainV.loop = true;
            mainV.startLifetime = 0.9f;
            mainV.startSpeed = 0f;
            mainV.startSize = 0.115f;
            mainV.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mainV.startColor = iceCyan * 1.35f;

            var emV = psVortex.emission;
            emV.rateOverTime = 2.5f;
            emV.SetBursts(new[] { new ParticleSystem.Burst(0f, 2) });

            var rotV = psVortex.rotationOverLifetime;
            rotV.enabled = true;
            rotV.z = 2.4f;

            var sizeV = psVortex.sizeOverLifetime;
            sizeV.enabled = true;
            sizeV.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1.25f, 1f, 0.18f));

            var colV = psVortex.colorOverLifetime;
            colV.enabled = true;
            colV.color = BuildFadeGradient(iceCyan, Color.white, 0.75f);
            psVortex.Play();

            // 2) Inward Ice Crystals (Kenney star_08)
            Texture2D crystalTex = lib != null ? (lib.crystalTexture ?? lib.magicTexture) : null;
            var psCrystals = CreateLayer(parent, "FrostCrystals", crystalTex, additive: true);
            psCrystals.transform.localPosition = new Vector3(0f, 0.055f, 0f);
            var mainC = psCrystals.main;
            mainC.duration = 1.5f;
            mainC.loop = true;
            mainC.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.15f);
            mainC.startSpeed = new ParticleSystem.MinMaxCurve(-0.10f, -0.05f); // Drawn inward toward molecule!
            mainC.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.024f);
            mainC.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            mainC.startColor = Color.Lerp(iceCyan, Color.white, 0.35f) * 1.45f;

            var shapeC = psCrystals.shape;
            shapeC.shapeType = ParticleSystemShapeType.Sphere;
            shapeC.radius = 0.072f;
            shapeC.radiusThickness = 0.15f;

            var emC = psCrystals.emission;
            emC.rateOverTime = 14f;
            emC.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });

            var rotC = psCrystals.rotationOverLifetime;
            rotC.enabled = true;
            rotC.z = 1.8f;

            var colC = psCrystals.colorOverLifetime;
            colC.enabled = true;
            colC.color = BuildFadeGradient(iceCyan, deepBlue, 0.95f);
            psCrystals.Play();

            // 3) Sinking Cold Vapor / Condensation Mist (Kenney smoke_04)
            Texture2D mistTex = lib != null ? (lib.smokeTexture ?? lib.softMistTexture) : null;
            var psMist = CreateLayer(parent, "ColdCondensationMist", mistTex, additive: false);
            psMist.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var mainM = psMist.main;
            mainM.duration = 1.6f;
            mainM.loop = true;
            mainM.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            mainM.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            mainM.startSize = new ParticleSystem.MinMaxCurve(0.038f, 0.068f);
            mainM.gravityModifier = 0.055f; // Cold mist sinks!
            mainM.startColor = new Color(0.68f, 0.92f, 1.0f, 0.28f);

            var shapeM = psMist.shape;
            shapeM.shapeType = ParticleSystemShapeType.Sphere;
            shapeM.radius = 0.032f;

            var emM = psMist.emission;
            emM.rateOverTime = 6f;

            var sizeM = psMist.sizeOverLifetime;
            sizeM.enabled = true;
            sizeM.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.45f));

            var colM = psMist.colorOverLifetime;
            colM.enabled = true;
            colM.color = BuildSmokeGradient(mainM.startColor.color);
            psMist.Play();

            if (enableDynamicLights)
            {
                AddDynamicPointLight(parent, iceCyan, 0.85f, 0.30f, flicker: false);
            }
        }

        // =====================================================================
        // Helpers: Gradients & Dynamic Point Light
        // =====================================================================
        private static ParticleSystem.MinMaxGradient BuildFadeGradient(Color start, Color end, float peakAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 0.65f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.14f), new GradientAlphaKey(peakAlpha * 0.6f, 0.65f), new GradientAlphaKey(0f, 1f) }
            );
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static ParticleSystem.MinMaxGradient BuildSmokeGradient(Color baseColor)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(baseColor, 0f), new GradientColorKey(baseColor, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(baseColor.a, 0.22f), new GradientAlphaKey(baseColor.a * 0.55f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            return new ParticleSystem.MinMaxGradient(g);
        }

        private static void AddDynamicPointLight(Transform parent, Color color, float intensity, float range, bool flicker, float pulseDecaySeconds = 0f)
        {
            var lightGo = new GameObject("VFX_PointLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;

            if (flicker || pulseDecaySeconds > 0f)
            {
                var ctrl = lightGo.AddComponent<VfxLightAnimator>();
                ctrl.Configure(intensity, flicker, pulseDecaySeconds);
            }
        }
    }

    /// <summary>
    /// Animates combustion flicker or initial synthesis flash decay on VFX point lights.
    /// </summary>
    public class VfxLightAnimator : MonoBehaviour
    {
        private Light targetLight;
        private float baseIntensity;
        private bool flicker;
        private float decayDuration;
        private float elapsed;
        private float noiseOffset;

        public void Configure(float intensity, bool enableFlicker, float decaySeconds)
        {
            targetLight = GetComponent<Light>();
            baseIntensity = intensity;
            flicker = enableFlicker;
            decayDuration = decaySeconds;
            noiseOffset = Random.Range(0f, 100f);
        }

        private void Update()
        {
            if (targetLight == null) return;
            elapsed += Time.deltaTime;

            float mult = 1f;
            if (decayDuration > 0f)
            {
                mult = Mathf.Clamp01(1f - (elapsed / decayDuration));
                mult *= mult;
            }

            if (flicker)
            {
                float n = Mathf.PerlinNoise(noiseOffset, Time.time * 11f);
                mult *= Mathf.Lerp(0.72f, 1.22f, n);
            }

            targetLight.intensity = baseIntensity * mult;
        }
    }
}
