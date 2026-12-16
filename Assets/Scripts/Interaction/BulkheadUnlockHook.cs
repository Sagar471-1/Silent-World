using UnityEngine;

namespace SilentWorld.Interaction
{
    /// <summary>
    /// Unlocks a target DoorController (e.g., Vault Bulkhead Return Door) when the linked PickupItem is collected.
    /// </summary>
    public class BulkheadUnlockHook : MonoBehaviour
    {
        [SerializeField] private DoorController targetDoor;
        private PickupItem pickup;

        private void Awake()
        {
            pickup = GetComponent<PickupItem>();
        }

        private void OnEnable()
        {
            if (pickup != null) pickup.OnCollected += HandleCollected;
        }

        private void OnDisable()
        {
            if (pickup != null) pickup.OnCollected -= HandleCollected;
        }

        public void Configure(DoorController door)
        {
            targetDoor = door;
        }

        private void HandleCollected(PickupItem item)
        {
            if (targetDoor != null)
            {
                targetDoor.UnlockAndOpen();
            }
        }
    }
}
