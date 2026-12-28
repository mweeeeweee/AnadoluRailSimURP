using UnityEngine;
using AnadoluRailSim.TrainPhysicsAndBraking;

namespace AnadoluRailSim.ParticlesAndAudio
{
    /// <summary>
    /// Controls brake sparks, wheel-rail wet spray, and rain precipitation particles
    /// (automatically disabling precipitation emitters inside tunnels).
    /// </summary>
    public class TrainParticlesController : MonoBehaviour
    {
        public TrainPhysicsController Train;
        public ParticleSystem[] BrakeSparkSystems;
        public ParticleSystem[] WetSpraySystems;
        public ParticleSystem RainSystem;

        private void Update()
        {
            if (Train == null) return;

            bool brakingHard = (Train.AirBrakeInput > 0.5f || Train.EmergencyBrakeActive || Train.IsWheelSlipping) && Train.SpeedMps > 5f;
            float sparkRate = brakingHard ? Mathf.Lerp(15f, 65f, Mathf.Clamp01(Train.SpeedMps / 35f)) : 0f;
            SetEmissionRate(BrakeSparkSystems, sparkRate);

            bool wetSpray = Train.RainIntensity > 0.12f && Train.SpeedMps > 3f;
            float sprayRate = wetSpray ? Train.RainIntensity * Mathf.Lerp(10f, 55f, Mathf.Clamp01(Train.SpeedMps / 30f)) : 0f;
            SetEmissionRate(WetSpraySystems, sprayRate);

            if (RainSystem != null)
            {
                var em = RainSystem.emission;
                em.rateOverTime = Train.LeadFrame.InTunnel ? 0f : Train.RainIntensity * 450f;
            }
        }

        private static void SetEmissionRate(ParticleSystem[] systems, float rate)
        {
            if (systems == null) return;
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                var em = systems[i].emission;
                em.rateOverTime = rate;
            }
        }
    }
}
