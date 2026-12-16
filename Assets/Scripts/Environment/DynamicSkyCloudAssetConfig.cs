using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Holds direct references to the selected Tenkoku high-resolution cloud & night starfield textures
    /// plus the native Unity 6 URP Dynamic Sky & Clouds shader, stored in Resources/Environment so both
    /// Unity Editor and standalone player builds always render crisp clouds with zero manual setup.
    /// </summary>
    [CreateAssetMenu(fileName = "DynamicSkyCloudAssetConfig", menuName = "Valley of Legacy/Environment/Dynamic Sky Cloud Config")]
    public class DynamicSkyCloudAssetConfig : ScriptableObject
    {
        public Shader SkyCloudShader;
        public Texture2D CloudsTextureA;
        public Texture2D CloudsTextureB;
        public Texture2D StarfieldTexture;
        public Texture2D MoonTexture;
    }
}
