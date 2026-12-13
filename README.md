# RepoDink

A comedy BepInEx mod for **R.E.P.O.** that gives every player a physics-simulated, articulated 3D dink and adds a **Dink Length Upgrade** that is guaranteed to appear in the shop every visit. Buying and activating more upgrades makes it progressively longer and thicker—and makes you slower because it drags along the ground.

## Features

- **Every player gets one**: All players (plus optionally the main menu avatar) get a procedural, multi-segment 3D dink with Verlet chain ground-dragging physics and optional floor-drag dust particles.
- **Always in the shop**: Every shop visit reserves an upgrade shelf slot for the **Dink Length Upgrade** (configurable count), complete with a custom rosy canister visual.
- **Pure downside progression**: Each upgrade increases your length and girth while applying a multiplicative movement speed penalty (`Pow(1 - SlowdownPerUpgrade, level)`) across walking, sprinting, and crouching—plus extra drag while crouching/crawling.
- **Multiplayer & save-synced**: Powered by **REPOLib** (`REPOLib.Modules.Items` + `REPOLib.Modules.Upgrades`), so upgrade purchases sync across all clients and persist across levels/saves.

## Requirements

- **BepInEx 5** (`BepInEx-BepInExPack-5.4.2100`)
- **REPOLib** (`Zehs-REPOLib-4.5.1` or compatible 4.x)

## Installation

1. Install **BepInEx 5** and **REPOLib** into your R.E.P.O. game directory (all players in a lobby should install the mod so everyone sees the upgrades, visuals, and shop item).
2. Copy `bin\Release\netstandard2.1\RepoDink.dll` into:
   `<R.E.P.O. Game Folder>\BepInEx\plugins\RepoDink\RepoDink.dll`

## Configuration

Run the game once with the mod installed to generate `BepInEx\config\RepoDink.cfg`:

- **`[Shop & Upgrade]`**: `UpgradeDisplayName`, `PriceMultiplierRelativeToVanilla`, `GuaranteedShopCount`, `ShowUpgradeFocusText`
- **`[Movement Slowdown]`**: `SlowdownPerUpgrade` (default `0.15`), `MinSpeedMultiplier` (default `0.15`), `CrouchExtraDragMultiplier` (default `0.90`)
- **`[Visuals & Physics]`**: `BaseLength`, `LengthPerUpgrade`, `MaxVisualLength`, `BaseRadius`, `RadiusPerUpgrade`, `ColorMode` (`FleshTone`, `MatchPlayerColor`, `CustomColor`), `CustomShaftColorHex`, `CustomTipColorHex`, `VisibleInFirstPerson`, `ShowOnMenuAvatar`, `EnableDragDust`, `AnchorOffsetY`, `AnchorOffsetZ`

## Building from Source

```powershell
dotnet restore --configfile nuget.config
dotnet build -c Release --no-restore
```

Output DLL: `bin\Release\netstandard2.1\RepoDink.dll`
