namespace SilentWorld.Interaction
{
    public interface IInteractable
    {
        string GetInteractionPrompt(PlayerInventory inventory);
        void Interact(PlayerInteractor interactor);
    }
}
