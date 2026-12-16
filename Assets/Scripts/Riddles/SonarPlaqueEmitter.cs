using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class SonarPlaqueEmitter : MonoBehaviour
    {
        [SerializeField] private float humFrequency = 220f;
        private AudioSource audioSource;

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.PuzzleObject);

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.loop = true;
            audioSource.maxDistance = 12f;
            audioSource.volume = 0.25f;
            audioSource.clip = GenerateHumClip(humFrequency);
            audioSource.Play();
        }

        public void Configure(float freq)
        {
            humFrequency = freq;
            if (audioSource != null)
            {
                audioSource.clip = GenerateHumClip(humFrequency);
                audioSource.Play();
            }
        }

        private AudioClip GenerateHumClip(float freq)
        {
            int sr = 22050;
            float dur = 1.5f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.35f;
            }
            AudioClip clip = AudioClip.Create($"PlaqueHum_{freq}", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
