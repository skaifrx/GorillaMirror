// GorillaMirror - Copyright (C) 2026 skaifrx (https://github.com/skaifrx/GorillaMirror) - Licensed under GPL-3.0

using System;
using BepInEx.Configuration;
using UnityEngine;

namespace StumpMirror
{
    /// <summary>
    /// BepInEx configuration for StumpMirror. Editing the .cfg while the game runs
    /// hot-reloads (BepInEx watches the file) and fires <see cref="OnConfigChanged"/>.
    /// </summary>
    public sealed class ModConfig
    {
        private const int CurrentConfigVersion = 4;

        public static readonly Vector3 DefaultPositionOffset = new Vector3(1.4495265f, 0f, 1.9596829f);
        public static readonly Vector3 DefaultRotationOffset = new Vector3(0f, 39.24881f, 0f);
        public const float DefaultScale = 0.542184f;

        public ConfigEntry<bool> Enabled { get; }
        public ConfigEntry<bool> EnableCollision { get; }
        public ConfigEntry<Vector3> PositionOffset { get; }
        public ConfigEntry<Vector3> RotationOffset { get; }
        public ConfigEntry<float> Scale { get; }
        public ConfigEntry<bool> SnapToFloor { get; }
        public ConfigEntry<int> MirrorResolution { get; }
        public ConfigEntry<float> RenderDistance { get; }
        public ConfigEntry<int> MirrorFpsCap { get; }
        public ConfigEntry<bool> DebugKeysEnabled { get; }
        public ConfigEntry<bool> DebugModeOnStart { get; }
        private ConfigEntry<int> ConfigVersion { get; }

        public event Action OnConfigChanged;

        public ModConfig(ConfigFile config)
        {
            Enabled = config.Bind("General", "Enabled", true,
                "Enable or disable the standing mirror inside the Stump.");

            EnableCollision = config.Bind("General", "EnableCollision", true,
                "Add solid BoxColliders to the mirror frame, glass, pillars, and feet so your hands and body cannot clip through.");

            DebugKeysEnabled = config.Bind("General", "DebugKeysEnabled", true,
                "Allow the in-game placement debug mode (press F8 to toggle). See README for keys.");

            DebugModeOnStart = config.Bind("General", "DebugModeOnStart", false,
                "Start with placement debug mode already ON (F8 toggles it at any time).");

            ConfigVersion = config.Bind("General", "ConfigVersion", CurrentConfigVersion,
                "Internal. Used to migrate old placement/scale defaults. Do not edit.");

            PositionOffset = config.Bind("Placement", "PositionOffset", DefaultPositionOffset,
                "Local position offset (meters) relative to the default spot next to the wardrobe.");

            RotationOffset = config.Bind("Placement", "RotationOffset", DefaultRotationOffset,
                "Euler rotation offset (degrees) relative to the default facing direction.");

            Scale = config.Bind("Placement", "Scale", DefaultScale,
                new ConfigDescription("Uniform scale multiplier for the mirror.",
                    new AcceptableValueRange<float>(0.2f, 2.5f)));

            SnapToFloor = config.Bind("Placement", "SnapToFloor", true,
                "Raycast down onto the Stump floor so the feet rest flush. With this on, PositionOffset.y is a lift above the floor.");

            MirrorResolution = config.Bind("Performance", "MirrorResolution", 1024,
                new ConfigDescription("Vertical resolution (px) of the mirror RenderTexture.",
                    new AcceptableValueRange<int>(256, 2048)));

            RenderDistance = config.Bind("Performance", "RenderDistance", 15.0f,
                new ConfigDescription("Reflection camera only renders within this distance (meters).",
                    new AcceptableValueRange<float>(2.0f, 50.0f)));

            MirrorFpsCap = config.Bind("Performance", "MirrorFpsCap", 0,
                new ConfigDescription("Optional reflection framerate cap (0 = every frame).",
                    new AcceptableValueRange<int>(0, 144)));

            int version = ConfigVersion.Value;
            if (version < 2)
            {
                // v1: old defaults were far too large / wrong spot.
                Scale.Value = DefaultScale;
                PositionOffset.Value = DefaultPositionOffset;
                RotationOffset.Value = DefaultRotationOffset;
            }
            else
            {
                if (version < 3)
                {
                    // v2 -> v3: mirror was slightly too large; shrink by 18%, keep placement.
                    Scale.Value = Mathf.Max(0.2f, Scale.Value * 0.82f);
                }

                if (version < CurrentConfigVersion)
                {
                    // v3 -> v4: slight 1.14x scale bump while keeping feet flush on the floor (root y = 0).
                    Scale.Value = Mathf.Min(2.5f, Scale.Value * 1.14f);
                }
            }

            if (version < CurrentConfigVersion)
            {
                ConfigVersion.Value = CurrentConfigVersion;
                config.Save();
            }

            config.SettingChanged += (s, e) => OnConfigChanged?.Invoke();
        }

        public int GetClampedResolution() => Mathf.Clamp(MirrorResolution.Value, 256, 2048);

        public float GetClampedScale() => Mathf.Clamp(Scale.Value, 0.2f, 2.5f);
    }
}
