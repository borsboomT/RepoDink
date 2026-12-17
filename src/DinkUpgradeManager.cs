using System;
using System.Collections.Generic;
using Photon.Pun;
using REPOLib.Modules;
using UnityEngine;
using UnityEngine.Events;

namespace RepoDink
{
    public static class DinkUpgradeManager
    {
        public const string UpgradeId = "DinkLength";
        public const string StatsDictionaryKey = "playerUpgrade" + UpgradeId;
        public const string ItemAssetName = "Item Upgrade Dink Length";

        public static Item DinkItem { get; private set; }
        public static PlayerUpgrade DinkUpgrade { get; private set; }

        private static bool _initialized;
        private static GameObject _prefabContainer;

        public static void EnsureRegistered(StatsManager statsManager)
        {
            if (statsManager == null)
            {
                return;
            }

            if (_initialized && DinkItem != null && _prefabContainer != null)
            {
                EnsureItemInStatsManager(statsManager);
                EnsureUpgradeInfo(statsManager);
                return;
            }

            Item templateItem = FindTemplateUpgradeItem(statsManager);
            if (templateItem == null || templateItem.prefab == null || templateItem.prefab.Prefab == null)
            {
                int dictCount = statsManager.itemDictionary != null ? statsManager.itemDictionary.Count : -1;
                int upgradeTypedCount = CountUpgradeTypedItems(statsManager);
                DinkPlugin.Log?.LogError(
                    $"DinkUpgradeManager: Could not find a vanilla upgrade template (itemDictionary.Count={dictCount}, upgradeTypedCount={upgradeTypedCount})."
                );
                return;
            }

            GameObject templatePrefab = templateItem.prefab.Prefab;

            if (_prefabContainer == null)
            {
                _prefabContainer = new GameObject("RepoDinkPrefabContainer");
                _prefabContainer.SetActive(false);
                UnityEngine.Object.DontDestroyOnLoad(_prefabContainer);
            }

            GameObject prefabClone = UnityEngine.Object.Instantiate(templatePrefab, _prefabContainer.transform);
            prefabClone.name = ItemAssetName;
            prefabClone.SetActive(true);
            prefabClone.hideFlags = HideFlags.None;

            PhotonView photonView = prefabClone.GetComponent<PhotonView>();
            if (photonView != null)
            {
                photonView.ViewID = 0;
            }

            StripVanillaUpgradeTriggers(prefabClone);

            ItemUpgrade itemUpgrade = prefabClone.GetComponentInChildren<ItemUpgrade>(true);
            if (itemUpgrade == null)
            {
                DinkPlugin.Log?.LogError($"DinkUpgradeManager: Cloned template '{templateItem.name}' has no ItemUpgrade component.");
                UnityEngine.Object.DestroyImmediate(prefabClone);
                return;
            }

            if (itemUpgrade.gameObject.GetComponent<DinkUpgradeTrigger>() == null)
            {
                itemUpgrade.gameObject.AddComponent<DinkUpgradeTrigger>();
            }

            ColorPresets colorPreset = ScriptableObject.CreateInstance<ColorPresets>();
            colorPreset.name = "ColorPreset_DinkUpgrade";
            colorPreset.hideFlags = HideFlags.DontUnloadUnusedAsset;
            colorPreset.colorMain = new Color(0.95f, 0.52f, 0.65f, 1f);
            colorPreset.colorLight = new Color(1.0f, 0.78f, 0.85f, 1f);
            colorPreset.colorDark = new Color(0.65f, 0.25f, 0.38f, 1f);

            Item customItem = UnityEngine.Object.Instantiate(templateItem);
            customItem.name = ItemAssetName;
            customItem.hideFlags = HideFlags.DontUnloadUnusedAsset;
            customItem.itemName = DinkConfig.UpgradeDisplayName.Value;
            customItem.itemNameLocalized = null;
            customItem.description = "Increases your dink length. Makes you slower because it drags on the ground.";
            customItem.disabled = false;
            customItem.maxAmount = 999;
            customItem.maxAmountInShop = Mathf.Max(10, DinkConfig.GuaranteedShopCount.Value);
            customItem.maxPurchase = false;
            customItem.maxPurchaseAmount = 0;
            customItem.minPlayerCount = 1;
            customItem.colorPreset = colorPreset;

            Value priceValue = templateItem.value != null
                ? UnityEngine.Object.Instantiate(templateItem.value)
                : ScriptableObject.CreateInstance<Value>();
            float priceMult = Mathf.Max(0.05f, DinkConfig.PriceMultiplierRelativeToVanilla.Value);
            float baseMin = templateItem.value != null ? templateItem.value.valueMin : 4f;
            float baseMax = templateItem.value != null ? templateItem.value.valueMax : 6f;
            priceValue.name = "Value_DinkUpgrade";
            priceValue.hideFlags = HideFlags.DontUnloadUnusedAsset;
            priceValue.valueMin = Mathf.Max(1f, Mathf.Round(baseMin * priceMult));
            priceValue.valueMax = Mathf.Max(priceValue.valueMin, Mathf.Round(baseMax * priceMult));
            customItem.value = priceValue;

            ItemAttributes attrs = prefabClone.GetComponent<ItemAttributes>();
            attrs.item = customItem;
            attrs.itemName = customItem.itemName;
            attrs.itemAssetName = customItem.name;
            attrs.colorPreset = colorPreset;
            attrs.itemValueMin = customItem.value.valueMin;
            attrs.itemValueMax = customItem.value.valueMax;
            attrs.hasIcon = false;
            attrs.icon = null;

            itemUpgrade.upgradeEvent = new UnityEvent();
            itemUpgrade.colorPreset = colorPreset;
            itemUpgrade.beamColor = colorPreset.colorMain;
            itemUpgrade.isPlayerUpgrade = true;

            try
            {
                CustomizeCanisterVisuals(prefabClone, colorPreset);
            }
            catch (Exception ex)
            {
                DinkPlugin.Log?.LogWarning($"DinkUpgradeManager: CustomizeCanisterVisuals failed (continuing registration): {ex.Message}");
            }

            PrefabRef prefabRef = Items.RegisterItem(attrs);
            if (prefabRef == null)
            {
                if (NetworkPrefabs.TryGetNetworkPrefabRef("Items/" + ItemAssetName, out PrefabRef existingRef) && existingRef != null)
                {
                    customItem.prefab = existingRef;
                    prefabRef = existingRef;
                    DinkPlugin.Log?.LogWarning("DinkUpgradeManager: Items.RegisterItem returned null; recovered existing NetworkPrefabRef.");
                }
                else
                {
                    DinkPlugin.Log?.LogError("DinkUpgradeManager: REPOLib Items.RegisterItem returned null and no existing NetworkPrefabRef was found.");
                    UnityEngine.Object.DestroyImmediate(prefabClone);
                    return;
                }
            }

            DinkUpgrade = Upgrades.GetUpgrade(UpgradeId)
                ?? Upgrades.RegisterUpgrade(UpgradeId, customItem, OnUpgradeStart, OnUpgradeApplied);
            DinkItem = customItem;
            _initialized = true;

            EnsureItemInStatsManager(statsManager);
            EnsureUpgradeInfo(statsManager);

            DinkPlugin.Log?.LogInfo(
                $"Registered upgrade '{customItem.itemName}' (ID: {UpgradeId}, Asset: {customItem.name}, Type: {customItem.itemType}, Volume: {customItem.itemVolume}, Value: {priceValue.valueMin}-{priceValue.valueMax}, Prefab: {prefabRef.ResourcePath})."
            );
        }

        public static void EnsureItemInStatsManager(StatsManager statsManager)
        {
            if (DinkItem == null || statsManager == null)
            {
                return;
            }

            DinkItem.disabled = false;

            if (!NetworkPrefabs.HasNetworkPrefab("Items/" + ItemAssetName) && _prefabContainer != null)
            {
                ItemAttributes attrs = _prefabContainer.GetComponentInChildren<ItemAttributes>(true);
                if (attrs != null)
                {
                    PrefabRef r = NetworkPrefabs.RegisterNetworkPrefab("Items/" + ItemAssetName, attrs.gameObject);
                    if (r != null)
                    {
                        DinkItem.prefab = r;
                    }
                }
            }

            if (statsManager.itemDictionary == null)
            {
                return;
            }

            if (!statsManager.itemDictionary.TryGetValue(DinkItem.name, out Item existing) || existing == null)
            {
                statsManager.itemDictionary[DinkItem.name] = DinkItem;

                List<Dictionary<string, int>> itemDicts = statsManager.AllDictionariesWithPrefix("item");
                if (itemDicts != null)
                {
                    for (int i = 0; i < itemDicts.Count; i++)
                    {
                        Dictionary<string, int> d = itemDicts[i];
                        if (d != null && !d.ContainsKey(DinkItem.name))
                        {
                            d[DinkItem.name] = 0;
                        }
                    }
                }

                DinkPlugin.Log?.LogInfo(
                    $"Inserted '{DinkItem.name}' into StatsManager.itemDictionary (total={statsManager.itemDictionary.Count})."
                );
            }
        }

        public static void EnsureUpgradeInfo(StatsManager statsManager)
        {
            if (statsManager == null || statsManager.upgradesInfo == null)
            {
                return;
            }

            if (!statsManager.upgradesInfo.ContainsKey(UpgradeId))
            {
                statsManager.upgradesInfo[UpgradeId] = new StatsManager.UpgradeInfo
                {
                    displayName = DinkConfig.UpgradeDisplayName.Value,
                    displayNameLocalized = null
                };
            }
        }

        private static int CountUpgradeTypedItems(StatsManager statsManager)
        {
            if (statsManager == null || statsManager.itemDictionary == null)
            {
                return 0;
            }

            int count = 0;
            foreach (Item item in statsManager.itemDictionary.Values)
            {
                if (item != null &&
                    (item.itemType == SemiFunc.itemType.item_upgrade || item.itemType == SemiFunc.itemType.player_upgrade))
                {
                    count++;
                }
            }
            return count;
        }

        private static Item FindTemplateUpgradeItem(StatsManager statsManager)
        {
            if (statsManager != null && statsManager.itemDictionary != null && statsManager.itemDictionary.Count > 0)
            {
                Item fromDict = FindTemplateFromCollection(statsManager.itemDictionary.Values);
                if (fromDict != null)
                {
                    return fromDict;
                }
            }

            Item[] loadedItems = Resources.FindObjectsOfTypeAll<Item>();
            if (loadedItems != null && loadedItems.Length > 0)
            {
                Item fromLoaded = FindTemplateFromCollection(loadedItems);
                if (fromLoaded != null)
                {
                    return fromLoaded;
                }
            }

            Item[] resourceItems = Resources.LoadAll<Item>("items");
            if (resourceItems != null && resourceItems.Length > 0)
            {
                return FindTemplateFromCollection(resourceItems);
            }

            return null;
        }

        private static Item FindTemplateFromCollection(IEnumerable<Item> items)
        {
            if (items == null)
            {
                return null;
            }

            Item fallback = null;
            foreach (Item item in items)
            {
                try
                {
                    if (item == null || item.name == ItemAssetName || item.prefab == null || item.prefab.Prefab == null)
                    {
                        continue;
                    }

                    if (item.itemType != SemiFunc.itemType.item_upgrade &&
                        item.itemType != SemiFunc.itemType.player_upgrade)
                    {
                        continue;
                    }

                    GameObject go = item.prefab.Prefab;
                    if (go.GetComponent<ItemAttributes>() == null ||
                        go.GetComponentInChildren<ItemUpgrade>(true) == null ||
                        go.GetComponentInChildren<ItemToggle>(true) == null)
                    {
                        continue;
                    }

                    if (item.name.IndexOf("Sprint", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        item.name.IndexOf("Health", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        item.name.IndexOf("Speed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        item.name.IndexOf("Strength", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return item;
                    }

                    if (fallback == null)
                    {
                        fallback = item;
                    }
                }
                catch
                {
                    // Skip malformed third-party modded item entries
                }
            }

            return fallback;
        }

        private static void StripVanillaUpgradeTriggers(GameObject prefabClone)
        {
            MonoBehaviour[] behaviours = prefabClone.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (MonoBehaviour comp in behaviours)
            {
                if (comp == null)
                {
                    continue;
                }

                Type type = comp.GetType();
                if (type.Name.StartsWith("ItemUpgrade", StringComparison.Ordinal) &&
                    type != typeof(ItemUpgrade) &&
                    type != typeof(ItemUpgradeParticleEffects))
                {
                    UnityEngine.Object.DestroyImmediate(comp);
                }
            }
        }

        private static void CustomizeCanisterVisuals(GameObject prefabClone, ColorPresets colorPreset)
        {
            MeshRenderer[] renderers = prefabClone.GetComponentsInChildren<MeshRenderer>(true);
            Material baseMat = null;

            foreach (MeshRenderer mr in renderers)
            {
                if (mr == null)
                {
                    continue;
                }

                Material[] mats = mr.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material mat = mats[i];
                    if (mat == null)
                    {
                        continue;
                    }

                    if (baseMat == null)
                    {
                        baseMat = mat;
                    }

                    TintMaterial(mat, colorPreset.colorMain, 0.45f);
                }
            }

            Bounds localBounds = default;
            bool hasBounds = false;
            MeshFilter[] meshFilters = prefabClone.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in meshFilters)
            {
                if (mf == null || mf.sharedMesh == null)
                {
                    continue;
                }

                Bounds meshBounds = mf.sharedMesh.bounds;
                Vector3 c = meshBounds.center;
                Vector3 e = meshBounds.extents;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 cornerWorld = mf.transform.TransformPoint(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            Vector3 cornerLocal = prefabClone.transform.InverseTransformPoint(cornerWorld);
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(cornerLocal, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(cornerLocal);
                            }
                        }
                    }
                }
            }

            Vector3 localTop = hasBounds
                ? new Vector3(localBounds.center.x, localBounds.max.y, localBounds.center.z)
                : new Vector3(0f, 0.22f, 0f);

            GameObject topper = new GameObject("DinkCanisterTopper");
            topper.transform.SetParent(prefabClone.transform, false);
            topper.transform.localPosition = localTop + new Vector3(0f, 0.015f, 0f);

            Material shaftMat = CreateTintMaterial(baseMat, new Color(0.92f, 0.68f, 0.58f, 1f));
            Material tipMat = CreateTintMaterial(baseMat, colorPreset.colorMain);

            CreateTopperPrimitive(PrimitiveType.Sphere, "BallL", topper.transform, new Vector3(-0.022f, 0.018f, -0.01f), new Vector3(0.036f, 0.036f, 0.036f), shaftMat);
            CreateTopperPrimitive(PrimitiveType.Sphere, "BallR", topper.transform, new Vector3(0.022f, 0.018f, -0.01f), new Vector3(0.036f, 0.036f, 0.036f), shaftMat);
            CreateTopperPrimitive(PrimitiveType.Capsule, "Shaft", topper.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.042f, 0.055f, 0.042f), shaftMat);
            CreateTopperPrimitive(PrimitiveType.Sphere, "Tip", topper.transform, new Vector3(0f, 0.125f, 0f), new Vector3(0.048f, 0.048f, 0.048f), tipMat);
        }

        private static void CreateTopperPrimitive(
            PrimitiveType primitiveType,
            string name,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material)
        {
            GameObject obj = GameObject.CreatePrimitive(primitiveType);
            obj.name = name;
            Collider col = obj.GetComponent<Collider>();
            if (col != null)
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;

            MeshRenderer mr = obj.GetComponent<MeshRenderer>();
            if (mr != null && material != null)
            {
                mr.sharedMaterial = material;
            }
        }

        private static Material CreateTintMaterial(Material template, Color color)
        {
            Material mat = template != null
                ? new Material(template)
                : new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default"));
            ApplyColorToMaterial(mat, color);
            return mat;
        }

        private static void TintMaterial(Material mat, Color targetColor, float blend)
        {
            if (mat.HasProperty("_AlbedoColor"))
            {
                mat.SetColor("_AlbedoColor", Color.Lerp(mat.GetColor("_AlbedoColor"), targetColor, blend));
            }
            if (mat.HasProperty("_FresnelColor"))
            {
                mat.SetColor("_FresnelColor", Color.Lerp(mat.GetColor("_FresnelColor"), targetColor, blend));
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", Color.Lerp(mat.GetColor("_Color"), targetColor, blend));
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", Color.Lerp(mat.GetColor("_BaseColor"), targetColor, blend));
            }
        }

        private static void ApplyColorToMaterial(Material mat, Color color)
        {
            if (mat.HasProperty("_AlbedoColor"))
            {
                mat.SetColor("_AlbedoColor", color);
            }
            if (mat.HasProperty("_FresnelColor"))
            {
                mat.SetColor("_FresnelColor", Color.Lerp(color, Color.white, 0.25f));
            }
            if (mat.HasProperty("_Color"))
            {
                mat.SetColor("_Color", color);
            }
            if (mat.HasProperty("_BaseColor"))
            {
                mat.SetColor("_BaseColor", color);
            }
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", color * 0.15f);
            }
        }

        public static void AddLevelForLocalPlayer(PlayerAvatar player)
        {
            if (DinkUpgrade == null || player == null)
            {
                return;
            }

            int newLevel = DinkUpgrade.AddLevel(player, 1);

            if (DinkConfig.ShowUpgradeFocusText.Value)
            {
                int slowPct = Mathf.RoundToInt((1f - GetSpeedMultiplier(newLevel, false)) * 100f);
                SemiFunc.UIFocusText(
                    $"DINK LENGTH LV.{newLevel} (-{slowPct}% SPEED)",
                    new Color(1f, 0.55f, 0.7f, 1f),
                    Color.white,
                    2.5f
                );
            }
        }

        private static void OnUpgradeStart(PlayerAvatar player, int level)
        {
            RefreshPlayerVisual(player, level, animate: false);
        }

        private static void OnUpgradeApplied(PlayerAvatar player, int level)
        {
            RefreshPlayerVisual(player, level, animate: true);
        }

        private static void RefreshPlayerVisual(PlayerAvatar player, int level, bool animate)
        {
            if (player == null)
            {
                return;
            }

            for (int i = 0; i < PlayerDinkVisual.ActiveVisuals.Count; i++)
            {
                PlayerDinkVisual visual = PlayerDinkVisual.ActiveVisuals[i];
                if (visual != null && visual.Avatar == player)
                {
                    visual.SetLevel(level, animate);
                }
            }
        }

        public static void SyncDictionaryFromStatsManager()
        {
            StatsManager stats = StatsManager.instance;
            if (stats == null)
            {
                return;
            }

            if (!_initialized)
            {
                EnsureRegistered(stats);
            }

            if (DinkUpgrade == null || stats.dictionaryOfDictionaries == null)
            {
                return;
            }

            if (stats.dictionaryOfDictionaries.TryGetValue(StatsDictionaryKey, out Dictionary<string, int> syncedDict) &&
                syncedDict != null)
            {
                if (!ReferenceEquals(DinkUpgrade.PlayerDictionary, syncedDict))
                {
                    DinkUpgrade.PlayerDictionary = syncedDict;
                }
            }
            else if (DinkUpgrade.PlayerDictionary != null)
            {
                stats.dictionaryOfDictionaries[StatsDictionaryKey] = DinkUpgrade.PlayerDictionary;
            }
        }

        public static int GetDinkLevel(PlayerAvatar player)
        {
            if (player == null || string.IsNullOrEmpty(player.steamID))
            {
                return 0;
            }

            StatsManager stats = StatsManager.instance;
            if (stats != null && stats.dictionaryOfDictionaries != null && DinkUpgrade != null &&
                stats.dictionaryOfDictionaries.TryGetValue(StatsDictionaryKey, out Dictionary<string, int> syncedDict) &&
                syncedDict != null && !ReferenceEquals(DinkUpgrade.PlayerDictionary, syncedDict))
            {
                SyncDictionaryFromStatsManager();
            }

            if (DinkUpgrade != null)
            {
                return Mathf.Max(0, DinkUpgrade.GetLevel(player));
            }

            if (stats != null && stats.dictionaryOfDictionaries != null &&
                stats.dictionaryOfDictionaries.TryGetValue(StatsDictionaryKey, out Dictionary<string, int> dict) &&
                dict != null &&
                dict.TryGetValue(player.steamID, out int level))
            {
                return Mathf.Max(0, level);
            }

            return 0;
        }

        public static float GetSpeedMultiplier(int level, bool isCrouchingOrCrawling)
        {
            if (level <= 0)
            {
                return 1f;
            }

            float perLevel = Mathf.Clamp(DinkConfig.SlowdownPerUpgrade.Value, 0.01f, 0.5f);
            float mult = Mathf.Pow(1f - perLevel, level);

            if (isCrouchingOrCrawling)
            {
                mult *= Mathf.Clamp(DinkConfig.CrouchExtraDragMultiplier.Value, 0.5f, 1.0f);
            }

            return Mathf.Clamp(mult, DinkConfig.MinSpeedMultiplier.Value, 1f);
        }

        public static void RefreshAllPlayerVisuals()
        {
            for (int i = 0; i < PlayerDinkVisual.ActiveVisuals.Count; i++)
            {
                PlayerDinkVisual visual = PlayerDinkVisual.ActiveVisuals[i];
                if (visual != null)
                {
                    visual.SyncLevelFromStats(animate: false);
                }
            }
        }
    }
}
