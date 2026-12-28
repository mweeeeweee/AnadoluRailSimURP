using UnityEngine;
using AnadoluRailSim.TrainPhysicsAndBraking;

namespace AnadoluRailSim.WetSurfaceAndLighting
{
    /// <summary>
    /// Coordinates rain-driven wet PBR shaders, fog density, volumetric headlight cone intensity,
    /// and automatic sun/ambient lighting transition when entering or exiting mountain tunnels.
    /// </summary>
    public class WetSurfaceAndLightingController : MonoBehaviour
    {
        [Header("References")]
        public TrainPhysicsController Train;
        public Light SunLight;
        public Light[] HeadlightSpots;
        public Renderer[] VolumetricConeRenderers;
        public Material[] WetSurfaceMaterials;

        [Header("Environment State")]
        [Range(0f, 1f)] public float RainIntensity = 0.35f;
        [Range(0f, 1f)] public float FogFactor = 0.45f;
        public bool HeadlightsOn = true;

        [Header("Tunnel Auto Lighting")]
        public Color OutdoorFogColor = new Color(0.68f, 0.75f, 0.80f);
        public Color TunnelFogColor = new Color(0.05f, 0.06f, 0.07f);
        public float OutdoorSunIntensity = 2.1f;
        public float OutdoorFogDensity = 0.0028f;
        public float TunnelFogDensity = 0.014f;

        private static readonly int GlobalRainProp = Shader.PropertyToID("_GlobalRainIntensity");
        private static readonly int BeamIntensityProp = Shader.PropertyToID("_Intensity");
        private float _smoothTunnelBlend;

        private void Update()
        {
            float targetTunnel = (Train != null && Train.LeadFrame.InTunnel) ? Train.LeadFrame.TunnelBlend : 0f;
            _smoothTunnelBlend = Mathf.Lerp(_smoothTunnelBlend, targetTunnel, Time.deltaTime * 4.5f);

            // Sync rain wetness into physics adhesion + global shader property
            if (Train != null)
            {
                Train.RainIntensity = RainIntensity;
            }
            Shader.SetGlobalFloat(GlobalRainProp, RainIntensity);

            // Smooth tunnel transition lighting & fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(OutdoorFogColor, TunnelFogColor, _smoothTunnelBlend);
            float baseFog = Mathf.Lerp(0.0012f, OutdoorFogDensity, Mathf.Max(FogFactor, RainIntensity * 0.8f));
            RenderSettings.fogDensity = Mathf.Lerp(baseFog, TunnelFogDensity, _smoothTunnelBlend);

            if (SunLight != null)
            {
                SunLight.intensity = OutdoorSunIntensity * (1f - _smoothTunnelBlend * 0.94f) * Mathf.Lerp(1f, 0.55f, RainIntensity);
            }

            // Dynamic headlight cones boost automatically inside fog, rain, and tunnels
            float boost = Mathf.Clamp01(Mathf.Max(_smoothTunnelBlend, FogFactor * 0.55f, RainIntensity * 0.45f));
            if (HeadlightSpots != null)
            {
                foreach (Light spot in HeadlightSpots)
                {
                    if (spot == null) continue;
                    spot.enabled = HeadlightsOn;
                    spot.intensity = Mathf.Lerp(14f, 52f, boost);
                }
            }

            if (VolumetricConeRenderers != null)
            {
                float coneIntensity = HeadlightsOn ? Mathf.Lerp(0.14f, 0.62f, boost) : 0f;
                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                foreach (Renderer r in VolumetricConeRenderers)
                {
                    if (r == null) continue;
                    r.enabled = HeadlightsOn;
                    r.GetPropertyBlock(mpb);
                    mpb.SetFloat(BeamIntensityProp, coneIntensity);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        public void SetRainIntensity(float value)
        {
            RainIntensity = Mathf.Clamp01(value);
        }

        public void ToggleHeadlights()
        {
            HeadlightsOn = !HeadlightsOn;
        }
    }
}
