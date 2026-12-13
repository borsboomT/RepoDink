using System.Collections.Generic;
using HarmonyLib;
using REPOLib.Modules;
using UnityEngine;

namespace RepoDink.Patches
{
    [HarmonyPatch]
    internal static class ShopAndStatsPatches
    {
        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.LoadItemsFromFolder))]
        [HarmonyPostfix]
        private static void LoadItemsFromFolderPostfix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
        }

        [HarmonyPatch(typeof(ItemAttributes), nameof(ItemAttributes.GetItemNameLocalized))]
        [HarmonyPrefix]
        private static bool GetItemNameLocalizedPrefix(ItemAttributes __instance, ref string __result)
        {
            if (__instance != null && __instance.item != null && __instance.item.name == DinkUpgradeManager.ItemAssetName)
            {
                __result = DinkConfig.UpgradeDisplayName.Value;
                return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(PunManager), nameof(PunManager.ShopPopulateItemVolumes))]
        [HarmonyPrefix]
        private static void ShopPopulateItemVolumesPrefix(out List<ItemVolume> __state)
        {
            __state = null;

            if (!SemiFunc.IsMasterClientOrSingleplayer() ||
                ShopManager.instance == null ||
                DinkUpgradeManager.DinkItem == null)
            {
                return;
            }

            ShopManager shop = ShopManager.instance;
            shop.potentialItemUpgrades?.RemoveAll(i => i == DinkUpgradeManager.DinkItem);
            shop.potentialItems?.RemoveAll(i => i == DinkUpgradeManager.DinkItem);

            if (shop.itemVolumes == null || shop.itemVolumes.Count == 0)
            {
                return;
            }

            List<ItemVolume> upgradeVolumes = new List<ItemVolume>();
            for (int i = 0; i < shop.itemVolumes.Count; i++)
            {
                ItemVolume vol = shop.itemVolumes[i];
                if (vol != null && vol.itemVolume == SemiFunc.itemVolume.upgrade)
                {
                    upgradeVolumes.Add(vol);
                }
            }

            if (upgradeVolumes.Count == 0)
            {
                return;
            }

            int reserveCount = Mathf.Clamp(DinkConfig.GuaranteedShopCount.Value, 1, upgradeVolumes.Count);
            __state = new List<ItemVolume>(reserveCount);

            for (int i = 0; i < reserveCount; i++)
            {
                ItemVolume vol = upgradeVolumes[i];
                __state.Add(vol);
                shop.itemVolumes.Remove(vol);
            }
        }

        [HarmonyPatch(typeof(PunManager), nameof(PunManager.ShopPopulateItemVolumes))]
        [HarmonyPostfix]
        private static void ShopPopulateItemVolumesPostfix(PunManager __instance, List<ItemVolume> __state)
        {
            if (__state == null || __state.Count == 0 ||
                ShopManager.instance == null ||
                DinkUpgradeManager.DinkItem == null)
            {
                return;
            }

            ShopManager shop = ShopManager.instance;
            List<Item> singleItemList = new List<Item> { DinkUpgradeManager.DinkItem };

            for (int i = 0; i < __state.Count; i++)
            {
                ItemVolume vol = __state[i];
                if (vol == null)
                {
                    continue;
                }

                if (!shop.itemVolumes.Contains(vol))
                {
                    shop.itemVolumes.Add(vol);
                }

                int spawnCount = 0;
                bool spawned = __instance.SpawnShopItem(vol, singleItemList, ref spawnCount, false);
                if (!spawned)
                {
                    DinkPlugin.Log?.LogWarning("ShopPopulateItemVolumesPostfix: SpawnShopItem returned false, falling back to REPOLib Items.SpawnItem.");
                    GameObject spawnedObj = Items.SpawnItem(
                        DinkUpgradeManager.DinkItem,
                        vol.transform.position,
                        vol.transform.rotation * DinkUpgradeManager.DinkItem.spawnRotationOffset
                    );

                    if (spawnedObj != null)
                    {
                        ItemAttributes attrs = spawnedObj.GetComponent<ItemAttributes>();
                        if (attrs != null)
                        {
                            attrs.shopItem = true;
                        }
                    }
                }
            }

            DinkPlugin.Log?.LogInfo($"Guaranteed {__state.Count}x '{DinkUpgradeManager.DinkItem.itemName}' in the shop.");
        }
    }
}
