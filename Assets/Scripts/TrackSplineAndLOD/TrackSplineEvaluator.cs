using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnadoluRailSim.TrackSplineAndLOD
{
    /// <summary>
    /// Represents an evaluated reference frame on the railway spline at arc distance <see cref="Distance"/>.
    /// </summary>
    public struct TrackFrame
    {
        public Vector3 Position;
        public Vector3 Tangent;
        public Vector3 Right;
        public Vector3 Up;
        public Quaternion Rotation;
        public float Distance;
        public float NormalizedT;
        /// <summary>Superelevation (cant/banking) angle in radians.</summary>
        public float CantRadians;
        /// <summary>Signed horizontal curvature (1 / radius in meters).</summary>
        public float Curvature;
        /// <summary>Longitudinal slope (dy / horizontal run).</summary>
        public float Grade;
        public bool InTunnel;
        public float TunnelBlend;
        public bool OnBridge;
        public bool InSwitchZone;
        public float SpeedLimitKmh;
    }

    [Serializable]
    public struct TrackZoneRange
    {
        [Range(0f, 1f)] public float StartT;
        [Range(0f, 1f)] public float EndT;
        public float SpeedLimitKmh;
        public bool IsTunnel;
        public bool IsBridge;
        public bool IsSwitchZone;
    }

    /// <summary>
    /// High-resolution arc-length-parameterized Catmull-Rom railway spline evaluator with
    /// smoothed superelevation (cant), slope grade, curvature, and special track zones.
    /// Works standalone without requiring external spline packages at runtime.
    /// </summary>
    public class TrackSplineEvaluator : MonoBehaviour
    {
        [Header("Track Geometry")]
        public float RailGauge = 1.435f;
        public float RailHeadHeight = 0.28f;
        public float JointSpacingMeters = 18.0f;
        public bool ClosedLoop = true;

        [Header("Superelevation (Cant)")]
        [Tooltip("Maximum banking angle in degrees.")]
        public float MaxCantDegrees = 7.5f;
        public float DesignSpeedMps = 28.0f;
        [Range(1, 24)] public int CantSmoothWindow = 10;

        [Header("Control Points (Local Space)")]
        public List<Vector3> ControlPoints = new List<Vector3>
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 140f),
            new Vector3(35f, 2.5f, 270f),
            new Vector3(145f, 7.0f, 370f),
            new Vector3(280f, 11.5f, 395f),
            new Vector3(410f, 13.0f, 330f),
            new Vector3(470f, 11.0f, 210f),
            new Vector3(450f, 7.5f, 75f),
            new Vector3(375f, 4.0f, -50f),
            new Vector3(260f, 4.0f, -145f),
            new Vector3(135f, 3.5f, -195f),
            new Vector3(30f, 1.5f, -165f),
            new Vector3(-12f, 0.2f, -85f)
        };

        [Header("Special Route Zones")]
        public List<TrackZoneRange> Zones = new List<TrackZoneRange>
        {
            new TrackZoneRange { StartT = 0.31f, EndT = 0.45f, IsTunnel = true, SpeedLimitKmh = 90f },
            new TrackZoneRange { StartT = 0.64f, EndT = 0.77f, IsBridge = true, SpeedLimitKmh = 80f },
            new TrackZoneRange { StartT = 0.06f, EndT = 0.09f, IsSwitchZone = true, SpeedLimitKmh = 60f },
            new TrackZoneRange { StartT = 0.78f, EndT = 0.81f, IsSwitchZone = true, SpeedLimitKmh = 60f }
        };

        public List<RailSwitchNode> Switches = new List<RailSwitchNode>();

        [SerializeField] private int sampleCount = 1200;

        private Vector3[] _positions;
        private Vector3[] _tangents;
        private float[] _curvatures;
        private float[] _cant;
        private float[] _grades;
        private float[] _arcLengths;
        private float _totalLength;
        private bool _built;

        public float TotalLength
        {
            get
            {
                EnsureBuilt();
                return _totalLength;
            }
        }

        private void Awake()
        {
            EnsureBuilt();
        }

        public void RebuildCache()
        {
            if (ControlPoints == null || ControlPoints.Count < 4)
            {
                Debug.LogError("[TrackSplineEvaluator] At least 4 control points are required.");
                return;
            }

            _positions = new Vector3[sampleCount];
            _tangents = new Vector3[sampleCount];
            _curvatures = new float[sampleCount];
            _cant = new float[sampleCount];
            _grades = new float[sampleCount];
            _arcLengths = new float[sampleCount];

            // 1. Sample raw curve positions & cumulative arc length
            float accum = 0f;
            for (int i = 0; i < sampleCount; i++)
            {
                float t = i / (float)sampleCount;
                Vector3 localPt = EvaluateCatmullRom(t);
                _positions[i] = transform.TransformPoint(localPt);
                if (i > 0)
                {
                    accum += Vector3.Distance(_positions[i], _positions[i - 1]);
                }
                _arcLengths[i] = accum;
            }

            if (ClosedLoop)
            {
                accum += Vector3.Distance(_positions[0], _positions[sampleCount - 1]);
            }
            _totalLength = Mathf.Max(1f, accum);

            // 2. Compute tangents, horizontal curvature, grade & raw cant
            float[] rawCant = new float[sampleCount];
            float maxCantRad = MaxCantDegrees * Mathf.Deg2Rad;
            float avgDs = _totalLength / sampleCount;

            for (int i = 0; i < sampleCount; i++)
            {
                int iPrev = (i - 2 + sampleCount) % sampleCount;
                int iNext = (i + 2) % sampleCount;
                Vector3 pPrev = _positions[iPrev];
                Vector3 pNext = _positions[iNext];
                Vector3 tan = (pNext - pPrev).normalized;
                _tangents[i] = tan;

                float dy = pNext.y - pPrev.y;
                float dxz = Mathf.Max(0.001f, Mathf.Sqrt((pNext.x - pPrev.x) * (pNext.x - pPrev.x) + (pNext.z - pPrev.z) * (pNext.z - pPrev.z)));
                _grades[i] = dy / dxz;
            }

            for (int i = 0; i < sampleCount; i++)
            {
                Vector3 tPrev = _tangents[(i - 2 + sampleCount) % sampleCount];
                Vector3 tNext = _tangents[(i + 2) % sampleCount];
                // Signed yaw curvature in XZ plane (Unity left-handed Y-up)
                float crossY = tPrev.z * tNext.x - tPrev.x * tNext.z;
                float kappa = crossY / (4f * avgDs);
                _curvatures[i] = kappa;

                // Physical cant estimate: tan(theta) = v^2 * kappa / g
                float idealCant = Mathf.Atan(DesignSpeedMps * DesignSpeedMps * kappa / 9.81f);
                rawCant[i] = Mathf.Clamp(idealCant, -maxCantRad, maxCantRad);
            }

            // 3. Smooth cant with box filter to simulate easement transition spirals
            for (int i = 0; i < sampleCount; i++)
            {
                float sum = 0f;
                int count = 0;
                for (int k = -CantSmoothWindow; k <= CantSmoothWindow; k++)
                {
                    int idx = (i + k + sampleCount) % sampleCount;
                    sum += rawCant[idx];
                    count++;
                }
                _cant[i] = sum / count;
            }

            _built = true;
        }

        public void EnsureBuilt()
        {
            if (!_built || _positions == null || _positions.Length != sampleCount)
            {
                RebuildCache();
            }
        }

        public float WrapDistance(float distance)
        {
            EnsureBuilt();
            if (!ClosedLoop) return Mathf.Clamp(distance, 0f, _totalLength);
            float m = distance % _totalLength;
            return m < 0f ? m + _totalLength : m;
        }

        /// <summary>
        /// Evaluates a full banked <see cref="TrackFrame"/> at arc distance <paramref name="distance"/>.
        /// Applies active <see cref="RailSwitchNode"/> lateral offset when passing a diverging turnout.
        /// </summary>
        public TrackFrame EvaluateAtDistance(float distance)
        {
            EnsureBuilt();
            float s = WrapDistance(distance);
            float normalizedT = s / _totalLength;

            // Binary search in arc length table
            int lo = 0;
            int hi = sampleCount - 1;
            while (lo < hi - 1)
            {
                int mid = (lo + hi) >> 1;
                if (_arcLengths[mid] <= s) lo = mid;
                else hi = mid;
            }

            float segLen = Mathf.Max(0.0001f, _arcLengths[hi] - _arcLengths[lo]);
            float alpha = Mathf.Clamp01((s - _arcLengths[lo]) / segLen);

            Vector3 pos = Vector3.Lerp(_positions[lo], _positions[hi], alpha);
            Vector3 tan = Vector3.Lerp(_tangents[lo], _tangents[hi], alpha).normalized;
            float cantRad = Mathf.Lerp(_cant[lo], _cant[hi], alpha);
            float curvature = Mathf.Lerp(_curvatures[lo], _curvatures[hi], alpha);
            float grade = Mathf.Lerp(_grades[lo], _grades[hi], alpha);

            Vector3 flatRight = Vector3.Cross(Vector3.up, tan).normalized;
            Vector3 flatUp = Vector3.Cross(tan, flatRight).normalized;

            // Apply superelevation banking around forward tangent
            Quaternion bankRot = Quaternion.AngleAxis(-cantRad * Mathf.Rad2Deg, tan);
            Vector3 right = (bankRot * flatRight).normalized;
            Vector3 up = (bankRot * flatUp).normalized;

            // Apply diverging switch offset if any switch is active here
            bool inSwitch = false;
            for (int i = 0; i < Switches.Count; i++)
            {
                RailSwitchNode sw = Switches[i];
                if (sw == null) continue;
                if (sw.TrySampleOffset(s, out float lateralOffset, out float yawOffsetDeg))
                {
                    inSwitch = true;
                    pos += right * lateralOffset;
                    Quaternion swRot = Quaternion.AngleAxis(yawOffsetDeg, up);
                    tan = (swRot * tan).normalized;
                    right = Vector3.Cross(up, tan).normalized;
                }
            }

            // Evaluate zones (tunnel, bridge, speed limit)
            bool inTunnel = false;
            float tunnelBlend = 0f;
            bool onBridge = false;
            float speedLimitKmh = 120f;

            for (int i = 0; i < Zones.Count; i++)
            {
                TrackZoneRange z = Zones[i];
                if (normalizedT >= z.StartT && normalizedT <= z.EndT)
                {
                    if (z.SpeedLimitKmh > 0f) speedLimitKmh = Mathf.Min(speedLimitKmh, z.SpeedLimitKmh);
                    if (z.IsTunnel)
                    {
                        inTunnel = true;
                        float dStart = (normalizedT - z.StartT) * _totalLength;
                        float dEnd = (z.EndT - normalizedT) * _totalLength;
                        tunnelBlend = Mathf.Clamp01(Mathf.Min(dStart, dEnd) / 15f);
                    }
                    if (z.IsBridge) onBridge = true;
                    if (z.IsSwitchZone) inSwitch = true;
                }
            }

            return new TrackFrame
            {
                Position = pos,
                Tangent = tan,
                Right = right,
                Up = up,
                Rotation = Quaternion.LookRotation(tan, up),
                Distance = s,
                NormalizedT = normalizedT,
                CantRadians = cantRad,
                Curvature = curvature,
                Grade = grade,
                InTunnel = inTunnel,
                TunnelBlend = tunnelBlend,
                OnBridge = onBridge,
                InSwitchZone = inSwitch,
                SpeedLimitKmh = speedLimitKmh
            };
        }

        private Vector3 EvaluateCatmullRom(float t)
        {
            int n = ControlPoints.Count;
            float scaled = t * (ClosedLoop ? n : n - 1);
            int i1 = Mathf.FloorToInt(scaled) % n;
            float u = scaled - Mathf.Floor(scaled);

            int i0 = ClosedLoop ? (i1 - 1 + n) % n : Mathf.Max(0, i1 - 1);
            int i2 = ClosedLoop ? (i1 + 1) % n : Mathf.Min(n - 1, i1 + 1);
            int i3 = ClosedLoop ? (i1 + 2) % n : Mathf.Min(n - 1, i1 + 2);

            Vector3 p0 = ControlPoints[i0];
            Vector3 p1 = ControlPoints[i1];
            Vector3 p2 = ControlPoints[i2];
            Vector3 p3 = ControlPoints[i3];

            float u2 = u * u;
            float u3 = u2 * u;

            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * u +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * u3
            );
        }

        private void OnDrawGizmosSelected()
        {
            if (ControlPoints == null || ControlPoints.Count < 4) return;
            Gizmos.color = new Color(0.95f, 0.72f, 0.25f, 0.9f);
            Vector3 prev = transform.TransformPoint(EvaluateCatmullRom(0f));
            const int steps = 160;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = transform.TransformPoint(EvaluateCatmullRom(i / (float)steps));
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }
    }
}
