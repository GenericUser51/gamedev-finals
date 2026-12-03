# Project Instructions

## Code Layout

Game code lives in `Assets/_Project/<Area>/Scripts/` (editor-only tools in an `Editor/` folder beside or inside it). Namespaces follow `Showrunner.<Area>`.

- **Gameplay** (`Showrunner.Gameplay`): scene checkpoints (`Checkpoint`), respawn volumes (`KillZone`), the scene checkpoint route and local progress (`RaceCourse`), and the run timer (`RunStopwatch`).
- **Race** (`Showrunner.Race`): track-based races. `RaceManager` runs the race loop, with its netcode messages in `RaceManager.Network.cs` (partial class) and phases in `RacePhase.cs`. `RaceTrackInstance` builds a track's runtime barriers, beacons and start grid; tracks are `RaceTrack` assets listed in `RaceTrackLibrary`. Don't confuse it with `Gameplay.RaceCourse`.
- **Player** (`Showrunner.Player`):
  - `Movement/`: `PlayerMovement` (fixed-tick controller), its enums in `MovementEnums.cs`, and one class per state in `States/`.
  - `Body/`: `PlayerBodyAnimator` (full-body model and IK), with finger and wrist posing in `HandPose`, plus `PlayerArms` and `PlayerTint`.
  - `Camera/`, `Input/` and `Audio/` hold the rest of the player's components.
- **Multiplayer** (`Showrunner.Multiplayer`): `NetworkPlayer` (also owns the static `IsMenuOpen` input-focus flag), body sync, spawn points and LAN discovery. The in-game UI drives hosting and joining; there is no separate session UI.
- **UI** (`Showrunner.UI`): every screen is built from code through `UIFactory`, and nothing is placed in scenes.
  - `GameUI` is auto-created in playable scenes and handles the pause, settings and host/join menus, sessions and run state.
  - The HUD is in `GameHudView` (with `RaceHudView` for race elements).
  - `MainMenuUI` is the MainMenu scene's menu; its colour picker is `CustomizeView`. `SettingsView`, `MultiplayerView` and `ServerBrowserView` are shared by both menus.
- **Level** / **Art**: editor tools for the city backdrop and sky, plus the generated art assets.

## Conventions

- No code comments and no decorative Inspector attributes (`[Header]`, `[Tooltip]`, `[Space]`).
- Keep classes focused. When a component grows large, split it into a view/helper class or a `partial` file named `<Class>.<Part>.cs`. The file matching the class name must hold the `MonoBehaviour` declaration.

## Rooftop Props Kit

- 1:1 meter scale greybox rooftop prop prefabs live in `Assets/Kit/Props/` (with shared materials in `Assets/Kit/Props/Materials/` and procedural meshes in `Assets/Kit/Props/Meshes/`).
- **Shared Materials:** Most prop prefabs share the `.mat` files in `Assets/Kit/Props/Materials/`, so changing a material's color or texture will update all prefabs that use it. To customize a single prefab independently, assign or duplicate a separate `.mat` for that prefab's renderers (or `ModularLinearProp` material slots).
- Linear/extendable props (fences, solid hoarding, straight parapets, straight guardrails, clotheslines, straight cornices, truss/plank bridges, glass windscreens, acoustic screens, walkway pads, conduit runs, string-light spans, temporary timber rails, roof shed tunnels, and rebar columns/shear walls) use the `RisingTide.Kit.ModularLinearProp` component (`Assets/Scripts/Kit/ModularLinearProp.cs`, with the per-style builders in `ModularLinearProp.Styles.cs`). Adjust `length` (and `height` / `rebarHeight` on rebar props) in the Inspector or call `Rebuild()` instead of scaling `Transform.localScale`.
