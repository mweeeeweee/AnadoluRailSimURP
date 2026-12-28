using UnityEngine;
using AnadoluRailSim.TrackSplineAndLOD;

namespace AnadoluRailSim.TrainPhysicsAndBraking
{
    /// <summary>
    /// Simulates independent front/rear bogies seated directly on the banked railway spline,
    /// rotating wheelsets, and a spring-damper car body suspension (bounce, curve roll, brake pitch).
    /// </summary>
    public class BogieSuspensionRig : MonoBehaviour
    {
        [Header("Dimensions")]
        public float VehicleLengthMeters = 18.0f;
        public float CouplerGapMeters = 0.7f;
        public float BogieHalfSpanMeters = 5.4f;
        public float WheelRadiusMeters = 0.50f;

        [Header("Rig Transforms")]
        public Transform FrontBogie;
        public Transform RearBogie;
        public Transform CarBody;
        public Transform[] WheelSets;

        [Header("Suspension Spring-Damper")]
        public float BounceStiffness = 38f;
        public float BounceDamping = 6.8f;
        public float RollStiffness = 26f;
        public float RollDamping = 5.4f;
        public float PitchStiffness = 22f;
        public float PitchDamping = 5.2f;

        public float CurrentBounce { get; private set; }
        public float CurrentRollRad { get; private set; }
        public float CurrentPitchRad { get; private set; }

        private float _bounceVel;
        private float _rollVel;
        private float _pitchVel;
        private float _wheelAngleDeg;
        private int _lastJointIdx = -1;

        public void UpdateRig(TrackSplineEvaluator track, float centerDistance, float speedMps, float accelMps2, float dt)
        {
            TrackFrame fFront = track.EvaluateAtDistance(centerDistance + BogieHalfSpanMeters);
            TrackFrame fRear = track.EvaluateAtDistance(centerDistance - BogieHalfSpanMeters);
            TrackFrame fCenter = track.EvaluateAtDistance(centerDistance);

            float railY = track.RailHeadHeight;

            if (FrontBogie != null)
            {
                FrontBogie.SetPositionAndRotation(fFront.Position + fFront.Up * railY, fFront.Rotation);
            }
            if (RearBogie != null)
            {
                RearBogie.SetPositionAndRotation(fRear.Position + fRear.Up * railY, fRear.Rotation);
            }

            // Spin steel wheelsets proportionally to linear speed
            _wheelAngleDeg += (speedMps / Mathf.Max(0.1f, WheelRadiusMeters)) * Mathf.Rad2Deg * dt;
            if (WheelSets != null)
            {
                for (int i = 0; i < WheelSets.Length; i++)
                {
                    if (WheelSets[i] != null)
                    {
                        WheelSets[i].localRotation = Quaternion.Euler(_wheelAngleDeg, 0f, 0f);
                    }
                }
            }

            // Rail joint micro-jolt impulse
            int jIdx = Mathf.FloorToInt(fFront.Distance / Mathf.Max(1f, track.JointSpacingMeters));
            if (_lastJointIdx >= 0 && jIdx != _lastJointIdx && speedMps > 1.2f)
            {
                float impulse = Mathf.Min(speedMps * 0.012f, 0.42f);
                _bounceVel -= impulse;
                _rollVel += Random.Range(-0.18f, 0.18f) * impulse;
            }
            _lastJointIdx = jIdx;

            // Harmonic vibration on switches & bridges
            float jitter = 0f;
            if (fCenter.InSwitchZone) jitter = Mathf.Sin(Time.time * 34f) * Mathf.Min(speedMps * 0.009f, 0.25f);
            else if (fCenter.OnBridge) jitter = Mathf.Sin(Time.time * 21f) * Mathf.Min(speedMps * 0.005f, 0.14f);

            _bounceVel += (-BounceStiffness * CurrentBounce - BounceDamping * _bounceVel + jitter) * dt;
            CurrentBounce = Mathf.Clamp(CurrentBounce + _bounceVel * dt, -0.09f, 0.09f);

            // Centrifugal roll in curves (partially offset by rail superelevation/cant)
            float latAccel = speedMps * speedMps * fCenter.Curvature;
            float cantCancel = 9.81f * Mathf.Sin(fCenter.CantRadians);
            float targetRoll = Mathf.Clamp(-(latAccel - cantCancel) * 0.022f, -0.065f, 0.065f);
            _rollVel += (RollStiffness * (targetRoll - CurrentRollRad) - RollDamping * _rollVel) * dt;
            CurrentRollRad += _rollVel * dt;

            // Acceleration squat / braking nose dive
            float targetPitch = Mathf.Clamp(-accelMps2 * 0.012f, -0.028f, 0.028f);
            _pitchVel += (PitchStiffness * (targetPitch - CurrentPitchRad) - PitchDamping * _pitchVel) * dt;
            CurrentPitchRad += _pitchVel * dt;

            // Place car body bridging between front & rear bogies
            Vector3 midPos = Vector3.Lerp(fRear.Position, fFront.Position, 0.5f) + fCenter.Up * (railY + CurrentBounce);
            Vector3 fwd = (fFront.Position - fRear.Position).normalized;
            Vector3 up = Vector3.Lerp(fRear.Up, fFront.Up, 0.5f).normalized;
            Quaternion baseRot = Quaternion.LookRotation(fwd, up);
            Quaternion suspRot = Quaternion.Euler(CurrentPitchRad * Mathf.Rad2Deg, 0f, CurrentRollRad * Mathf.Rad2Deg);

            if (CarBody != null)
            {
                CarBody.SetPositionAndRotation(midPos, baseRot * suspRot);
            }
            else
            {
                transform.SetPositionAndRotation(midPos, baseRot * suspRot);
            }
        }
    }
}
