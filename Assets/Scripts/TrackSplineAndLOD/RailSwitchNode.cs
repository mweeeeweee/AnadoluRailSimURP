using UnityEngine;

namespace AnadoluRailSim.TrackSplineAndLOD
{
    /// <summary>
    /// Interactive railway turnout / switch (makas) providing smooth S-curve lateral divergence
    /// between the main track and an adjacent siding branch.
    /// </summary>
    public class RailSwitchNode : MonoBehaviour
    {
        [Tooltip("Arc distance along the main TrackSplineEvaluator where the switch blade begins.")]
        public float StartDistanceMeters = 135f;

        [Tooltip("Total turnout transition length in meters.")]
        public float LengthMeters = 36f;

        [Tooltip("Lateral offset at the end of the turnout (positive = right, negative = left).")]
        public float DivergingOffsetMeters = 3.8f;

        [Tooltip("True sends the train onto the diverging siding; false stays straight on the main line.")]
        public bool IsDiverging;

        [Header("Visual Switch Blade")]
        public Transform AnimatedBlade;
        public float BladeMaxAngleDeg = 4.2f;

        private float _currentBlend;

        private void Update()
        {
            float target = IsDiverging ? 1f : 0f;
            _currentBlend = Mathf.MoveTowards(_currentBlend, target, Time.deltaTime * 1.4f);

            if (AnimatedBlade != null)
            {
                float sign = Mathf.Sign(DivergingOffsetMeters);
                AnimatedBlade.localRotation = Quaternion.Euler(0f, _currentBlend * BladeMaxAngleDeg * sign, 0f);
            }
        }

        public void ToggleSwitch()
        {
            IsDiverging = !IsDiverging;
        }

        public bool TrySampleOffset(float s, out float lateralOffset, out float yawDeg)
        {
            lateralOffset = 0f;
            yawDeg = 0f;

            if (!IsDiverging && _currentBlend <= 0.001f) return false;
            if (s < StartDistanceMeters || s > StartDistanceMeters + LengthMeters) return false;

            float u = Mathf.Clamp01((s - StartDistanceMeters) / Mathf.Max(1f, LengthMeters));
            // Smoothstep S-curve transition for realistic turnout geometry
            float smooth = u * u * (3f - 2f * u);
            float dSmoothDu = 6f * u * (1f - u);

            lateralOffset = smooth * DivergingOffsetMeters * _currentBlend;
            float slope = (dSmoothDu * DivergingOffsetMeters * _currentBlend) / Mathf.Max(1f, LengthMeters);
            yawDeg = Mathf.Atan(slope) * Mathf.Rad2Deg;
            return true;
        }
    }
}
