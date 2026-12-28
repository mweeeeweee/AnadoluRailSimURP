using System;
using System.Collections.Generic;
using UnityEngine;
using AnadoluRailSim.TrackSplineAndLOD;
using AnadoluRailSim.TrainPhysicsAndBraking;

namespace AnadoluRailSim.SignalingAndATC
{
    /// <summary>
    /// Automatic Train Control (ATC) safety system:
    /// - Monitors upcoming Red/Yellow/Green signal blocks and track speed limit signs
    /// - Raises in-cab visual/audio warnings before overspeed or red signal approach
    /// - Triggers emergency brake automatically on SPAD (red signal passed) or sustained overspeed
    /// </summary>
    public class ATCSystemController : MonoBehaviour
    {
        [Header("References")]
        public TrackSplineEvaluator Track;
        public TrainPhysicsController Train;
        public List<SignalBlock> SignalBlocks = new List<SignalBlock>();
        public List<SpeedLimitSign> SpeedSigns = new List<SpeedLimitSign>();

        [Header("ATC Parameters")]
        public float LookAheadMeters = 320f;
        public float OverspeedToleranceKmh = 5f;
        public float GraceTimeBeforeEmergencySec = 2.6f;

        // Live Cab HUD State
        public float ActiveSpeedLimitKmh { get; private set; } = 120f;
        public SignalAspect NextSignalAspect { get; private set; } = SignalAspect.Green;
        public float NextSignalDistanceMeters { get; private set; } = 999f;
        public bool WarningActive { get; private set; }
        public bool EmergencyLatched { get; private set; }
        public string WarningMessage { get; private set; } = string.Empty;

        public event Action<bool, string> OnATCWarningChanged;
        public event Action<string> OnATCEmergencyTriggered;

        private float _overspeedTimer;
        private float _prevLeadS = -1f;
        private bool _lastWarningState;

        private void Update()
        {
            if (Track == null || Train == null) return;

            float s = Train.LeadDistanceMeters;
            float totalLen = Track.TotalLength;
            float speedKmh = Train.SpeedKmh;

            // 1. Evaluate zone & trackside speed limit signs
            float limit = Train.LeadFrame.SpeedLimitKmh;
            foreach (SpeedLimitSign sign in SpeedSigns)
            {
                if (sign == null) continue;
                float d = ForwardDistance(s, sign.TrackDistanceMeters, totalLen);
                if (d < 85f)
                {
                    limit = Mathf.Min(limit, sign.LimitKmh);
                }
            }

            // 2. Find nearest upcoming signal block
            SignalBlock nearest = null;
            float nearestDist = float.MaxValue;
            foreach (SignalBlock sig in SignalBlocks)
            {
                if (sig == null) continue;
                float d = ForwardDistance(s, sig.TrackDistanceMeters, totalLen);
                if (d < nearestDist)
                {
                    nearestDist = d;
                    nearest = sig;
                }

                // Check SPAD (Signal Passed At Danger / Red!)
                if (_prevLeadS >= 0f && sig.CurrentAspect == SignalAspect.Red)
                {
                    float prevD = ForwardDistance(_prevLeadS, sig.TrackDistanceMeters, totalLen);
                    if (prevD < 25f && d > totalLen - 40f && speedKmh > 1.5f)
                    {
                        TriggerATCEmergency("KIRMIZI SİNYAL İHLALİ (SPAD) — ACİL FREN!");
                    }
                }
            }

            if (nearest != null)
            {
                NextSignalAspect = nearest.CurrentAspect;
                NextSignalDistanceMeters = nearestDist;
                if (nearestDist < LookAheadMeters)
                {
                    if (nearest.CurrentAspect == SignalAspect.Yellow)
                    {
                        limit = Mathf.Min(limit, 60f);
                    }
                    else if (nearest.CurrentAspect == SignalAspect.Red && nearestDist < 120f)
                    {
                        limit = Mathf.Min(limit, Mathf.Lerp(0f, 45f, nearestDist / 120f));
                    }
                }
            }

            ActiveSpeedLimitKmh = Mathf.Max(0f, limit);
            _prevLeadS = s;

            // 3. Evaluate warning & emergency timer
            bool overspeed = speedKmh > ActiveSpeedLimitKmh + OverspeedToleranceKmh;
            bool redApproach = nearest != null && nearest.CurrentAspect == SignalAspect.Red && nearestDist < 180f && speedKmh > 15f;

            if (overspeed)
            {
                _overspeedTimer += Time.deltaTime;
                WarningActive = true;
                WarningMessage = $"HIZ SINIRI AŞILDI ({ActiveSpeedLimitKmh:0} km/s)";
                if (_overspeedTimer >= GraceTimeBeforeEmergencySec && !EmergencyLatched)
                {
                    TriggerATCEmergency("ATC HIZ AŞIMI — OTOMATİK ACİL FREN!");
                }
            }
            else if (redApproach)
            {
                _overspeedTimer = Mathf.Max(0f, _overspeedTimer - Time.deltaTime);
                WarningActive = true;
                WarningMessage = $"KIRMIZI SİNYAL {nearestDist:0} m";
            }
            else
            {
                _overspeedTimer = 0f;
                WarningActive = EmergencyLatched;
                WarningMessage = EmergencyLatched ? "ATC ACİL FREN AKTİF" : string.Empty;
            }

            if (EmergencyLatched && Train.SpeedKmh < 1.0f && !Train.EmergencyBrakeActive)
            {
                EmergencyLatched = false;
            }

            if (WarningActive != _lastWarningState)
            {
                _lastWarningState = WarningActive;
                OnATCWarningChanged?.Invoke(WarningActive, WarningMessage);
            }
        }

        private void TriggerATCEmergency(string reason)
        {
            EmergencyLatched = true;
            WarningActive = true;
            WarningMessage = reason;
            Train.TriggerEmergencyBrake();
            OnATCEmergencyTriggered?.Invoke(reason);
        }

        private static float ForwardDistance(float fromS, float toS, float totalLen)
        {
            float d = toS - fromS;
            if (d < 0f) d += totalLen;
            return d;
        }
    }
}
