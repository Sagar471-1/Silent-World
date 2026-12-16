using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SilentWorld.Interaction
{
    using SilentWorld.Player;
    using SilentWorld.UI;

    [DisallowMultipleComponent]
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("Raycast Settings")]
        [SerializeField] private float interactDistance = 2.8f;
        [SerializeField] private LayerMask interactLayerMask = ~0;
        [SerializeField] private Transform rayOrigin;

        [Header("Optional HUD Prompt Reference")]
        [SerializeField] private Text promptText;

        private PlayerInventory inventory;
        private SimpleFirstPersonController playerController;
        private IInteractable currentTarget;
        private float feedbackTimer = 0f;
        private string transientMessage = string.Empty;
        private readonly RaycastHit[] raycastBuffer = new RaycastHit[16];
        private int cachedPlayerLayer = -1;

        public event Action<string, float> OnFeedbackShown;

        public PlayerInventory Inventory => inventory;
        public string CurrentPromptMessage { get; private set; } = string.Empty;
        public bool HasInteractableTarget => currentTarget != null;

        private void Awake()
        {
            inventory = GetComponent<PlayerInventory>();
            if (inventory == null) inventory = gameObject.AddComponent<PlayerInventory>();
            playerController = GetComponent<SimpleFirstPersonController>();
            cachedPlayerLayer = LayerMask.NameToLayer("Player");

            if (rayOrigin == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null) rayOrigin = cam.transform;
            }
        }

        public void SetPromptText(Text txt)
        {
            promptText = txt;
        }

        public void ShowFeedback(string message, float duration = 2.5f)
        {
            transientMessage = message;
            feedbackTimer = duration;
            OnFeedbackShown?.Invoke(message, duration);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f || PauseMenuController.IsPaused)
            {
                UpdatePromptUI(string.Empty);
                return;
            }

            if (feedbackTimer > 0f)
            {
                feedbackTimer -= Time.deltaTime;
            }

            if (HidingSpotInteractable.ActiveHidingSpot != null)
            {
                currentTarget = HidingSpotInteractable.ActiveHidingSpot;
                if (feedbackTimer > 0f && !string.IsNullOrEmpty(transientMessage))
                {
                    UpdatePromptUI(transientMessage);
                }
                else
                {
                    UpdatePromptUI(currentTarget.GetInteractionPrompt(inventory));
                }

                if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                {
                    currentTarget.Interact(this);
                }
                return;
            }

            ScanForInteractable();

            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
            {
                if (playerController != null) playerController.TriggerInteractAnimation();
                if (currentTarget != null)
                {
                    currentTarget.Interact(this);
                }
            }
        }

        private void ScanForInteractable()
        {
            currentTarget = null;
            if (rayOrigin == null) return;

            float effectiveDist = interactDistance;
            if (playerController != null && playerController.IsThirdPerson)
            {
                Vector3 playerEye = transform.position + Vector3.up * 1.3f;
                effectiveDist += Vector3.Distance(rayOrigin.position, playerEye);
            }

            int mask = interactLayerMask;
            if (cachedPlayerLayer >= 0) mask &= ~(1 << cachedPlayerLayer);

            Ray ray = new Ray(rayOrigin.position, rayOrigin.forward);
            int hitCount = Physics.RaycastNonAlloc(ray, raycastBuffer, effectiveDist, mask, QueryTriggerInteraction.Collide);
            if (hitCount > 0)
            {
                // In-place insertion sort by distance (zero allocation, tiny N)
                for (int i = 1; i < hitCount; i++)
                {
                    RaycastHit key = raycastBuffer[i];
                    int j = i - 1;
                    while (j >= 0 && raycastBuffer[j].distance > key.distance)
                    {
                        raycastBuffer[j + 1] = raycastBuffer[j];
                        j--;
                    }
                    raycastBuffer[j + 1] = key;
                }

                for (int i = 0; i < hitCount; i++)
                {
                    Collider hitCol = raycastBuffer[i].collider;
                    if (hitCol == null) continue;
                    // Skip the player's own CharacterController/colliders when raycasting from 3rd-person camera
                    if (hitCol.transform == transform || hitCol.transform.IsChildOf(transform)) continue;

                    IInteractable interactable = hitCol.GetComponent<IInteractable>();
                    if (interactable == null) interactable = hitCol.GetComponentInParent<IInteractable>();
                    if (interactable != null)
                    {
                        currentTarget = interactable;
                        break;
                    }

                    // Non-interactable triggers (e.g. creaking floors, noise zones) should not block interaction raycasts
                    if (!hitCol.isTrigger)
                    {
                        break;
                    }
                }
            }

            if (feedbackTimer > 0f && !string.IsNullOrEmpty(transientMessage))
            {
                UpdatePromptUI(transientMessage);
            }
            else if (currentTarget != null)
            {
                UpdatePromptUI(currentTarget.GetInteractionPrompt(inventory));
            }
            else
            {
                UpdatePromptUI(string.Empty);
            }
        }

        private void UpdatePromptUI(string msg)
        {
            CurrentPromptMessage = msg ?? string.Empty;
            if (promptText == null || !promptText.gameObject.activeInHierarchy) return;
            promptText.text = msg;
            promptText.enabled = !string.IsNullOrEmpty(msg);
        }
    }
}
