using System;
using UnityEngine;
using AnadoluRailSim.TrackSplineAndLOD;

namespace AnadoluRailSim.TrainPhysicsAndBraking
{
    /// <summary>
    /// Longitudinal railway traction and braking simulation:
    /// - Traction motor throttle curve
    /// - Dynamic (electric) brake blended with pneumatic air brake (simulated pipe pressure)
    /// - Grade gravity weight (m * g * grade)
    /// - Rain-dependent wheel-rail adhesion loss (slip & extended braking distance)
    /// </summary>
    public class TrainPhysicsController : MonoBehaviour
    {
        [Header("References")]
        public TrackSplineEvaluator Track;
        public BogieSuspensionRig[] ConsistVehicles;

        [Header("Mass & Traction")]
        public float TotalMassKg = 240000f;          // Loco + 3 coaches
        public float MaxTractiveEffortN = 280000f;   // 280 kN
        public float MaxSpeedKmh = 140f;

        [Header("Braking System")]
        public float MaxDynamicBrakeN = 175000f;
        public float MaxAirBrakeN = 320000f;
        public float EmergencyBrakeN = 430000f;
        [Tooltip("Air brake pipe pressure build/release rate (bar/s).")]
        public float AirBrakePipeRate = 0.65f;
        public float MaxBrakePipeBar = 5.0f;

        [Header("Adhesion / Wet Rail Grip")]
        [Range(0f, 1f)] public float RainIntensity = 0.35f;
        public float DryAdhesionMu = 0.36f;
        public float WetAdhesionMu = 0.14f;
        [Tooltip("Fraction of train mass on braked/driven axles.")]
        public float AdhesiveWeightRatio = 0.85f;

        [Header("Controls (-1 = Full Brake, 0 = Coast, +1 = Full Throttle)")]
        [Range(-1f, 1f)] public float CombinedLever = 0.30f;
        [Range(0f, 1f)] public float ThrottleInput;
        [Range(0f, 1f)] public float DynamicBrakeInput;
        [Range(0f, 1f)] public float AirBrakeInput;
        public bool EmergencyBrakeActive;

        [Header("Initial State")]
        public float LeadDistanceMeters = 35f;
        public float InitialSpeedKmh = 36f;

        // Live Telemetry
        public float SpeedMps { get; private set; }
        public float SpeedKmh => SpeedMps * 3.6f;
        public float AccelerationMps2 { get; private set; }
        public float AirBrakePressureBar { get; private set; } // 0..5 bar applied cylinder pressure
        public float CurrentAdhesionMu { get; private set; }
        public float EstimatedBrakingDistanceMeters { get; private set; }
        public bool IsWheelSlipping { get; private set; }
        public TrackFrame LeadFrame { get; private set; }

        public event Action<float> OnJointCrossed;        // payload: speedMps
        public event Action<bool> OnEmergencyBrakeChanged;

        private int _lastJointIndex = -1;
        private float _appliedAirFactor;

        private void Start()
        {
            SpeedMps = InitialSpeedKmh / 3.6f;
            if (Track != null)
            {
                Track.EnsureBuilt();
                LeadFrame = Track.EvaluateAtDistance(LeadDistanceMeters);
            }
        }

        public void SetCombinedLever(float value)
        {
            CombinedLever = Mathf.Clamp(value, -1f, 1f);
            if (CombinedLever >= 0f)
            {
                ThrottleInput = CombinedLever;
                DynamicBrakeInput = 0f;
                AirBrakeInput = 0f;
                if (EmergencyBrakeActive && CombinedLever > 0.05f)
                {
                    ReleaseEmergencyBrake();
                }
            }
            else
            {
                ThrottleInput = 0f;
                float b = -CombinedLever;
                // First 45% uses dynamic (regenerative) brake; deeper applies pneumatic air brake too
                DynamicBrakeInput = Mathf.Clamp01(b / 0.45f);
                AirBrakeInput = Mathf.Clamp01((b - 0.2f) / 0.8f);
            }
        }

        public void TriggerEmergencyBrake()
        {
            if (EmergencyBrakeActive) return;
            EmergencyBrakeActive = true;
            CombinedLever = -1f;
            ThrottleInput = 0f;
            DynamicBrakeInput = 1f;
            AirBrakeInput = 1f;
            OnEmergencyBrakeChanged?.Invoke(true);
        }

        public void ReleaseEmergencyBrake()
        {
            if (!EmergencyBrakeActive) return;
            EmergencyBrakeActive = false;
            OnEmergencyBrakeChanged?.Invoke(false);
        }

        private void FixedUpdate()
        {
            if (Track == null) return;
            float dt = Time.fixedDeltaTime;

            // Sync combined lever inputs if changed via Inspector or HUD
            if (!EmergencyBrakeActive)
            {
                SetCombinedLever(CombinedLever);
            }

            LeadFrame = Track.EvaluateAtDistance(LeadDistanceMeters);

            // 1. Dynamic wet-rail adhesion coefficient (rain causes significant grip loss)
            float rainSlipFactor = Mathf.SmoothStep(0f, 1f, RainIntensity);
            CurrentAdhesionMu = Mathf.Lerp(DryAdhesionMu, WetAdhesionMu, rainSlipFactor);
            float maxAdhesiveForceN = TotalMassKg * 9.81f * AdhesiveWeightRatio * CurrentAdhesionMu;

            // 2. Pneumatic air brake cylinder pressure lag (realistic delayed response)
            float targetAir = EmergencyBrakeActive ? 1f : AirBrakeInput;
            float rate = targetAir > _appliedAirFactor ? (EmergencyBrakeActive ? AirBrakePipeRate * 2.5f : AirBrakePipeRate) : AirBrakePipeRate * 0.85f;
            _appliedAirFactor = Mathf.MoveTowards(_appliedAirFactor, targetAir, rate * dt);
            AirBrakePressureBar = _appliedAirFactor * MaxBrakePipeBar;

            // 3. Requested traction force (tapering cleanly with speed)
            float maxSpeedMps = MaxSpeedKmh / 3.6f;
            float speedRatio = Mathf.Clamp01(SpeedMps / Mathf.Max(1f, maxSpeedMps));
            float rawTractionN = ThrottleInput * MaxTractiveEffortN * (1f - 0.62f * speedRatio * speedRatio);

            // 4. Requested braking force (dynamic fades near zero speed; air holds firm)
            float dynFade = Mathf.Clamp01(SpeedMps / 4.0f);
            float rawBrakeN = DynamicBrakeInput * MaxDynamicBrakeN * dynFade + _appliedAirFactor * MaxAirBrakeN;
            if (EmergencyBrakeActive)
            {
                rawBrakeN = Mathf.Max(rawBrakeN, EmergencyBrakeN * (0.4f + 0.6f * _appliedAirFactor));
            }

            // 5. Wheel-rail slip clamping! If requested force exceeds wet adhesion limit, wheels slip/slide.
            IsWheelSlipping = false;
            float clampedTractionN = rawTractionN;
            float clampedBrakeN = rawBrakeN;

            if (rawTractionN > maxAdhesiveForceN)
            {
                clampedTractionN = maxAdhesiveForceN * 0.86f; // dynamic slip drops grip further
                IsWheelSlipping = SpeedMps > 0.5f;
            }
            if (rawBrakeN > maxAdhesiveForceN && SpeedMps > 0.5f)
            {
                clampedBrakeN = maxAdhesiveForceN * 0.82f; // wheel slide extends braking distance on wet rail!
                IsWheelSlipping = true;
            }

            // 6. Grade gravity resistance + Davis aerodynamic/rolling resistance
            float gradeForceN = TotalMassKg * 9.81f * LeadFrame.Grade;
            float dragForceN = 2800f + 95f * SpeedMps + 8.5f * SpeedMps * SpeedMps;

            float netForceN = clampedTractionN - clampedBrakeN - gradeForceN - (SpeedMps > 0.01f ? dragForceN : 0f);
            AccelerationMps2 = netForceN / TotalMassKg;

            SpeedMps = Mathf.Clamp(SpeedMps + AccelerationMps2 * dt, 0f, maxSpeedMps);
            LeadDistanceMeters = Track.WrapDistance(LeadDistanceMeters + SpeedMps * dt);

            // Estimate emergency stopping distance on current grade & wet rail adhesion
            float effDecel = Mathf.Max(0.25f, (Mathf.Min(EmergencyBrakeN, maxAdhesiveForceN) / TotalMassKg) + 9.81f * LeadFrame.Grade);
            EstimatedBrakingDistanceMeters = (SpeedMps * SpeedMps) / (2f * effDecel);

            // 7. Rail joint crossing event (every JointSpacingMeters)
            int jointIdx = Mathf.FloorToInt(LeadFrame.Distance / Mathf.Max(1f, Track.JointSpacingMeters));
            if (_lastJointIndex >= 0 && jointIdx != _lastJointIndex && SpeedMps > 1.0f)
            {
                OnJointCrossed?.Invoke(SpeedMps);
            }
            _lastJointIndex = jointIdx;

            // 8. Update articulated consist bogies & spring-damper suspension rigs
            if (ConsistVehicles != null)
            {
                float offset = 0f;
                for (int i = 0; i < ConsistVehicles.Length; i++)
                {
                    BogieSuspensionRig rig = ConsistVehicles[i];
                    if (rig == null) continue;
                    rig.UpdateRig(Track, LeadDistanceMeters - offset, SpeedMps, AccelerationMps2, dt);
                    offset += rig.VehicleLengthMeters + rig.CouplerGapMeters;
                }
            }
        }
    }
}
