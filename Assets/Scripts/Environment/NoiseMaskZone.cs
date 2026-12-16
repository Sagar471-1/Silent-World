using UnityEngine;

namespace SilentWorld.Environment
{
    using SilentWorld.Player;

    /// <summary>
    /// Ambient sound masking zone (e.g., Kitchen Fridge Hum).
    /// Plays a subtle 3D hum and reduces the player's footstep noise radius inside the zone.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class NoiseMaskZone : MonoBehaviour
    {
        [Range(0.1f, 1.0f)]
        [SerializeField] private float footstepMaskMultiplier = 0.45f;
        [SerializeField] private float humVolume = 0.25f;

        private AudioSource audioSource;

        private void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1.0f;
            audioSource.loop = true;
            audioSource.volume = humVolume;
            audioSource.maxDistance = 12f;
            audioSource.clip = GenerateHumClip();
            audioSource.Play();
        }

        private void OnTriggerEnter(Collider other)
        {
            SimpleFirstPersonController player = other.GetComponent<SimpleFirstPersonController>();
            if (player != null) player.SetNoiseMaskMultiplier(footstepMaskMultiplier);
        }

        private void OnTriggerExit(Collider other)
        {
            SimpleFirstPersonController player = other.GetComponent<SimpleFirstPersonController>();
            if (player != null) player.SetNoiseMaskMultiplier(1.0f);
        }

        private AudioClip GenerateHumClip()
        {
            int sr = 22050;
            float dur = 2.0f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / sr;
                float val = 0.6f * Mathf.Sin(2f * Mathf.PI * 60f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 120f * t);
                data[i] = val * 0.25f;
            }
            AudioClip clip = AudioClip.Create("FridgeHum", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
