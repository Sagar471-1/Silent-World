using UnityEngine;

namespace SilentWorld.Riddles
{
    using SilentWorld.Interaction;

    /// <summary>
    /// Riddle 4: Steam Pipe Valves (Basement Boiler Room).
    /// Directional 3D hissing leads to 2 Shutoff Valves. Closing both stops steam
    /// and unlocks the Cellar Vault door.
    /// </summary>
    public class SteamValveRiddle : MonoBehaviour
    {
        [SerializeField] private DoorController cellarVaultDoor;
        private int shutValves = 0;

        public void Configure(DoorController vaultDoor)
        {
            cellarVaultDoor = vaultDoor;
        }

        public void NotifyValveShut(PlayerInteractor interactor)
        {
            shutValves++;
            if (shutValves >= 2)
            {
                cellarVaultDoor?.UnlockAndOpen();
                AudioRiddleManager.Instance?.MarkSteamValvesSolved();
                interactor?.ShowFeedback("Both steam pipes silenced! The Cellar Vault is unsealed!", 3.5f);
            }
            else
            {
                interactor?.ShowFeedback($"Steam Valve shut ({shutValves}/2). Follow the remaining hiss!", 2.5f);
            }
        }
    }
}
