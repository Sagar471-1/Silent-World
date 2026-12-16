# Silent World

![Silent World Cover](SilentWorld_Cover.jpg)

**Silent World** is a first-person acoustic-sonar survival horror game built in **Unity (URP)**. Navigate a pitch-black mansion using echolocation sonar pulses—illuminating architecture, riddles, and escape items while avoiding sound-sensitive threats like **The Stalker** and **The Shadow**.

> **Note on Repository Scope:** This is a **public showcase & code-architecture repository**. Playable builds, Unity scenes, prefabs, 3D models, audio, and project settings are intentionally excluded so the game cannot be downloaded, rebuilt, or modified.

---

## Gameplay Preview Video

> **GitHub Inline Video Tip:** To render the video player directly inside this page on GitHub, click **Edit (`README.md`)** on GitHub and drag-and-drop `CrazyGames_Covers/SilentWorld_Preview_Landscape_16x9.mp4` here.

- [▶ Watch Gameplay Preview (16:9 MP4)](CrazyGames_Covers/SilentWorld_Preview_Landscape_16x9.mp4)

---

## Core Systems & Architecture

This repository includes the C# gameplay scripts and custom URP shaders powering the game:

- **Sonar & Echolocation (`Assets/Scripts/Sonar/`, `Assets/SonarFx/`)**
  - `SonarController`, `SonarPulseWave`, `SonarTarget`, `SonarEnergySystem`, `AcousticTracerSystem`
  - `SonarFxRendererFeature` & `SonarFxURPDriver` for URP acoustic pulse rendering
- **Enemy AI & Hazards (`Assets/Scripts/AI/`)**
  - `StalkerAI` (sound-reactive pursuit), `ShadowHazard`, `MonsterVoiceBank`
- **Puzzles & Riddles (`Assets/Scripts/Riddles/`)**
  - `ResonancePianoRiddle`, `SteamValveRiddle`, `SonarPlaqueEmitter`, and interactable puzzle hooks
- **Stealth, Audio & Environment (`Assets/Scripts/Audio/`, `Assets/Scripts/Environment/`, `Assets/Scripts/Interaction/`)**
  - `HorrorSoundscapeManager`, `ProceduralHorrorAudio`, `SoundEmitter`
  - `CreakingFloorTrigger`, `NoiseMaskZone`, `NoiseProp`, `HidingSpotInteractable`, `DoorController`
- **Core, Player & UI (`Assets/Scripts/Core/`, `Assets/Scripts/Player/`, `Assets/Scripts/UI/`)**
  - `GameManager`, `AsyncSceneLoader`, `GameSessionStats`, HUD, Pause, Inventory, Survival Journal, Victory & Game Over screens
- **Custom URP Shaders (`Assets/Shaders/`)**
  - `SonarFxURP.shader`, `SonarHologram.shader`, `PlayerRimSilhouette.shader`, `MonsterSenseDotMatrix.shader`

---

## Included Repository Structure

```text
Silent World/
├── Assets/
│   ├── Scripts/          # C# gameplay, AI, sonar, riddles, audio & UI scripts
│   ├── Shaders/          # Custom URP sonar & silhouette shaders
│   └── SonarFx/          # URP sonar driver
├── CrazyGames_Covers/    # Preview videos & promotional cover art
├── CREDITS.md            # Third-party CC0 / CC-BY asset attributions
├── LICENSE               # All Rights Reserved
├── README.md
└── SilentWorld_Cover.jpg
```

---

## Credits & License

- See [CREDITS.md](CREDITS.md) for third-party CC0 / CC-BY asset attributions.
- See [LICENSE](LICENSE) — **All Rights Reserved**.
