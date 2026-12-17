using System.Collections.Generic;
using HarmonyLib;
using REPOLib.Modules;
using UnityEngine;

namespace RepoDink.Patches
{
    [HarmonyPatch]
    internal static class ShopAndStatsPatches
    {
        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.Start))]
        [HarmonyPostfix]
        private static void StatsManagerStartPostfix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
        }

        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.RunStartStats))]
        [HarmonyPrefix]
        private static void StatsManagerRunStartStatsPrefix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
        }

        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.RunStartStats))]
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Low)]
        private static void StatsManagerRunStartStatsPostfix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
            DinkUpgradeManager.EnsureItemInStatsManager(__instance);
            DinkUpgradeManager.EnsureUpgradeInfo(__instance);
            DinkUpgradeManager.SyncDictionaryFromStatsManager();
        }

        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.LoadGame))]
        [HarmonyPostfix]
        private static void StatsManagerLoadGamePostfix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
            DinkUpgradeManager.EnsureItemInStatsManager(__instance);
            DinkUpgradeManager.EnsureUpgradeInfo(__instance);
            DinkUpgradeManager.SyncDictionaryFromStatsManager();
        }

        [HarmonyPatch(typeof(StatsManager), nameof(StatsManager.ResetAllStats))]
        [HarmonyPostfix]
        private static void StatsManagerResetAllStatsPostfix(StatsManager __instance)
        {
            DinkUpgradeManager.EnsureRegistered(__instance);
            DinkUpgradeManager.EnsureItemInStatsManager(__instance);
            DinkUpgradeManager.EnsureUpgradeInfo(__instance);
        }

        [HarmonyPatch(typeof(ShopManager), nameof(ShopManager.ShopInitialize))]
        [HarmonyPrefix]
        private static void ShopInitializePrefix()
        {
            if (StatsManager.instance != null)
            {
                DinkUpgradeManager.EnsureRegistered(StatsManager.instance);
                DinkUpgradeManager.EnsureItemInStatsManager(StatsManager.instance);
            }
        }

        [HarmonyPatch(typeof(ShopManager), nameof(ShopManager.GetAllItemsFromStatsManager))]
        [HarmonyPrefix]
        private static void GetAllItemsFromStatsManagerPrefix()
        {
            if (StatsManager.instance != null)
            {
                DinkUpgradeManager.EnsureRegistered(StatsManager.instance);
                DinkUpgradeManager.EnsureItemInStatsManager(StatsManager.instance);
            }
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

            if (!SemiFunc.IsMasterClientOrSingleplayer())
            {
                return;
            }

            if (StatsManager.instance != null)
            {
                DinkUpgradeManager.EnsureRegistered(StatsManager.instance);
                DinkUpgradeManager.EnsureItemInStatsManager(StatsManager.instance);
            }

            if (ShopManager.instance == null)
            {
                return;
            }

            if (DinkUpgradeManager.DinkItem == null)
            {
                DinkPlugin.Log?.LogWarning("ShopPopulateItemVolumesPrefix: DinkItem is null; cannot guarantee shop spawn.");
                return;
            }

            ShopManager shop = ShopManager.instance;
            shop.potentialItemUpgrades?.RemoveAll(i => i == DinkUpgradeManager.DinkItem);
            shop.potentialItems?.RemoveAll(i => i == DinkUpgradeManager.DinkItem);

            if (shop.itemVolumes == null || shop.itemVolumes.Count == 0)
            {
                return;
            }

            List<ItemVolume> matchingVolumes = CollectMatchingVolumes(shop.itemVolumes, DinkUpgradeManager.DinkItem.itemVolume);
            if (matchingVolumes.Count == 0)
            {
                DinkPlugin.Log?.LogInfo(
                    $"ShopPopulateItemVolumesPrefix: No matching volume for {DinkUpgradeManager.DinkItem.itemVolume} among {DescribeVolumes(shop.itemVolumes)}."
                );
                return;
            }

            int reserveCount = Mathf.Clamp(DinkConfig.GuaranteedShopCount.Value, 1, matchingVolumes.Count);
            __state = new List<ItemVolume>(reserveCount);

            for (int i = 0; i < reserveCount; i++)
            {
                ItemVolume vol = matchingVolumes[i];
                __state.Add(vol);
                shop.itemVolumes.Remove(vol);
            }
        }

        [HarmonyPatch(typeof(PunManager), nameof(PunManager.ShopPopulateItemVolumes))]
        [HarmonyPostfix]
        private static void ShopPopulateItemVolumesPostfix(PunManager __instance, List<ItemVolume> __state)
        {
            if (!SemiFunc.IsMasterClientOrSingleplayer() ||
                ShopManager.instance == null ||
                DinkUpgradeManager.DinkItem == null)
            {
                return;
            }

            ShopManager shop = ShopManager.instance;

            if (__state != null && __state.Count > 0)
            {
                for (int i = 0; i < __state.Count; i++)
                {
                    ItemVolume vol = __state[i];
                    if (vol == null)
                    {
                        continue;
                    }

                    if (shop.itemVolumes != null && !shop.itemVolumes.Contains(vol))
                    {
                        shop.itemVolumes.Add(vol);
                    }

                    SpawnDinkInVolume(__instance, vol);
                }

                DinkPlugin.Log?.LogInfo($"Guaranteed {__state.Count}x '{DinkUpgradeManager.DinkItem.itemName}' in the shop.");
                return;
            }

            ItemAttributes[] existingItems = Object.FindObjectsOfType<ItemAttributes>();
            for (int i = 0; i < existingItems.Length; i++)
            {
                if (existingItems[i] != null && existingItems[i].item == DinkUpgradeManager.DinkItem)
                {
                    return;
                }
            }

            if (shop.itemVolumes == null || shop.itemVolumes.Count == 0)
            {
                DinkPlugin.Log?.LogWarning("ShopPopulateItemVolumesPostfix: ShopManager.itemVolumes is empty; could not spawn upgrade.");
                return;
            }

            List<ItemVolume> fallbackVolumes = CollectMatchingVolumes(shop.itemVolumes, DinkUpgradeManager.DinkItem.itemVolume, preferEmpty: true);
            if (fallbackVolumes.Count == 0)
            {
                DinkPlugin.Log?.LogWarning(
                    $"ShopPopulateItemVolumesPostfix: No matching ItemVolume for {DinkUpgradeManager.DinkItem.itemVolume} among {DescribeVolumes(shop.itemVolumes)}."
                );
                return;
            }

            int spawnTarget = Mathf.Clamp(DinkConfig.GuaranteedShopCount.Value, 1, fallbackVolumes.Count);
            for (int i = 0; i < spawnTarget; i++)
            {
                SpawnDinkInVolume(__instance, fallbackVolumes[i]);
            }

            DinkPlugin.Log?.LogInfo($"Fallback-guaranteed {spawnTarget}x '{DinkUpgradeManager.DinkItem.itemName}' in the shop.");
        }

        private static string DescribeVolumes(List<ItemVolume> volumes)
        {
            if (volumes == null || volumes.Count == 0)
            {
                return "(none)";
            }

            HashSet<string> kinds = new HashSet<string>();
            for (int i = 0; i < volumes.Count; i++)
            {
                if (volumes[i] != null)
                {
                    kinds.Add(volumes[i].itemVolume.ToString());
                }
            }

            return string.Join(", ", kinds);
        }

        private static List<ItemVolume> CollectMatchingVolumes(
            List<ItemVolume> allVolumes,
            SemiFunc.itemVolume targetVolume,
            bool preferEmpty = false)
        {
            List<ItemVolume> matches = new List<ItemVolume>();

            for (int i = 0; i < allVolumes.Count; i++)
            {
                ItemVolume vol = allVolumes[i];
                if (vol == null || vol.itemVolume != targetVolume)
                {
                    continue;
                }

                if (!preferEmpty || vol.itemAttributes == null)
                {
                    matches.Add(vol);
                }
            }

            if (matches.Count == 0 && targetVolume != SemiFunc.itemVolume.upgrade)
            {
                for (int i = 0; i < allVolumes.Count; i++)
                {
                    ItemVolume vol = allVolumes[i];
                    if (vol != null && vol.itemVolume == SemiFunc.itemVolume.upgrade && (!preferEmpty || vol.itemAttributes == null))
                    {
                        matches.Add(vol);
                    }
                }
            }

            if (matches.Count == 0 && preferEmpty)
            {
                return CollectMatchingVolumes(allVolumes, targetVolume, preferEmpty: false);
            }

            return matches;
        }

        private static void SpawnDinkInVolume(PunManager punManager, ItemVolume vol)
        {
            List<Item> singleItemList = new List<Item> { DinkUpgradeManager.DinkItem };
            int spawnCount = 0;
            bool spawned = punManager.SpawnShopItem(vol, singleItemList, ref spawnCount, false);
            if (!spawned)
            {
                DinkPlugin.Log?.LogWarning("SpawnDinkInVolume: SpawnShopItem returned false, falling back to REPOLib Items.SpawnItem.");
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
    }
}
