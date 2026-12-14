using UnityEngine;

namespace Game.Shaders
{
    /// <summary>
    /// Drives the "Game/Fog/VerticalFog" full-screen pass (added to every URP renderer as a
    /// Full Screen Pass Renderer Feature). Values are pushed as global shader properties, so the
    /// fog is visible only while an enabled controller exists in a loaded scene.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class VerticalFogController : MonoBehaviour
    {
        [Header("Colour")]
        [SerializeField, ColorUsage(false, true)] private Color fogColor = new Color(0.78f, 0.84f, 0.86f);
        [SerializeField, ColorUsage(false, true)] private Color topColor = new Color(0.72f, 0.80f, 0.88f);
        [Tooltip("Height above Base Height where the colour has fully turned into Top Color.")]
        [SerializeField, Min(0.01f)] private float colorGradientHeight = 25f;

        [Header("Height")]
        [Tooltip("World Y where the fog is at full density. Fog thins out exponentially above it.")]
        [SerializeField] private float baseHeight = -1f;
        [Tooltip("How fast the fog thins with height. Higher = thinner, lower-lying layer.")]
        [SerializeField, Range(0.005f, 1f)] private float heightFalloff = 0.2f;
        [Tooltip("Density at Base Height (per metre).")]
        [SerializeField, Range(0f, 0.3f)] private float density = 0.03f;

        [Header("Distance")]
        [Tooltip("No fog closer than this to the camera.")]
        [SerializeField, Min(0f)] private float startDistance = 8f;
        [Tooltip("Distance used for sky pixels (no geometry). Hides the camera far-clip edge.")]
        [SerializeField, Min(1f)] private float skyDistance = 220f;
        [SerializeField, Range(0f, 1f)] private float skyFogAmount = 1f;
        [SerializeField, Range(0f, 1f)] private float maxOpacity = 0.95f;

        [Header("Sun scattering")]
        [Tooltip("Leave empty to use RenderSettings.sun / the first directional light.")]
        [SerializeField] private Light sun;
        [SerializeField, Min(0f)] private float sunScatterIntensity = 0.35f;
        [SerializeField, Range(1f, 64f)] private float sunScatterExponent = 8f;

        [Header("Drifting noise")]
        [SerializeField, Min(0f)] private float noiseScale = 0.04f;
        [SerializeField, Range(0f, 1f)] private float noiseStrength = 0.35f;
        [SerializeField] private Vector2 wind = new Vector2(1.2f, 0.6f);

        private static readonly int EnabledId  = Shader.PropertyToID("_VFog_Enabled");
        private static readonly int ColorId    = Shader.PropertyToID("_VFog_Color");
        private static readonly int TopColorId = Shader.PropertyToID("_VFog_TopColor");
        private static readonly int HeightId   = Shader.PropertyToID("_VFog_Height");
        private static readonly int DistanceId = Shader.PropertyToID("_VFog_Distance");
        private static readonly int SunDirId   = Shader.PropertyToID("_VFog_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_VFog_SunColor");
        private static readonly int NoiseId    = Shader.PropertyToID("_VFog_Noise");

        public float Density { get => density; set => density = Mathf.Max(0f, value); }
        public float BaseHeight { get => baseHeight; set => baseHeight = value; }

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();
        private void LateUpdate() => Apply();
        private void OnDisable() => Shader.SetGlobalFloat(EnabledId, 0f);

        private void Apply()
        {
            if (!isActiveAndEnabled) return;

            Shader.SetGlobalFloat(EnabledId, 1f);
            Shader.SetGlobalColor(ColorId, fogColor.linear);
            Shader.SetGlobalColor(TopColorId, topColor.linear);
            Shader.SetGlobalVector(HeightId, new Vector4(baseHeight, heightFalloff, density, colorGradientHeight));
            Shader.SetGlobalVector(DistanceId, new Vector4(startDistance, skyDistance, skyFogAmount, maxOpacity));
            Shader.SetGlobalVector(NoiseId, new Vector4(noiseScale, noiseStrength, wind.x, wind.y));

            Light l = ResolveSun();
            if (l != null)
            {
                Shader.SetGlobalVector(SunDirId, (Vector4)(-l.transform.forward) + new Vector4(0, 0, 0, sunScatterExponent));
                Shader.SetGlobalColor(SunColorId, l.color.linear * l.intensity * sunScatterIntensity);
            }
            else
            {
                Shader.SetGlobalVector(SunDirId, new Vector4(0, 1, 0, sunScatterExponent));
                Shader.SetGlobalColor(SunColorId, Color.black);
            }
        }

        private Light ResolveSun()
        {
            if (sun != null) return sun;
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (Light l in FindObjectsByType<Light>())
                if (l.type == LightType.Directional && l.isActiveAndEnabled) { sun = l; return l; }
            return null;
        }
    }
}
