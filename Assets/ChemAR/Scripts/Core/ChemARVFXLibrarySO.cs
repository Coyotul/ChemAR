using UnityEngine;

namespace ChemAR.Core
{
    /// <summary>
    /// Holds direct asset references (prefabs and particle textures) inside Resources
    /// so realistic URP VFX assets are included in standalone/mobile builds.
    /// </summary>
    [CreateAssetMenu(fileName = "ChemAR_VFXLibrary", menuName = "ChemAR/VFX Library", order = 2)]
    public class ChemARVFXLibrarySO : ScriptableObject
    {
        [Header("Vefects Free Fire URP Prefabs")]
        public GameObject fireSmallSmokePrefab;
        public GameObject fireSmallPrefab;
        public GameObject fireMediumSmokePrefab;

        [Header("Kenney Particle Textures (Transparent)")]
        public Texture2D flameTexture;
        public Texture2D flameAltTexture;
        public Texture2D smokeTexture;
        public Texture2D softMistTexture;
        public Texture2D sparkTexture;
        public Texture2D traceTexture;
        public Texture2D flareTexture;
        public Texture2D glowTexture;
        public Texture2D ringTexture;
        public Texture2D bubbleTexture;
        public Texture2D crystalTexture;
        public Texture2D magicTexture;
        public Texture2D vortexTexture;
    }
}
