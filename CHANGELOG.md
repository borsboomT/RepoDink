# Changelog

## 1.0.2 - LateJoin+ Sync Compatibility
- Fixed late-joining client dictionary synchronization by re-binding `DinkUpgrade.PlayerDictionary` to `StatsManager.dictionaryOfDictionaries["playerUpgradeDinkLength"]` after `PunManager.ReceiveSyncData` (ensuring LateJoin+ `StatsSync` resyncs and LateJoin+ Admin Panel sliders stay fully in sync for late joiners).

## 1.0.1 - Storefront Icon Fix
- Replaced the Thunderstore package icon with a clean SFW stylized upgrade canister icon.

## 1.0.0 - Initial Release
- Added a procedural, physics-simulated articulated 3D dink to all players (plus optional main menu preview) with Verlet chain ground-dragging physics and optional floor-drag dust particles.
- Added the **Dink Length Upgrade** shop item (via REPOLib), guaranteed to appear in every shop visit.
- Each upgrade level grows your dink longer and thicker while applying a progressive multiplicative movement speed penalty from ground drag (with extra drag when crouching or crawling).
- Full multiplayer synchronization and save persistence via REPOLib upgrades, plus comprehensive BepInEx configuration options (`BepInEx/config/RepoDink.cfg`).
