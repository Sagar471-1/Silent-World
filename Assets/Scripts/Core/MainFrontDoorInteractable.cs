using UnityEngine;

namespace SilentWorld.Core
{
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    /// <summary>
    /// 3-Lock Main Front Door in the Central Foyer.
    /// Requires West Crest (Clock/Safe), East Crest (Piano), and Vault Master Crest (Cellar Vault).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class MainFrontDoorInteractable : MonoBehaviour, IInteractable
    {
        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.EscapeClue);
        }

        public string GetInteractionPrompt(PlayerInventory inventory)
        {
            int unlocked = GameManager.Instance != null ? GameManager.Instance.GetUnlockedLockCount() : 0;
            if (unlocked >= 3)
            {
                return "[F] UNLOCK MAIN FRONT DOOR & ESCAPE!";
            }
            return $"Main Front Door ({unlocked}/3 Locks: West Crest, East Crest, Vault Relic)";
        }

        public void Interact(PlayerInteractor interactor)
        {
            if (GameManager.Instance != null && GameManager.Instance.HasAllFrontDoorLocks())
            {
                GameManager.Instance.TriggerVictory();
            }
            else
            {
                int unlocked = GameManager.Instance != null ? GameManager.Instance.GetUnlockedLockCount() : 0;
                if (interactor != null) interactor.ShowFeedback($"Front Door Sealed ({unlocked}/3 Crests collected)", 3.0f);
            }
        }
    }
}
