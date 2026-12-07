using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Holds direct asset references to the Nyxis_GrassInteractionSystem mesh, material, shader, and texture
    /// inside Resources/Environment/InteractiveGrassAssetConfig so both Editor Play Mode and standalone builds
    /// pack and render the exact interactive grass assets automatically.
    /// </summary>
    public class InteractiveGrassAssetConfig : ScriptableObject
    {
        public Mesh GrassPatchMesh;
        public Material BaseGrassMaterial;
        public Shader GrassShader;
        public Texture2D GrassBladeTexture;
    }
}
