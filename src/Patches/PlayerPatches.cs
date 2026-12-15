using HarmonyLib;

namespace RepoDink.Patches
{
    internal struct SpeedState
    {
        public bool Applied;
        public float MoveSpeed;
        public float SprintSpeed;
        public float CrouchSpeed;
        public float SprintSpeedUpgrades;
    }

    internal static class SpeedPenaltyHelper
    {
        public static SpeedState ApplySpeedPenalty(PlayerController controller)
        {
            if (controller == null)
            {
                return default;
            }

            int level = DinkUpgradeManager.GetDinkLevel(controller.playerAvatarScript);
            if (level <= 0)
            {
                return default;
            }

            float mult = DinkUpgradeManager.GetSpeedMultiplier(level, controller.Crouching || controller.Crawling);

            SpeedState state = new SpeedState
            {
                Applied = true,
                MoveSpeed = controller.MoveSpeed,
                SprintSpeed = controller.SprintSpeed,
                CrouchSpeed = controller.CrouchSpeed,
                SprintSpeedUpgrades = controller.SprintSpeedUpgrades
            };

            controller.MoveSpeed *= mult;
            controller.SprintSpeed *= mult;
            controller.CrouchSpeed *= mult;
            controller.SprintSpeedUpgrades *= mult;

            return state;
        }

        public static void RestoreSpeed(PlayerController controller, SpeedState state)
        {
            if (!state.Applied || controller == null)
            {
                return;
            }

            controller.MoveSpeed = state.MoveSpeed;
            controller.SprintSpeed = state.SprintSpeed;
            controller.CrouchSpeed = state.CrouchSpeed;
            controller.SprintSpeedUpgrades = state.SprintSpeedUpgrades;
        }
    }

    [HarmonyPatch]
    internal static class PlayerPatches
    {
        [HarmonyPatch(typeof(PlayerAvatarVisuals), nameof(PlayerAvatarVisuals.Start))]
        [HarmonyPostfix]
        private static void PlayerAvatarVisualsStartPostfix(PlayerAvatarVisuals __instance)
        {
            if (__instance == null || __instance.GetComponent<PlayerDinkVisual>() != null)
            {
                return;
            }

            PlayerDinkVisual visual = __instance.gameObject.AddComponent<PlayerDinkVisual>();
            visual.Setup(__instance);

            if (__instance.playerAvatar != null && __instance.playerAvatar.isLocal)
            {
                DinkCosmeticSync.BroadcastLocalSettings(requestOthers: true);
            }
        }

        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.FixedUpdate))]
        [HarmonyPrefix]
        private static void PlayerControllerFixedUpdatePrefix(PlayerController __instance, out SpeedState __state)
        {
            __state = SpeedPenaltyHelper.ApplySpeedPenalty(__instance);
        }

        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.FixedUpdate))]
        [HarmonyPostfix]
        private static void PlayerControllerFixedUpdatePostfix(PlayerController __instance, SpeedState __state)
        {
            SpeedPenaltyHelper.RestoreSpeed(__instance, __state);
        }

        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Update))]
        [HarmonyPrefix]
        private static void PlayerControllerUpdatePrefix(PlayerController __instance, out SpeedState __state)
        {
            __state = SpeedPenaltyHelper.ApplySpeedPenalty(__instance);
        }

        [HarmonyPatch(typeof(PlayerController), nameof(PlayerController.Update))]
        [HarmonyPostfix]
        private static void PlayerControllerUpdatePostfix(PlayerController __instance, SpeedState __state)
        {
            SpeedPenaltyHelper.RestoreSpeed(__instance, __state);
        }

        [HarmonyPatch(typeof(PunManager), nameof(PunManager.ReceiveSyncData))]
        [HarmonyPostfix]
        private static void ReceiveSyncDataPostfix()
        {
            DinkUpgradeManager.SyncDictionaryFromStatsManager();
            DinkUpgradeManager.RefreshAllPlayerVisuals();
            DinkCosmeticSync.BroadcastLocalSettings(requestOthers: true);
        }
    }
}
