# Changelog

## 1.0.8 - Uncontrollable White Tip Spewer Bursts
- Added random, uncontrollable Spewer (`SemiPuke`) particle/light/sound bursts erupting directly from each player's dink tip (`DinkSpewEffect`), recolored creamy white on isolated cloned materials/particle systems so vanilla Spewers stay unchanged.
- Buying more **Dink Length Upgrades** increases burst frequency multiplicatively (`SpewIntervalMultiplierPerUpgrade` per level down to `SpewMinIntervalFloor`), while players have no manual trigger or toggle to stop or fire it.
- Added authoritative player-only arc hit detection (`ApplySpewDamage`) that damages and knocks back players caught in the white stream (with wall occlusion, per-victim cooldown, and optional `SpewHurtsSelf`), synced across multiplayer via `DinkSpewSync`.
- Added `[Spew]` configuration options in `BepInEx/config/RepoDink.cfg`.

## 1.0.7 - Item Dictionary & Shop Registration Reliability Fix
- Fixed `DinkItem` missing from `StatsManager.itemDictionary` on the host (caused by `REPOLib._initialItemsRegistered` queueing timing and `LoadGame` / `ResetAllStats` dictionary resets), which caused both the missing shop upgrade and LateJoin+'s `"The host's game has no item ..."` spawn error.
- Added `EnsureItemInStatsManager()` (inserting into `itemDictionary` and `item*` stat dictionaries immediately and verifying the `"Items/Item Upgrade Dink Length"` network prefab), `HideFlags.DontUnloadUnusedAsset` on runtime ScriptableObjects, `Resources` template fallbacks, and hooks on `StatsManager.LoadGame`, `StatsManager.ResetAllStats`, `ShopManager.ShopInitialize`, and `ShopManager.GetAllItemsFromStatsManager`.

## 1.0.6 - Customizer Cursor Overlay Fix
- Replaced `GUI.Window` with a draggable `GUI.Box` + `GUILayout.BeginArea` panel and rendered a crisp software cursor overlay on top of the F7 **Dink Customizer** window and floating button so the mouse never disappears underneath the UI.

## 1.0.5 - Exact Lower-Front Anchor, Live Customizer UI, Per-Player Cosmetics & Self Opacity
- Overhauled anchor placement to resolve the player's actual `BodyBottomMesh` bounds in torso-local space (`_worldRigRoot` at pure `(1, 1, 1)` scene-root scale), keeping the dink anchored cleanly on the lower-front center of every character and menu preview.
- Added the live **Dink Customizer** UI (`F7` hotkey or button in Cosmetics / Pause / Lobby / Main Menu) featuring an interactive 2D HSV color picker, quick swatches, shaft/tip tabs, live X/Y/Z anchor sliders, 3D model rotation buttons, and a preview upgrade length slider.
- Added per-player networked cosmetic sync (`DinkCosmeticSync` via REPOLib `NetworkedEvent`) so each player's color and anchor position function as their own personal character cosmetic.
- Added a local-only **Self Opacity** setting (`0%`–`100%`) so players can fade or hide their own dink from their own POV while remaining 100% visible to other players.

## 1.0.4 - Live Anchor Offsets & Player Color Matching Fix
- Fixed `MatchPlayerColor` (and canister/material tinting) to target R.E.P.O.'s custom body shader properties (`_AlbedoColor` and `_FresnelColor`) and clone/read live `PlayerCosmetics.playerMaterials` so both in-game players and the menu avatar match accurately.
- Fixed `AnchorOffsetY` / `AnchorOffsetZ` (and added `AnchorOffsetX`) so anchor offsets apply live every frame when adjusted in-game instead of only once at `Start()`.

## 1.0.3 - Shop Registration & Spawning Fix
- Fixed the **Dink Length Upgrade** not appearing in the shop: moved registration from the editor-only `StatsManager.LoadItemsFromFolder` to runtime `StatsManager.Start` and `StatsManager.RunStartStats` (running before REPOLib's `RunStartStatsPatch`), with a fallback check in `PunManager.ShopPopulateItemVolumes`.
- Hardened template lookup (`item_upgrade`/`player_upgrade` + child `ItemUpgrade`/`ItemToggle`), canister topper mesh-bounds positioning, and shop `ItemVolume` matching/fallback spawning.

## 1.0.2 - LateJoin+ Sync Compatibility
- Fixed late-joining client dictionary synchronization by re-binding `DinkUpgrade.PlayerDictionary` to `StatsManager.dictionaryOfDictionaries["playerUpgradeDinkLength"]` after `PunManager.ReceiveSyncData` (ensuring LateJoin+ `StatsSync` resyncs and LateJoin+ Admin Panel sliders stay fully in sync for late joiners).

## 1.0.1 - Storefront Icon Fix
- Replaced the Thunderstore package icon with a clean SFW stylized upgrade canister icon.

## 1.0.0 - Initial Release
- Added a procedural, physics-simulated articulated 3D dink to all players (plus optional main menu preview) with Verlet chain ground-dragging physics and optional floor-drag dust particles.
- Added the **Dink Length Upgrade** shop item (via REPOLib), guaranteed to appear in every shop visit.
- Each upgrade level grows your dink longer and thicker while applying a progressive multiplicative movement speed penalty from ground drag (with extra drag when crouching or crawling).
- Full multiplayer synchronization and save persistence via REPOLib upgrades, plus comprehensive BepInEx configuration options (`BepInEx/config/RepoDink.cfg`).
