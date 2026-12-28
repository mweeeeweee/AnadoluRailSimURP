using UnityEngine;
using AnadoluRailSim.TrainPhysicsAndBraking;
using AnadoluRailSim.ParticlesAndAudio;

namespace AnadoluRailSim.MobileHUDAndPerf
{
    public enum TrainCameraMode
    {
        ExteriorChase = 0,
        CabView = 1,
        BogieView = 2
    }

    /// <summary>
    /// Smoothly transitions between Cab, Bogie, and Exterior Chase cameras with speed-driven
    /// dynamic FOV widening and damped cab/joint/switch shake.
    /// </summary>
    public class TrainCameraController : MonoBehaviour
    {
        public TrainPhysicsController Train;
        public TrainAudioAndShake AudioShake;
        public Camera TargetCamera;
        public Transform CabAnchor;
        public Transform BogieAnchor;

        public TrainCameraMode CurrentMode = TrainCameraMode.ExteriorChase;
        public float BaseFov = 58f;
        public float MaxFovBoost = 10f;
        public float FollowSharpness = 6.5f;

        private Vector3 _smoothPos;
        private Vector3 _smoothLook;
        private bool _initialized;

        public void CycleCameraMode()
        {
            CurrentMode = (TrainCameraMode)(((int)CurrentMode + 1) % 3);
        }

        public string GetModeLabelTr()
        {
            return CurrentMode switch
            {
                TrainCameraMode.CabView => "KABİN",
                TrainCameraMode.BogieView => "BOGİ",
                _ => "DIŞ TAKİP"
            };
        }

        private void LateUpdate()
        {
            if (TargetCamera == null) TargetCamera = Camera.main;
            if (TargetCamera == null || Train == null) return;

            float dt = Time.deltaTime;
            var f = Train.LeadFrame;
            float spdRatio = Mathf.Clamp01(Train.SpeedMps / Mathf.Max(1f, Train.MaxSpeedKmh / 3.6f));

            // Dynamic FOV widens smoothly with speed
            float targetFov = (CurrentMode == TrainCameraMode.CabView ? 62f : BaseFov) + spdRatio * MaxFovBoost;
            TargetCamera.fieldOfView = Mathf.Lerp(TargetCamera.fieldOfView, targetFov, dt * 4.5f);

            Vector3 desiredPos;
            Vector3 desiredLook;
            Vector3 desiredUp = Vector3.up;

            if (CurrentMode == TrainCameraMode.CabView && CabAnchor != null)
            {
                desiredPos = CabAnchor.position;
                desiredLook = CabAnchor.position + CabAnchor.forward * 40f;
                desiredUp = CabAnchor.up;
            }
            else if (CurrentMode == TrainCameraMode.BogieView && BogieAnchor != null)
            {
                desiredPos = BogieAnchor.position + BogieAnchor.right * 3.8f + Vector3.up * 1.15f - BogieAnchor.forward * 4.2f;
                desiredLook = BogieAnchor.position + BogieAnchor.forward * 5.0f + Vector3.up * 0.45f;
            }
            else
            {
                desiredPos = f.Position - f.Tangent * 26f + f.Right * 9.5f + Vector3.up * 7.2f;
                desiredLook = f.Position + f.Tangent * 18f + Vector3.up * 2.5f;
            }

            if (!_initialized)
            {
                _smoothPos = desiredPos;
                _smoothLook = desiredLook;
                _initialized = true;
            }
            else
            {
                float t = CurrentMode == TrainCameraMode.CabView ? Mathf.Clamp01(dt * 18f) : Mathf.Clamp01(dt * FollowSharpness);
                _smoothPos = Vector3.Lerp(_smoothPos, desiredPos, t);
                _smoothLook = Vector3.Lerp(_smoothLook, desiredLook, t);
            }

            Vector3 shake = AudioShake != null ? AudioShake.CurrentShakeOffset : Vector3.zero;
            TargetCamera.transform.position = _smoothPos + TargetCamera.transform.TransformDirection(shake);
            TargetCamera.transform.rotation = Quaternion.LookRotation((_smoothLook - _smoothPos).normalized, desiredUp);
        }
    }
}
