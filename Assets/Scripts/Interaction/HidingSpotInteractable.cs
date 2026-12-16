using UnityEngine;

namespace SilentWorld.Interaction
{
    using SilentWorld.Audio;
    using SilentWorld.Player;
    using SilentWorld.Sonar;

    /// <summary>
    /// Interactive hiding spot (cupboard/wardrobe or under-table shelter).
    /// Press [F] to enter or exit hiding; reduces monster detection while tucked inside.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class HidingSpotInteractable : MonoBehaviour, IInteractable
    {
        public enum HidingType
        {
            Cupboard,
            UnderTable
        }

        public static HidingSpotInteractable ActiveHidingSpot { get; private set; }
        public static HidingSpotInteractable LastUsedHidingSpot { get; private set; }

        [SerializeField] private HidingType spotType = HidingType.Cupboard;
        [SerializeField] private Vector3 localHideOffset = Vector3.zero;
        [SerializeField] private Vector3 localExitOffset = new Vector3(0f, 0f, 1.15f);
        [SerializeField] private string spotLabel = "";

        private Vector3 savedExitWorldPos;
        private bool isPlayerInside = false;

        public HidingType SpotType => spotType;
        public Vector3 ApproachWorldPosition => transform.TransformPoint(localExitOffset);

        private void Awake()
        {
            SonarTarget target = GetComponent<SonarTarget>();
            if (target != null)
            {
                target.SetCategory(SonarCategory.HidingSpot);
            }
        }

        private void OnDisable()
        {
            if (ActiveHidingSpot == this)
            {
                ActiveHidingSpot = null;
            }
        }

        public void Configure(HidingType type, Vector3 hideOffset, Vector3 exitOffset, string label = "")
        {
            spotType = type;
            localHideOffset = hideOffset;
            localExitOffset = exitOffset;
            spotLabel = label ?? string.Empty;
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            if (isPlayerInside || ActiveHidingSpot == this)
            {
                return "[F] Exit Hiding";
            }

            if (!string.IsNullOrEmpty(spotLabel))
            {
                return $"[F] {spotLabel}";
            }

            return spotType == HidingType.Cupboard
                ? "[F] Hide inside Cupboard"
                : "[F] Hide under Table";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (interactor == null) return;
            SimpleFirstPersonController fps = interactor.GetComponent<SimpleFirstPersonController>();
            if (fps == null) fps = interactor.GetComponentInParent<SimpleFirstPersonController>();
            if (fps == null) return;

            if (!isPlayerInside)
            {
                if (ActiveHidingSpot != null && ActiveHidingSpot != this)
                {
                    ActiveHidingSpot.ExitHiding(fps);
                }

                savedExitWorldPos = transform.TransformPoint(localExitOffset);
                // Keep exit Y aligned with player's current floor height
                savedExitWorldPos.y = fps.transform.position.y;

                Vector3 hideWorldPos = transform.TransformPoint(localHideOffset);
                hideWorldPos.y = fps.transform.position.y;

                Vector3 outDir = (savedExitWorldPos - hideWorldPos);
                outDir.y = 0f;
                float yaw = outDir.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(outDir.normalized).eulerAngles.y
                    : fps.transform.eulerAngles.y;

                isPlayerInside = true;
                ActiveHidingSpot = this;
                LastUsedHidingSpot = this;
                fps.SetHidden(true, hideWorldPos, yaw);
                AudioClip creak = ProceduralHorrorAudio.GetDoorCreakClip();
                if (creak != null) AudioSource.PlayClipAtPoint(creak, transform.position, 0.45f);
                if (HorrorSoundscapeManager.Instance != null) HorrorSoundscapeManager.Instance.PlayScaredBreath(0.55f);
                interactor.ShowFeedback(spotType == HidingType.Cupboard ? "Hiding inside cupboard — press [F] to exit" : "Hiding under table — press [F] to exit", 2.0f);
            }
            else
            {
                ExitHiding(fps);
                interactor.ShowFeedback("Exited hiding spot", 1.2f);
            }
        }

        public void ExitHiding(SimpleFirstPersonController fps)
        {
            if (!isPlayerInside) return;
            isPlayerInside = false;
            if (ActiveHidingSpot == this) ActiveHidingSpot = null;
            if (fps != null)
            {
                fps.SetHidden(false, savedExitWorldPos);
            }
        }
    }
}
