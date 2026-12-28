using UnityEngine;
using UnityEngine.UI;
using AnadoluRailSim.TrainPhysicsAndBraking;
using AnadoluRailSim.SignalingAndATC;
using AnadoluRailSim.WetSurfaceAndLighting;
using AnadoluRailSim.ParticlesAndAudio;

namespace AnadoluRailSim.MobileHUDAndPerf
{
    /// <summary>
    /// Mobile-optimized 60 FPS bootstrap & touch cab HUD controller binding throttle/brake lever,
    /// camera switcher, horn, headlights, rain wetness, ATC warning banners, and live telemetry.
    /// </summary>
    public class MobileHUDController : MonoBehaviour
    {
        [Header("Module References")]
        public TrainPhysicsController Train;
        public ATCSystemController ATC;
        public WetSurfaceAndLightingController Lighting;
        public TrainAudioAndShake AudioShake;
        public TrainCameraController CameraCtrl;

        [Header("Touch Controls (uGUI)")]
        public Slider ThrottleBrakeSlider; // -1..+1
        public Slider RainSlider;          // 0..1
        public Button EmergencyBrakeButton;
        public Button CameraSwitchButton;
        public Button HornButton;
        public Button HeadlightButton;

        [Header("Telemetry Labels")]
        public Text SpeedText;
        public Text GradeCantText;
        public Text BrakeAdhesionText;
        public Text ATCSignalText;
        public Text ATCWarningBanner;
        public Text CameraLabelText;
        public Text FpsText;

        private float _fpsTimer;
        private int _fpsFrames;

        private void Awake()
        {
            // Enforce crisp 60 FPS mobile target & keep screen awake
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        private void Start()
        {
            if (ThrottleBrakeSlider != null)
            {
                ThrottleBrakeSlider.minValue = -1f;
                ThrottleBrakeSlider.maxValue = 1f;
                ThrottleBrakeSlider.value = Train != null ? Train.CombinedLever : 0.3f;
                ThrottleBrakeSlider.onValueChanged.AddListener(v => Train?.SetCombinedLever(v));
            }
            if (RainSlider != null)
            {
                RainSlider.minValue = 0f;
                RainSlider.maxValue = 1f;
                RainSlider.value = Lighting != null ? Lighting.RainIntensity : 0.35f;
                RainSlider.onValueChanged.AddListener(v => Lighting?.SetRainIntensity(v));
            }
            if (EmergencyBrakeButton != null)
            {
                EmergencyBrakeButton.onClick.AddListener(() =>
                {
                    Train?.TriggerEmergencyBrake();
                    if (ThrottleBrakeSlider != null) ThrottleBrakeSlider.value = -1f;
                });
            }
            if (CameraSwitchButton != null)
            {
                CameraSwitchButton.onClick.AddListener(() =>
                {
                    CameraCtrl?.CycleCameraMode();
                    if (CameraLabelText != null && CameraCtrl != null) CameraLabelText.text = CameraCtrl.GetModeLabelTr();
                });
            }
            if (HornButton != null)
            {
                HornButton.onClick.AddListener(() => AudioShake?.PlayHorn());
            }
            if (HeadlightButton != null)
            {
                HeadlightButton.onClick.AddListener(() => Lighting?.ToggleHeadlights());
            }
        }

        private void Update()
        {
            if (Train != null)
            {
                if (SpeedText != null)
                    SpeedText.text = $"{Train.SpeedKmh:0} km/s";

                if (GradeCantText != null)
                    GradeCantText.text = $"Eğim {Train.LeadFrame.Grade * 100f:+0.0;-0.0}% | Yatım {Train.LeadFrame.CantRadians * Mathf.Rad2Deg:0.0}°";

                if (BrakeAdhesionText != null)
                {
                    string slip = Train.IsWheelSlipping ? " [PATİNAJ]" : "";
                    BrakeAdhesionText.text = $"Hava {Train.AirBrakePressureBar:0.0} bar | μ={Train.CurrentAdhesionMu:0.00} | Durma {Train.EstimatedBrakingDistanceMeters:0} m{slip}";
                }
            }

            if (ATC != null)
            {
                if (ATCSignalText != null)
                    ATCSignalText.text = $"Sinyal: {ATC.NextSignalAspect} ({ATC.NextSignalDistanceMeters:0} m) | Limit: {ATC.ActiveSpeedLimitKmh:0} km/s";

                if (ATCWarningBanner != null)
                {
                    ATCWarningBanner.gameObject.SetActive(ATC.WarningActive);
                    ATCWarningBanner.text = ATC.WarningMessage;
                }
            }

            // Lightweight FPS readout
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                if (FpsText != null) FpsText.text = $"{Mathf.RoundToInt(_fpsFrames / _fpsTimer)} FPS";
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }
        }
    }
}
