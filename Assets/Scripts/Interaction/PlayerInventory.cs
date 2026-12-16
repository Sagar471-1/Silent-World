using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentWorld.Interaction
{
    using SilentWorld.Player;

    [DisallowMultipleComponent]
    public class PlayerInventory : MonoBehaviour
    {
        public const string ItemHealthPotion = "HealthPotion";
        public const string ItemSurvivalJournal = "SurvivalJournal";

        [Header("Starting Supplies")]
        [SerializeField] private int startingHealthPotions = 1;

        private readonly HashSet<string> collectedIds = new HashSet<string>();
        private readonly List<string> itemDisplayNames = new List<string>();
        private int healthPotionCount = 1;

        public event Action<string, string> OnItemAdded;
        public event Action<int> OnPotionCountChanged;

        public IReadOnlyCollection<string> CollectedIds => collectedIds;
        public IReadOnlyList<string> ItemDisplayNames => itemDisplayNames;
        public int HealthPotionCount => healthPotionCount;

        private void Awake()
        {
            healthPotionCount = Mathf.Max(0, startingHealthPotions);
        }

        public bool HasItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            if (itemId == ItemHealthPotion) return healthPotionCount > 0;
            return collectedIds.Contains(itemId);
        }

        public bool AddItem(string itemId, string displayName = null)
        {
            if (string.IsNullOrEmpty(itemId)) return false;

            if (itemId == ItemHealthPotion)
            {
                healthPotionCount++;
                OnPotionCountChanged?.Invoke(healthPotionCount);
                OnItemAdded?.Invoke(itemId, string.IsNullOrEmpty(displayName) ? "Health Potion" : displayName);
                return true;
            }

            if (!collectedIds.Add(itemId)) return false;

            string label = string.IsNullOrEmpty(displayName) ? itemId : displayName;
            itemDisplayNames.Add(label);
            OnItemAdded?.Invoke(itemId, label);
            return true;
        }

        public bool TryConsumePotion(PlayerHealth health, float healAmount, out string feedback)
        {
            if (healthPotionCount <= 0)
            {
                feedback = "No Health Potions remaining!";
                return false;
            }

            if (health == null || health.IsDead)
            {
                feedback = "Cannot heal right now.";
                return false;
            }

            if (health.CurrentHealth >= health.MaxHealth - 0.5f)
            {
                feedback = "Health is already full!";
                return false;
            }

            healthPotionCount--;
            health.Heal(healAmount);
            OnPotionCountChanged?.Invoke(healthPotionCount);
            feedback = $"Used Health Potion (+{Mathf.RoundToInt(healAmount)} HP)";
            return true;
        }

        public bool RemoveItem(string itemId)
        {
            if (itemId == ItemHealthPotion)
            {
                if (healthPotionCount <= 0) return false;
                healthPotionCount--;
                OnPotionCountChanged?.Invoke(healthPotionCount);
                return true;
            }
            return collectedIds.Remove(itemId);
        }
    }
}
