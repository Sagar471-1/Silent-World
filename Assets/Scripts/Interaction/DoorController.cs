using UnityEngine;
using UnityEngine.AI;

namespace SilentWorld.Interaction
{
    using SilentWorld.Audio;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(SonarTarget))]
    public class DoorController : MonoBehaviour, IInteractable
    {
        [Header("Door Identity & Lock")]
        [SerializeField] private string doorName = "Door";
        [SerializeField] private bool isLocked = false;
        [SerializeField] private string requiredItemId = "";
        [SerializeField] private string lockedHint = "Locked";
        [SerializeField] private bool isPuzzleControlled = false;
        [SerializeField] private bool unlockFromPositiveZSide = false;

        [Header("Swing Animation")]
        [SerializeField] private Transform doorLeafPivot;
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float swingSpeed = 5.5f;

        [Header("Audio / Stealth")]
        [SerializeField] private float openNoiseRadius = 11f;

        private bool isOpen = false;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        private NavMeshObstacle navObstacle;
        private AudioSource doorAudio;

        public bool IsOpen => isOpen;
        public bool IsLocked => isLocked;

        private void Awake()
        {
            if (doorLeafPivot == null) doorLeafPivot = transform;
            closedRotation = doorLeafPivot.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);

            SonarTarget target = GetComponent<SonarTarget>();
            if (target != null)
            {
                target.SetCategory(SonarCategory.Door);
            }

            doorAudio = GetComponent<AudioSource>();
            if (doorAudio == null) doorAudio = gameObject.AddComponent<AudioSource>();
            doorAudio.spatialBlend = 1.0f;
            doorAudio.maxDistance = 16f;
            doorAudio.playOnAwake = false;

            navObstacle = GetComponent<NavMeshObstacle>();
            UpdateNavObstacle();
        }

        private void Update()
        {
            Quaternion goal = isOpen ? openRotation : closedRotation;
            if (Quaternion.Angle(doorLeafPivot.localRotation, goal) > 0.25f)
            {
                doorLeafPivot.localRotation = Quaternion.Slerp(doorLeafPivot.localRotation, goal, Time.deltaTime * swingSpeed);
            }
        }

        public void Configure(string name, bool locked, string keyId, string hint, bool puzzleOnly, Transform pivot, float angle = 92f, bool oneWayPositiveZ = false)
        {
            doorName = name;
            isLocked = locked;
            requiredItemId = keyId;
            lockedHint = hint;
            isPuzzleControlled = puzzleOnly;
            unlockFromPositiveZSide = oneWayPositiveZ;
            doorLeafPivot = pivot != null ? pivot : transform;
            openAngle = angle;

            closedRotation = doorLeafPivot.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
            UpdateNavObstacle();
        }

        public void UnlockAndOpen()
        {
            isLocked = false;
            isOpen = true;
            UpdateNavObstacle();
            PlayDoorSfx(true);
            SoundEmitter.Emit(transform.position, openNoiseRadius, 0.7f, SoundCategory.DoorOpen, gameObject);
        }

        private void PlayDoorSfx(bool opening)
        {
            if (doorAudio == null) return;
            AudioClip clip = opening ? ProceduralHorrorAudio.GetDoorCreakClip() : ProceduralHorrorAudio.GetDoorSlamClip();
            if (clip != null)
            {
                doorAudio.pitch = Random.Range(0.92f, 1.08f);
                doorAudio.PlayOneShot(clip, opening ? 0.55f : 0.65f);
            }
        }

        public void SetUnlocked(bool unlocked)
        {
            isLocked = !unlocked;
            UpdateNavObstacle();
        }

        private void UpdateNavObstacle()
        {
            if (navObstacle != null)
            {
                // Any closed door (locked or unlocked) must carve the NavMesh so enemies cannot walk through closed doors.
                navObstacle.carving = !isOpen;
                navObstacle.enabled = !isOpen;
            }
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            if (!isLocked)
            {
                return isOpen ? $"[F] Close {doorName}" : $"[F] Open {doorName}";
            }

            if (!isPuzzleControlled && !string.IsNullOrEmpty(requiredItemId) && inventory != null && inventory.HasItem(requiredItemId))
            {
                return $"[F] Unlock {doorName} ({requiredItemId})";
            }

            if (unlockFromPositiveZSide)
            {
                return $"[F] Check Latch ({doorName})";
            }

            return $"{doorName} ({lockedHint})";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (isLocked)
            {
                if (unlockFromPositiveZSide && interactor != null && interactor.transform.position.z > transform.position.z)
                {
                    UnlockAndOpen();
                    interactor.ShowFeedback($"Unlatched {doorName} shortcut!");
                    return;
                }

                if (!isPuzzleControlled && !string.IsNullOrEmpty(requiredItemId) && interactor.Inventory != null && interactor.Inventory.HasItem(requiredItemId))
                {
                    UnlockAndOpen();
                    interactor.ShowFeedback($"Unlocked {doorName}!");
                    return;
                }

                if (interactor != null) interactor.ShowFeedback($"{doorName}: {lockedHint}");
                return;
            }

            isOpen = !isOpen;
            UpdateNavObstacle();
            PlayDoorSfx(isOpen);
            SoundEmitter.Emit(transform.position, openNoiseRadius, 0.55f, SoundCategory.DoorOpen, gameObject);
        }
    }
}
