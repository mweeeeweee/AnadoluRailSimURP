using UnityEngine;

namespace AnadoluRailSim.SignalingAndATC
{
    /// <summary>
    /// Trackside speed restriction sign (hız sınırı levhası) monitored by <see cref="ATCSystemController"/>.
    /// </summary>
    public class SpeedLimitSign : MonoBehaviour
    {
        public float TrackDistanceMeters = 180f;
        public float LimitKmh = 70f;
        public string Label = "70";
    }
}
