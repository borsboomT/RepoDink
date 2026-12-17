using BepInEx.Configuration;
using UnityEngine;

namespace RepoDink
{
    public enum DinkColorMode
    {
        FleshTone,
        MatchPlayerColor,
        CustomColor
    }

    public static class DinkConfig
    {
        // Shop & Upgrade
        public static ConfigEntry<string> UpgradeDisplayName { get; private set; }
        public static ConfigEntry<float> PriceMultiplierRelativeToVanilla { get; private set; }
        public static ConfigEntry<int> GuaranteedShopCount { get; private set; }
        public static ConfigEntry<bool> ShowUpgradeFocusText { get; private set; }

        // Movement Slowdown
        public static ConfigEntry<float> SlowdownPerUpgrade { get; private set; }
        public static ConfigEntry<float> MinSpeedMultiplier { get; private set; }
        public static ConfigEntry<float> CrouchExtraDragMultiplier { get; private set; }

        // Visuals & Physics
        public static ConfigEntry<float> BaseLength { get; private set; }
        public static ConfigEntry<float> LengthPerUpgrade { get; private set; }
        public static ConfigEntry<float> MaxVisualLength { get; private set; }
        public static ConfigEntry<float> BaseRadius { get; private set; }
        public static ConfigEntry<float> RadiusPerUpgrade { get; private set; }
        public static ConfigEntry<DinkColorMode> ColorMode { get; private set; }
        public static ConfigEntry<string> CustomShaftColorHex { get; private set; }
        public static ConfigEntry<string> CustomTipColorHex { get; private set; }
        public static ConfigEntry<bool> VisibleInFirstPerson { get; private set; }
        public static ConfigEntry<float> SelfOpacity { get; private set; }
        public static ConfigEntry<bool> ShowOnMenuAvatar { get; private set; }
        public static ConfigEntry<bool> EnableDragDust { get; private set; }
        public static ConfigEntry<float> AnchorOffsetX { get; private set; }
        public static ConfigEntry<float> AnchorOffsetY { get; private set; }
        public static ConfigEntry<float> AnchorOffsetZ { get; private set; }

        // Customizer UI
        public static ConfigEntry<KeyCode> CustomizerHotkey { get; private set; }
        public static ConfigEntry<bool> AutoTintTip { get; private set; }

        // Spew
        public static ConfigEntry<bool> SpewEnabled { get; private set; }
        public static ConfigEntry<float> SpewBaseMinInterval { get; private set; }
        public static ConfigEntry<float> SpewBaseMaxInterval { get; private set; }
        public static ConfigEntry<float> SpewIntervalMultiplierPerUpgrade { get; private set; }
        public static ConfigEntry<float> SpewMinIntervalFloor { get; private set; }
        public static ConfigEntry<float> SpewDuration { get; private set; }
        public static ConfigEntry<float> SpewRange { get; private set; }
        public static ConfigEntry<int> SpewDamage { get; private set; }
        public static ConfigEntry<float> SpewDamageCooldown { get; private set; }
        public static ConfigEntry<bool> SpewHurtsSelf { get; private set; }

        public static void Bind(ConfigFile config)
        {
            // Shop & Upgrade
            UpgradeDisplayName = config.Bind(
                "Shop & Upgrade",
                "UpgradeDisplayName",
                "Dink Length Upgrade",
                "Display name of the upgrade in the shop and UI."
            );

            PriceMultiplierRelativeToVanilla = config.Bind(
                "Shop & Upgrade",
                "PriceMultiplierRelativeToVanilla",
                0.5f,
                new ConfigDescription(
                    "Price scale relative to the cloned vanilla upgrade item's Value.valueMin / valueMax.",
                    new AcceptableValueRange<float>(0.05f, 5.0f)
                )
            );

            GuaranteedShopCount = config.Bind(
                "Shop & Upgrade",
                "GuaranteedShopCount",
                1,
                new ConfigDescription(
                    "How many Dink Length Upgrades are guaranteed to appear in every shop visit.",
                    new AcceptableValueRange<int>(1, 4)
                )
            );

            ShowUpgradeFocusText = config.Bind(
                "Shop & Upgrade",
                "ShowUpgradeFocusText",
                true,
                "Show HUD focus text when you activate the upgrade."
            );

            // Movement Slowdown
            SlowdownPerUpgrade = config.Bind(
                "Movement Slowdown",
                "SlowdownPerUpgrade",
                0.15f,
                new ConfigDescription(
                    "Multiplicative slowdown per upgrade level: Pow(1 - SlowdownPerUpgrade, level).",
                    new AcceptableValueRange<float>(0.01f, 0.5f)
                )
            );

            MinSpeedMultiplier = config.Bind(
                "Movement Slowdown",
                "MinSpeedMultiplier",
                0.15f,
                new ConfigDescription(
                    "Floor on speed multiplier so players never completely freeze.",
                    new AcceptableValueRange<float>(0.05f, 0.9f)
                )
            );

            CrouchExtraDragMultiplier = config.Bind(
                "Movement Slowdown",
                "CrouchExtraDragMultiplier",
                0.90f,
                new ConfigDescription(
                    "Additional slowdown multiplier when crouching or crawling with level > 0.",
                    new AcceptableValueRange<float>(0.5f, 1.0f)
                )
            );

            // Visuals & Physics
            BaseLength = config.Bind(
                "Visuals & Physics",
                "BaseLength",
                0.22f,
                new ConfigDescription(
                    "Base length in meters at 0 upgrades (short enough not to drag yet).",
                    new AcceptableValueRange<float>(0.08f, 1.0f)
                )
            );

            LengthPerUpgrade = config.Bind(
                "Visuals & Physics",
                "LengthPerUpgrade",
                0.38f,
                new ConfigDescription(
                    "Extra length in meters added per upgrade.",
                    new AcceptableValueRange<float>(0.05f, 2.0f)
                )
            );

            MaxVisualLength = config.Bind(
                "Visuals & Physics",
                "MaxVisualLength",
                8.0f,
                new ConfigDescription(
                    "Upper cap on visual chain length in meters.",
                    new AcceptableValueRange<float>(1.0f, 25.0f)
                )
            );

            BaseRadius = config.Bind(
                "Visuals & Physics",
                "BaseRadius",
                0.042f,
                new ConfigDescription(
                    "Base shaft radius in meters.",
                    new AcceptableValueRange<float>(0.015f, 0.15f)
                )
            );

            RadiusPerUpgrade = config.Bind(
                "Visuals & Physics",
                "RadiusPerUpgrade",
                0.008f,
                new ConfigDescription(
                    "Extra girth added per upgrade (capped at BaseRadius * 3).",
                    new AcceptableValueRange<float>(0.0f, 0.05f)
                )
            );

            ColorMode = config.Bind(
                "Visuals & Physics",
                "ColorMode",
                DinkColorMode.FleshTone,
                "Color mode used for the shaft and tip."
            );

            CustomShaftColorHex = config.Bind(
                "Visuals & Physics",
                "CustomShaftColorHex",
                "#E8B298",
                "Hex color for the shaft when ColorMode is CustomColor (or fallback)."
            );

            CustomTipColorHex = config.Bind(
                "Visuals & Physics",
                "CustomTipColorHex",
                "#D98888",
                "Hex color for the tip when ColorMode is CustomColor (or fallback)."
            );

            VisibleInFirstPerson = config.Bind(
                "Visuals & Physics",
                "VisibleInFirstPerson",
                true,
                "Whether the local player can see their own dink when looking down."
            );

            SelfOpacity = config.Bind(
                "Visuals & Physics",
                "SelfOpacity",
                1.0f,
                new ConfigDescription(
                    "Opacity of your own dink from your POV (0.0 = invisible to you, 1.0 = fully visible). Other players always see it at 100%.",
                    new AcceptableValueRange<float>(0.0f, 1.0f)
                )
            );

            ShowOnMenuAvatar = config.Bind(
                "Visuals & Physics",
                "ShowOnMenuAvatar",
                true,
                "Whether to show the base dink on the main menu avatar preview."
            );

            EnableDragDust = config.Bind(
                "Visuals & Physics",
                "EnableDragDust",
                true,
                "Emit subtle dust puffs when dragging along the floor while moving."
            );

            AnchorOffsetX = config.Bind(
                "Visuals & Physics",
                "AnchorOffsetX",
                0.0f,
                new ConfigDescription(
                    "Fine-tune horizontal (left/right) anchor offset in meters.",
                    new AcceptableValueRange<float>(-0.5f, 0.5f)
                )
            );

            AnchorOffsetY = config.Bind(
                "Visuals & Physics",
                "AnchorOffsetY",
                0.0f,
                new ConfigDescription(
                    "Fine-tune vertical anchor offset in meters.",
                    new AcceptableValueRange<float>(-0.5f, 0.5f)
                )
            );

            AnchorOffsetZ = config.Bind(
                "Visuals & Physics",
                "AnchorOffsetZ",
                0.0f,
                new ConfigDescription(
                    "Fine-tune forward anchor offset in meters.",
                    new AcceptableValueRange<float>(-0.5f, 0.5f)
                )
            );

            // Customizer UI
            CustomizerHotkey = config.Bind(
                "Customizer UI",
                "CustomizerHotkey",
                KeyCode.F7,
                "Hotkey to toggle the live Dink Customizer window."
            );

            AutoTintTip = config.Bind(
                "Customizer UI",
                "AutoTintTip",
                true,
                "Automatically derive a complementary tip color when choosing a custom shaft color."
            );

            // Spew
            SpewEnabled = config.Bind(
                "Spew",
                "SpewEnabled",
                true,
                "Whether players' dinks randomly trigger uncontrollable white Spewer bursts from the tip."
            );

            SpewBaseMinInterval = config.Bind(
                "Spew",
                "SpewBaseMinInterval",
                35f,
                new ConfigDescription(
                    "Minimum base seconds between random spew bursts at level 0.",
                    new AcceptableValueRange<float>(2f, 300f)
                )
            );

            SpewBaseMaxInterval = config.Bind(
                "Spew",
                "SpewBaseMaxInterval",
                75f,
                new ConfigDescription(
                    "Maximum base seconds between random spew bursts at level 0.",
                    new AcceptableValueRange<float>(3f, 600f)
                )
            );

            SpewIntervalMultiplierPerUpgrade = config.Bind(
                "Spew",
                "SpewIntervalMultiplierPerUpgrade",
                0.78f,
                new ConfigDescription(
                    "Multiplier applied to the spew interval per upgrade level (lower = more frequent with upgrades).",
                    new AcceptableValueRange<float>(0.4f, 1f)
                )
            );

            SpewMinIntervalFloor = config.Bind(
                "Spew",
                "SpewMinIntervalFloor",
                4f,
                new ConfigDescription(
                    "Hard minimum seconds between random spew bursts regardless of upgrade count.",
                    new AcceptableValueRange<float>(1f, 60f)
                )
            );

            SpewDuration = config.Bind(
                "Spew",
                "SpewDuration",
                2.0f,
                new ConfigDescription(
                    "Duration in seconds of each uncontrollable spew burst.",
                    new AcceptableValueRange<float>(0.5f, 8f)
                )
            );

            SpewRange = config.Bind(
                "Spew",
                "SpewRange",
                4.5f,
                new ConfigDescription(
                    "Effective hit distance in meters along the white spew arc.",
                    new AcceptableValueRange<float>(1f, 12f)
                )
            );

            SpewDamage = config.Bind(
                "Spew",
                "SpewDamage",
                8,
                new ConfigDescription(
                    "Damage dealt per hit tick to players caught in the spew.",
                    new AcceptableValueRange<int>(1, 100)
                )
            );

            SpewDamageCooldown = config.Bind(
                "Spew",
                "SpewDamageCooldown",
                0.45f,
                new ConfigDescription(
                    "Minimum seconds between spew damage ticks on the same victim.",
                    new AcceptableValueRange<float>(0.1f, 3f)
                )
            );

            SpewHurtsSelf = config.Bind(
                "Spew",
                "SpewHurtsSelf",
                false,
                "Whether a player's own spew burst can also hurt themselves."
            );
        }
    }
}
