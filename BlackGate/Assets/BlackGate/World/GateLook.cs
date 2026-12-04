using UnityEngine;
using UnityEngine.Rendering;

namespace BlackGate
{
    /// <summary>Scene-wide lighting that both the game and the look-development renders share.</summary>
    public static class GateLook
    {
        public static void Atmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.03f, 0.036f, 0.042f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.010f, 0.014f, 0.018f);
            RenderSettings.fogDensity = 0.06f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            DynamicGI.UpdateEnvironment();
        }
    }
}
