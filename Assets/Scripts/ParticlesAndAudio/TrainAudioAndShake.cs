using UnityEngine;
using AnadoluRailSim.TrainPhysicsAndBraking;

namespace AnadoluRailSim.ParticlesAndAudio
{
    /// <summary>
    /// Layered railway audio (joint clacks, wind/rain, brake squeal, two-tone horn) with procedural
    /// AudioClip fallbacks so it runs out of the box without external audio assets.
    /// Also computes damped cab/camera shake driven by rail joints, switches, bridges, and hard braking.
    /// </summary>
    public class TrainAudioAndShake : MonoBehaviour
    {
        public TrainPhysicsController Train;

        [Header("Audio Sources (Auto-created if null)")]
        public AudioSource JointSource;
        public AudioSource WindRainSource;
        public AudioSource HornSource;
        public AudioSource SquealSource;

        [Header("Optional Custom Clips")]
        public AudioClip JointClackClip;
        public AudioClip WindRainLoopClip;
        public AudioClip HornClip;

        public Vector3 CurrentShakeOffset { get; private set; }
        public float ShakeIntensity { get; private set; }

        private float _jointPulse;

        private void OnEnable()
        {
            if (Train != null)
            {
                Train.OnJointCrossed += HandleJointCrossed;
                Train.OnEmergencyBrakeChanged += HandleEmergencyBrake;
            }
        }

        private void OnDisable()
        {
            if (Train != null)
            {
                Train.OnJointCrossed -= HandleJointCrossed;
                Train.OnEmergencyBrakeChanged -= HandleEmergencyBrake;
            }
        }

        private void Start()
        {
            EnsureSources();
            if (WindRainSource != null && !WindRainSource.isPlaying) WindRainSource.Play();
            if (SquealSource != null && !SquealSource.isPlaying) SquealSource.Play();
        }

        private void EnsureSources()
        {
            if (JointSource == null) JointSource = gameObject.AddComponent<AudioSource>();
            if (WindRainSource == null)
            {
                WindRainSource = gameObject.AddComponent<AudioSource>();
                WindRainSource.loop = true;
                WindRainSource.volume = 0f;
            }
            if (HornSource == null) HornSource = gameObject.AddComponent<AudioSource>();
            if (SquealSource == null)
            {
                SquealSource = gameObject.AddComponent<AudioSource>();
                SquealSource.loop = true;
                SquealSource.volume = 0f;
            }

            if (JointClackClip == null) JointClackClip = CreateProceduralNoiseBurst("JointClack", 0.09f, 180f);
            if (WindRainLoopClip == null) WindRainLoopClip = CreateProceduralLoopNoise("WindRain", 1.5f);
            if (HornClip == null) HornClip = CreateProceduralTwoToneHorn("AnadoluHorn", 1.15f, 293.66f, 369.99f);

            WindRainSource.clip = WindRainLoopClip;
            SquealSource.clip = CreateProceduralSine("BrakeSqueal", 1.0f, 1820f);
        }

        private void HandleJointCrossed(float speedMps)
        {
            _jointPulse = Mathf.Clamp01(0.35f + speedMps * 0.025f);
            if (JointSource != null && JointClackClip != null)
            {
                float vol = Mathf.Clamp(speedMps * 0.015f, 0.05f, 0.45f);
                JointSource.PlayOneShot(JointClackClip, vol);
            }
        }

        private void HandleEmergencyBrake(bool active)
        {
            if (active) _jointPulse = 1.0f;
        }

        public void PlayHorn()
        {
            EnsureSources();
            if (HornSource != null && HornClip != null)
            {
                HornSource.PlayOneShot(HornClip, 0.65f);
            }
        }

        private void Update()
        {
            if (Train == null) return;
            float dt = Time.deltaTime;
            float spd = Train.SpeedMps;
            float spdRatio = Mathf.Clamp01(spd / Mathf.Max(1f, Train.MaxSpeedKmh / 3.6f));

            // Layered wind + rain volume
            if (WindRainSource != null)
            {
                float rainAmt = Train.LeadFrame.InTunnel ? 0.02f : Train.RainIntensity * 0.25f;
                WindRainSource.volume = Mathf.Lerp(WindRainSource.volume, rainAmt + spdRatio * 0.28f, dt * 4f);
            }

            // Brake squeal on heavy air/emergency braking
            if (SquealSource != null)
            {
                float sq = (Train.AirBrakeInput > 0.55f || Train.EmergencyBrakeActive) && spd > 2f && spd < 22f ? 0.08f : 0f;
                SquealSource.volume = Mathf.Lerp(SquealSource.volume, sq, dt * 6f);
            }

            // Compute damped cab shake / camera vibration
            _jointPulse = Mathf.MoveTowards(_jointPulse, 0f, dt * 5.2f);
            float targetShake = _jointPulse * 0.14f;
            if (Train.LeadFrame.InSwitchZone) targetShake += 0.085f * spdRatio;
            if (Train.LeadFrame.OnBridge) targetShake += 0.045f * spdRatio;
            if (Train.EmergencyBrakeActive && spd > 4f) targetShake += 0.11f;

            ShakeIntensity = Mathf.Lerp(ShakeIntensity, targetShake, dt * 10f);
            float t = Time.time;
            CurrentShakeOffset = new Vector3(
                (Mathf.Sin(t * 47.3f) + Mathf.Cos(t * 29.1f)) * ShakeIntensity * 0.22f,
                (Mathf.Cos(t * 53.7f) + Mathf.Sin(t * 31.9f)) * ShakeIntensity * 0.18f,
                0f
            );
        }

        private static AudioClip CreateProceduralNoiseBurst(string name, float duration, float freq)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * duration);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float env = Mathf.Exp(-i / (len * 0.25f));
                float n = (Random.value * 2f - 1f) * 0.45f;
                float thump = Mathf.Sin(2f * Mathf.PI * freq * i / sr) * 0.55f;
                data[i] = (n + thump) * env;
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralLoopNoise(string name, float duration)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * duration);
            float[] data = new float[len];
            float prev = 0f;
            for (int i = 0; i < len; i++)
            {
                float white = Random.value * 2f - 1f;
                prev = prev * 0.85f + white * 0.15f;
                data[i] = prev;
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralTwoToneHorn(string name, float duration, float f1, float f2)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * duration);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.08f) * Mathf.Clamp01((duration - t) / 0.18f);
                float w1 = Mathf.Sin(2f * Mathf.PI * f1 * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f1 * t);
                float w2 = Mathf.Sin(2f * Mathf.PI * f2 * t) + 0.35f * Mathf.Sin(4f * Mathf.PI * f2 * t);
                data[i] = (w1 + w2) * 0.28f * env;
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip CreateProceduralSine(string name, float duration, float freq)
        {
            int sr = 22050;
            int len = Mathf.RoundToInt(sr * duration);
            float[] data = new float[len];
            for (int i = 0; i < len; i++)
            {
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * i / sr) * 0.5f;
            }
            AudioClip clip = AudioClip.Create(name, len, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
