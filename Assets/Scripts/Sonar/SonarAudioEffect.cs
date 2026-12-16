using UnityEngine;

namespace SilentWorld.Sonar
{
    [RequireComponent(typeof(AudioSource))]
    public class SonarAudioEffect : MonoBehaviour
    {
        [Header("Audio Configuration")]
        [Tooltip("Optional custom cinematic audio clip for sonar pulse. If unassigned, an atmospheric horror sonar pulse is generated.")]
        [SerializeField] private AudioClip customPulseClip;

        [Range(0f, 1f)]
        [SerializeField] private float volume = 0.85f;

        [Range(0.5f, 1.5f)]
        [SerializeField] private float pitch = 1.0f;

        private AudioSource audioSource;
        private AudioClip proceduralClip;
        private float lastPlayTime = -10f;
        private const float MinRetriggerInterval = 0.5f;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0.0f; // 2D sound for player immersive feedback

            if (customPulseClip == null)
            {
#if UNITY_EDITOR
                customPulseClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SonarPulse_Cinematic.wav");
#endif
            }

            if (customPulseClip == null)
            {
                proceduralClip = GenerateCinematicSonarPulse();
            }
        }

        /// <summary>
        /// Plays the cinematic horror sonar emission audio effect (2-3s duration, sub bass, sci-fi sweep, metallic ring, fading echo).
        /// </summary>
        public void PlayPulseSound()
        {
            if (Time.time - lastPlayTime < MinRetriggerInterval) return;
            lastPlayTime = Time.time;

            AudioClip clipToPlay = customPulseClip != null ? customPulseClip : proceduralClip;
            if (clipToPlay == null) return;

            audioSource.pitch = pitch + UnityEngine.Random.Range(-0.02f, 0.02f);
            audioSource.PlayOneShot(clipToPlay, volume);
        }

        /// <summary>
        /// Synthesizes a layered cinematic sci-fi/horror sonar pulse (sub-bass impact, FM electronic sweep, metallic ring, multi-stage cavernous echoes).
        /// </summary>
        private AudioClip GenerateCinematicSonarPulse()
        {
            int sampleRate = 44100;
            float duration = 2.65f;
            int totalSamples = Mathf.FloorToInt(sampleRate * duration);
            float[] samples = new float[totalSamples];

            float[] delays = { 0.28f, 0.62f, 1.02f, 1.48f, 1.98f };
            float[] baseFreqs = { 480f, 380f, 310f, 250f, 210f };
            float[] amps = { 0.28f, 0.19f, 0.12f, 0.07f, 0.04f };

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / sampleRate;

                // Master envelope to guarantee smooth fade to silence
                float masterEnv = t < 2.0f ? 1.0f : Mathf.Exp(-6.0f * (t - 2.0f));
                if (t < 0.005f) masterEnv *= (t / 0.005f);

                // 1. Deep Sub-Bass Impact (t: 0 to 0.7s)
                float subEnv = Mathf.Exp(-4.2f * t);
                float subFreq = 56.0f - 16.0f * (1.0f - Mathf.Exp(-5.0f * t));
                float sub = Mathf.Sin(2.0f * Mathf.PI * subFreq * t) * subEnv * 0.45f;

                // 2. Main Cinematic Sonar Sweep with Frequency Modulation (t: 0 to 1.8s)
                float sweepEnv = Mathf.Exp(-2.2f * t);
                float fc = 280.0f + 580.0f * Mathf.Exp(-2.5f * t);
                float fm = fc * 2.0f;
                float modIndex = 1.2f * Mathf.Exp(-3.0f * t);
                float mod = Mathf.Sin(2.0f * Mathf.PI * fm * t) * modIndex;
                float sweep = Mathf.Sin(2.0f * Mathf.PI * fc * t + mod) * sweepEnv * 0.42f;

                // 3. Mysterious Metallic Ring & Harmonic Resonance
                float ringEnv = Mathf.Exp(-1.8f * t);
                float vibrato = Mathf.Sin(2.0f * Mathf.PI * 3.5f * t) * 8.0f;
                float ring = Mathf.Sin(2.0f * Mathf.PI * (1160.0f + vibrato) * t) * 0.16f * ringEnv;
                float overtone = Mathf.Sin(2.0f * Mathf.PI * 1740.0f * t) * 0.08f * ringEnv;

                // 4. Multi-Stage Echo Reflections (Spatialized echoes)
                float echoes = 0.0f;
                for (int r = 0; r < delays.Length; r++)
                {
                    if (t >= delays[r])
                    {
                        float dt = t - delays[r];
                        float eEnv = Mathf.Exp(-4.5f * dt);
                        float f = baseFreqs[r] * Mathf.Exp(-1.5f * dt);
                        echoes += Mathf.Sin(2.0f * Mathf.PI * f * dt) * eEnv * amps[r];
                    }
                }

                // 5. Diffuse atmospheric cavernous reverb tail
                float noiseSeed = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                float noise = (noiseSeed - Mathf.Floor(noiseSeed)) * 2.0f - 1.0f;
                float reverbEnv = Mathf.Exp(-1.6f * t) * (1.0f - Mathf.Exp(-10.0f * t));
                float reverb = noise * reverbEnv * 0.045f;

                float signal = (sub + sweep + ring + overtone + echoes + reverb) * masterEnv;
                samples[i] = (float)System.Math.Tanh(signal * 0.9);
            }

            AudioClip clip = AudioClip.Create("ProceduralCinematicSonarPulse", totalSamples, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
