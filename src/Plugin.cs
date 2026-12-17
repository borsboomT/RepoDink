using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace RepoDink
{
    [BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    [BepInDependency(REPOLib.MyPluginInfo.PLUGIN_GUID, BepInDependency.DependencyFlags.HardDependency)]
    public class DinkPlugin : BaseUnityPlugin
    {
        internal static DinkPlugin Instance { get; private set; }
        internal static ManualLogSource Log { get; private set; }

        private Harmony _harmony;

        private void Awake()
        {
            Instance = this;
            Log = Logger;

            DinkConfig.Bind(Config);
            DinkCosmeticSync.Initialize();
            DinkSpewSync.Initialize();

            GameObject uiHost = new GameObject("RepoDinkUIHost");
            uiHost.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(uiHost);
            uiHost.AddComponent<DinkCustomizerUI>();

            _harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
            _harmony.PatchAll();

            Log.LogInfo($"{MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION} initialized.");
        }
    }
}
