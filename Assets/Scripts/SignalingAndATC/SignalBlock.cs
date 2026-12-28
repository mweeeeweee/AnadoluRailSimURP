using UnityEngine;

namespace AnadoluRailSim.SignalingAndATC
{
    public enum SignalAspect
    {
        Green,
        Yellow,
        Red
    }

    /// <summary>
    /// Railway block signal supporting Green / Yellow / Red aspects with emissive URP lamp indicators.
    /// </summary>
    public class SignalBlock : MonoBehaviour
    {
        [Tooltip("Arc distance along TrackSplineEvaluator where this signal stands.")]
        public float TrackDistanceMeters = 250f;
        public SignalAspect CurrentAspect = SignalAspect.Green;

        [Header("Lamp Renderers (Optional)")]
        public Renderer GreenLamp;
        public Renderer YellowLamp;
        public Renderer RedLamp;

        [Header("Optional Auto-Cycle for Demo")]
        public bool AutoCycleAspect;
        public float CycleIntervalSeconds = 18f;

        private float _cycleTimer;
        private static readonly int EmissionColorProp = Shader.PropertyToID("_EmissionColor");

        private void Start()
        {
            ApplyAspectVisuals();
        }

        private void Update()
        {
            if (AutoCycleAspect)
            {
                _cycleTimer += Time.deltaTime;
                if (_cycleTimer >= CycleIntervalSeconds)
                {
                    _cycleTimer = 0f;
                    CurrentAspect = (SignalAspect)(((int)CurrentAspect + 1) % 3);
                    ApplyAspectVisuals();
                }
            }
        }

        public void SetAspect(SignalAspect aspect)
        {
            CurrentAspect = aspect;
            ApplyAspectVisuals();
        }

        public float GetPermittedSpeedKmh()
        {
            return CurrentAspect switch
            {
                SignalAspect.Green => 120f,
                SignalAspect.Yellow => 60f,
                SignalAspect.Red => 0f,
                _ => 0f
            };
        }

        private void ApplyAspectVisuals()
        {
            SetLampEmission(GreenLamp, CurrentAspect == SignalAspect.Green ? new Color(0.15f, 1.0f, 0.35f) * 3.5f : Color.black);
            SetLampEmission(YellowLamp, CurrentAspect == SignalAspect.Yellow ? new Color(1.0f, 0.72f, 0.1f) * 3.5f : Color.black);
            SetLampEmission(RedLamp, CurrentAspect == SignalAspect.Red ? new Color(1.0f, 0.15f, 0.12f) * 4.0f : Color.black);
        }

        private static void SetLampEmission(Renderer r, Color hdrColor)
        {
            if (r == null) return;
            MaterialPropertyBlock mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionColorProp, hdrColor);
            r.SetPropertyBlock(mpb);
        }
    }
}
