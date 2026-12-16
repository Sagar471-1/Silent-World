using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Interaction;
    using SilentWorld.Sonar;

    [RequireComponent(typeof(Collider))]
    [RequireComponent(typeof(SonarTarget))]
    public class AudioRecordingInteractable : MonoBehaviour, IInteractable
    {
        [TextArea]
        [SerializeField] private string transcript = "Tape Log: Restore power in order: Living Room Breaker A, Dining Breaker B, then Kitchen Breaker C.";
        [SerializeField] private string recordingName = "Foyer Maintenance Tape";

        private void Awake()
        {
            SonarTarget st = GetComponent<SonarTarget>();
            if (st != null) st.SetCategory(SonarCategory.ImportantItem);
        }

        public string GetInteractionPrompt(PlayerInventory inventory) => $"[F] Play {recordingName}";

        public void Interact(PlayerInteractor interactor)
        {
            interactor?.ShowFeedback(transcript, 4.5f);
        }
    }
}
