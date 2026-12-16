using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Audio;
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class SteamValveInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string valveLabel = "Boiler Shutoff Valve";
        [SerializeField] private SteamValveRiddle manager;

        private AudioSource hissSource;
        private bool isShut = false;

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.PuzzleObject);

            hissSource = GetComponent<AudioSource>();
            if (hissSource == null) hissSource = gameObject.AddComponent<AudioSource>();
            hissSource.spatialBlend = 1.0f;
            hissSource.loop = true;
            hissSource.maxDistance = 16f;
            hissSource.volume = 0.45f;
            hissSource.clip = GenerateSteamHiss();
            hissSource.Play();
        }

        public void Configure(string label, SteamValveRiddle riddle)
        {
            valveLabel = label;
            manager = riddle;
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            return isShut ? $"{valveLabel} (Shut)" : $"[F] Shut {valveLabel}";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (isShut) return;
            isShut = true;

            if (hissSource != null) hissSource.Stop();
            SoundEmitter.Emit(transform.position, 14f, 0.7f, SoundCategory.PropNoise, gameObject);
            if (manager == null) manager = FindFirstObjectByType<SteamValveRiddle>();
            manager?.NotifyValveShut(interactor);
        }

        private AudioClip GenerateSteamHiss()
        {
            int sr = 22050;
            float dur = 1.5f;
            int count = Mathf.FloorToInt(sr * dur);
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float seed = Mathf.Sin(i * 12.9898f) * 43758.5453f;
                float white = (seed - Mathf.Floor(seed)) * 2f - 1f;
                data[i] = white * 0.25f;
            }
            AudioClip clip = AudioClip.Create("SteamHiss", count, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
