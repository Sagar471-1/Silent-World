using System;
using UnityEngine;

namespace SilentWorld.Interaction
{
    using SilentWorld.Audio;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class PickupItem : MonoBehaviour, IInteractable
    {
        [SerializeField] private string itemId = "Key";
        [SerializeField] private string displayName = "Brass Key";
        [SerializeField] private string pickupMessage = "Picked up Brass Key";
        [SerializeField] private bool destroyOnPickup = false;

        public event Action<PickupItem> OnCollected;

        private bool collected = false;

        private void Awake()
        {
            SonarTarget target = GetComponent<SonarTarget>();
            if (target != null && target.Category == SonarCategory.NormalEnvironment)
            {
                target.SetCategory(SonarCategory.ImportantItem);
            }
        }

        public void Configure(string id, string name, string message, SonarCategory category = SonarCategory.ImportantItem)
        {
            itemId = id;
            displayName = name;
            pickupMessage = message;
            SonarTarget target = GetComponent<SonarTarget>();
            if (target != null)
            {
                target.SetCategory(category);
            }
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            return collected ? string.Empty : $"[F] Pick up {displayName}";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (collected) return;
            collected = true;

            if (interactor.Inventory != null)
            {
                interactor.Inventory.AddItem(itemId, displayName);
            }

            if (HorrorSoundscapeManager.Instance != null)
            {
                HorrorSoundscapeManager.Instance.PlayItemPickup();
            }

            interactor.ShowFeedback(string.IsNullOrEmpty(pickupMessage) ? $"Collected {displayName}" : pickupMessage, 3.0f);
            OnCollected?.Invoke(this);

            if (destroyOnPickup)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
