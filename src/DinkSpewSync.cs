using System;
using ExitGames.Client.Photon;
using Photon.Realtime;
using REPOLib.Modules;

namespace RepoDink
{
    public static class DinkSpewSync
    {
        private static NetworkedEvent _spewEvent;

        public static void Initialize()
        {
            if (_spewEvent != null)
            {
                return;
            }

            _spewEvent = new NetworkedEvent("RepoDink_SpewEvent", OnSpewEvent);
        }

        public static void BroadcastSpew(string steamId, float duration)
        {
            if (_spewEvent == null || string.IsNullOrEmpty(steamId) || !SemiFunc.IsMultiplayer())
            {
                return;
            }

            Hashtable payload = new Hashtable
            {
                { "Id", steamId },
                { "Dur", duration }
            };

            _spewEvent.RaiseEvent(payload, NetworkingEvents.RaiseOthers, SendOptions.SendReliable);
        }

        private static void OnSpewEvent(EventData eventData)
        {
            if (eventData == null || eventData.CustomData is not Hashtable table)
            {
                return;
            }

            if (!table.ContainsKey("Id") || table["Id"] is not string steamId || string.IsNullOrEmpty(steamId))
            {
                return;
            }

            float duration = DinkConfig.SpewDuration != null ? DinkConfig.SpewDuration.Value : 2.0f;
            if (table.ContainsKey("Dur") && table["Dur"] != null)
            {
                duration = Convert.ToSingle(table["Dur"]);
            }

            for (int i = PlayerDinkVisual.ActiveVisuals.Count - 1; i >= 0; i--)
            {
                PlayerDinkVisual visual = PlayerDinkVisual.ActiveVisuals[i];
                if (visual == null || visual.Avatar == null || visual.IsMenuAvatar)
                {
                    continue;
                }

                if (string.Equals(visual.Avatar.steamID, steamId, StringComparison.Ordinal))
                {
                    visual.StartSpewFromNetwork(duration);
                    break;
                }
            }
        }
    }
}
