using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using REPOLib.Modules;
using UnityEngine;

namespace RepoDink
{
    public struct PlayerDinkCosmeticData
    {
        public DinkColorMode ColorMode;
        public string ShaftColorHex;
        public string TipColorHex;
        public float OffsetX;
        public float OffsetY;
        public float OffsetZ;

        public static PlayerDinkCosmeticData Default => new PlayerDinkCosmeticData
        {
            ColorMode = DinkColorMode.FleshTone,
            ShaftColorHex = "#E8B298",
            TipColorHex = "#D98888",
            OffsetX = 0f,
            OffsetY = 0f,
            OffsetZ = 0f
        };
    }

    public static class DinkCosmeticSync
    {
        private static readonly Dictionary<string, PlayerDinkCosmeticData> _remoteSettings =
            new Dictionary<string, PlayerDinkCosmeticData>();

        private static NetworkedEvent _cosmeticEvent;
        private static float _lastBroadcastTime;
        private static bool _dirtyBroadcast;

        public static void Initialize()
        {
            if (_cosmeticEvent != null)
            {
                return;
            }

            _cosmeticEvent = new NetworkedEvent("RepoDink_CosmeticSync", OnCosmeticEvent);
        }

        public static PlayerDinkCosmeticData GetLocalSettings()
        {
            return new PlayerDinkCosmeticData
            {
                ColorMode = DinkConfig.ColorMode.Value,
                ShaftColorHex = DinkConfig.CustomShaftColorHex.Value,
                TipColorHex = DinkConfig.CustomTipColorHex.Value,
                OffsetX = DinkConfig.AnchorOffsetX.Value,
                OffsetY = DinkConfig.AnchorOffsetY.Value,
                OffsetZ = DinkConfig.AnchorOffsetZ.Value
            };
        }

        public static PlayerDinkCosmeticData GetSettingsForPlayer(PlayerAvatar avatar, bool isMenuAvatar)
        {
            if (isMenuAvatar || (avatar != null && avatar.isLocal))
            {
                return GetLocalSettings();
            }

            if (avatar != null &&
                !string.IsNullOrEmpty(avatar.steamID) &&
                _remoteSettings.TryGetValue(avatar.steamID, out PlayerDinkCosmeticData data))
            {
                return data;
            }

            return PlayerDinkCosmeticData.Default;
        }

        public static void MarkLocalDirty()
        {
            _dirtyBroadcast = true;
        }

        public static void Tick()
        {
            if (_dirtyBroadcast && Time.unscaledTime - _lastBroadcastTime >= 0.12f)
            {
                BroadcastLocalSettings(requestOthers: false);
            }
        }

        public static void BroadcastLocalSettings(bool requestOthers)
        {
            _dirtyBroadcast = false;
            _lastBroadcastTime = Time.unscaledTime;

            if (_cosmeticEvent == null)
            {
                return;
            }

            PlayerAvatar local = SemiFunc.PlayerAvatarLocal();
            if (local == null || string.IsNullOrEmpty(local.steamID))
            {
                if (requestOthers && SemiFunc.IsMultiplayer())
                {
                    Hashtable reqOnly = new Hashtable
                    {
                        { "Req", true }
                    };
                    _cosmeticEvent.RaiseEvent(reqOnly, NetworkingEvents.RaiseOthers, SendOptions.SendReliable);
                }
                return;
            }

            PlayerDinkCosmeticData localData = GetLocalSettings();
            _remoteSettings[local.steamID] = localData;

            if (!SemiFunc.IsMultiplayer())
            {
                return;
            }

            Hashtable table = new Hashtable
            {
                { "Id", local.steamID },
                { "Mode", (int)localData.ColorMode },
                { "Shaft", localData.ShaftColorHex ?? "#E8B298" },
                { "Tip", localData.TipColorHex ?? "#D98888" },
                { "OX", localData.OffsetX },
                { "OY", localData.OffsetY },
                { "OZ", localData.OffsetZ },
                { "Req", requestOthers }
            };

            _cosmeticEvent.RaiseEvent(table, NetworkingEvents.RaiseOthers, SendOptions.SendReliable);
        }

        private static void OnCosmeticEvent(EventData eventData)
        {
            if (eventData == null || eventData.CustomData is not Hashtable table)
            {
                return;
            }

            if (table.ContainsKey("Id") && table["Id"] is string steamId && !string.IsNullOrEmpty(steamId))
            {
                PlayerDinkCosmeticData data = PlayerDinkCosmeticData.Default;

                if (table.ContainsKey("Mode") && table["Mode"] != null)
                {
                    int modeInt = Convert.ToInt32(table["Mode"]);
                    if (Enum.IsDefined(typeof(DinkColorMode), modeInt))
                    {
                        data.ColorMode = (DinkColorMode)modeInt;
                    }
                }

                if (table.ContainsKey("Shaft") && table["Shaft"] is string shaft && !string.IsNullOrEmpty(shaft))
                {
                    data.ShaftColorHex = shaft;
                }

                if (table.ContainsKey("Tip") && table["Tip"] is string tip && !string.IsNullOrEmpty(tip))
                {
                    data.TipColorHex = tip;
                }

                if (table.ContainsKey("OX") && table["OX"] != null)
                {
                    data.OffsetX = Convert.ToSingle(table["OX"]);
                }

                if (table.ContainsKey("OY") && table["OY"] != null)
                {
                    data.OffsetY = Convert.ToSingle(table["OY"]);
                }

                if (table.ContainsKey("OZ") && table["OZ"] != null)
                {
                    data.OffsetZ = Convert.ToSingle(table["OZ"]);
                }

                _remoteSettings[steamId] = data;

                for (int i = 0; i < PlayerDinkVisual.ActiveVisuals.Count; i++)
                {
                    PlayerDinkVisual visual = PlayerDinkVisual.ActiveVisuals[i];
                    if (visual != null && visual.Avatar != null && visual.Avatar.steamID == steamId)
                    {
                        visual.ForceRefreshCosmetics();
                    }
                }
            }

            if (table.ContainsKey("Req") && table["Req"] is bool req && req)
            {
                BroadcastLocalSettings(requestOthers: false);
            }
        }
    }
}
