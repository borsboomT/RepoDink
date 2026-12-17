# RepoDink

A comedy BepInEx mod for **R.E.P.O.** that gives every player a physics-simulated, articulated 3D dink and adds a **Dink Length Upgrade** that is guaranteed to appear in the shop every visit. Buying and activating more upgrades makes it progressively longer and thicker—and makes you slower because it drags along the ground.

## Features

- **Every player gets one**: All players (plus the main menu / cosmetics 3D avatar preview) get a procedural, multi-segment 3D dink anchored to their lower-front torso with Verlet chain ground-dragging physics and optional floor-drag dust particles.
- **Live Dink Customizer (`F7`)**: Open the **Dink Customizer** anytime with `F7` (or click the **Dink Customizer (F7)** button in the Main Menu, Lobby, Pause Menu, or Cosmetics screen) to tweak everything live alongside the rotating 3D character preview:
  - **Interactive HSV Color Picker** + quick swatches, shaft/tip selection, auto-tint tip, Flesh Tone, and Match Player Color modes.
  - **Live Anchor Offset Sliders (X / Y / Z)** and a **Preview Upgrade Length** slider (`Lv.0`–`Lv.8`) to test how it hangs and drags.
  - **Per-Player Cosmetics**: Your chosen colors and anchor offsets are synced per player over REPOLib (`DinkCosmeticSync`), so every player keeps their own personal look in multiplayer.
  - **Local-Only Self Opacity (`0%`–`100%`)**: Fade or completely hide your own dink from your own point of view while other players still see it at 100%.
- **Always in the shop**: Every shop visit reserves an upgrade shelf slot for the **Dink Length Upgrade** (configurable count), complete with a custom rosy canister visual.
- **Pure downside progression**: Each upgrade increases your length and girth while applying a multiplicative movement speed penalty (`Pow(1 - SlowdownPerUpgrade, level)`) across walking, sprinting, and crouching—plus extra drag while crouching/crawling.
- **Uncontrollable white tip Spewer bursts**: Every dink randomly fires R.E.P.O.'s Spewer (`SemiPuke`) burst from the tip—recolored creamy white—completely out of the player's control, hurting hit players and firing more frequently with each upgrade (`[Spew]` synced in multiplayer via `DinkSpewSync`).
- **Multiplayer, save-synced & LateJoin+ compatible**: Powered by **REPOLib** (`REPOLib.Modules.Items` + `REPOLib.Modules.Upgrades`), with automatic dictionary re-binding on `ReceiveSyncData` for late-joining players.

## Requirements

- **BepInEx 5** (`BepInEx-BepInExPack-5.4.2100`)
- **REPOLib** (`Zehs-REPOLib-4.5.1` or compatible 4.x)

## Installation

1. Install **BepInEx 5** and **REPOLib** into your R.E.P.O. game directory (all players in a lobby should install the mod so everyone sees the upgrades, visuals, and shop item).
2. Import the `.zip` into your mod manager (r2modman / Gale / Thunderstore Mod Manager), or copy `bin\Release\netstandard2.1\RepoDink.dll` into:
   `<R.E.P.O. Game Folder>\BepInEx\plugins\RepoDink\RepoDink.dll`

## Configuration

Run the game once with the mod installed to generate `BepInEx\config\RepoDink.cfg` (or edit live in-game with `F7`):

- **`[Shop & Upgrade]`**: `UpgradeDisplayName`, `PriceMultiplierRelativeToVanilla`, `GuaranteedShopCount`, `ShowUpgradeFocusText`
- **`[Movement Slowdown]`**: `SlowdownPerUpgrade` (default `0.15`), `MinSpeedMultiplier` (default `0.15`), `CrouchExtraDragMultiplier` (default `0.90`)
- **`[Visuals & Physics]`**: `BaseLength`, `LengthPerUpgrade`, `MaxVisualLength`, `BaseRadius`, `RadiusPerUpgrade`, `ColorMode` (`FleshTone`, `MatchPlayerColor`, `CustomColor`), `CustomShaftColorHex`, `CustomTipColorHex`, `VisibleInFirstPerson`, `SelfOpacity`, `ShowOnMenuAvatar`, `EnableDragDust`, `AnchorOffsetX`, `AnchorOffsetY`, `AnchorOffsetZ`
- **`[Customizer UI]`**: `CustomizerHotkey` (default `F7`), `AutoTintTip`
- **`[Spew]`**: `SpewEnabled`, `SpewBaseMinInterval`, `SpewBaseMaxInterval`, `SpewIntervalMultiplierPerUpgrade`, `SpewMinIntervalFloor`, `SpewDuration`, `SpewRange`, `SpewDamage`, `SpewDamageCooldown`, `SpewHurtsSelf`

## Building from Source

```powershell
dotnet restore --configfile nuget.config
dotnet build -c Release --no-restore
```

Output DLL: `bin\Release\netstandard2.1\RepoDink.dll`
