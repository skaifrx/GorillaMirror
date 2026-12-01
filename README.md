<div align="center">
  <img src="banner.png" alt="GorillaMirror Banner" width="750" />
  <br /><br />
  <a href="https://github.com/skaifrx/GorillaMirror/releases/latest">
    <img src="https://img.shields.io/github/v/release/skaifrx/GorillaMirror?label=Version&color=red&style=flat-square" alt="Version" />
  </a>
  <a href="https://github.com/skaifrx/GorillaMirror/releases">
    <img src="https://img.shields.io/github/downloads/skaifrx/GorillaMirror/total?label=Downloads&color=brightgreen&style=flat-square" alt="Downloads" />
  </a>
  <a href="https://github.com/skaifrx/GorillaMirror/blob/main/LICENSE">
    <img src="https://img.shields.io/github/license/skaifrx/GorillaMirror?label=License&color=yellow&style=flat-square" alt="License" />
  </a>
</div>

<br />

# GorillaMirror

A purely client-side, VR-safe cosmetic mod for **Gorilla Tag (PCVR)** that spawns a placeable dark-wood standing mirror inside the Stump next to the wardrobe kiosk, with solid collision and true off-axis planar reflection.

## Features

- **True Off-Axis Planar Reflection**: Uses 4-corner asymmetric frustum projection (`Matrix4x4.Frustum`) hooked into URP's `RenderPipelineManager.beginCameraRendering` with `StereoTargetEyeMask.None` and `allowXRRendering = false`—working cleanly in both VR First-Person and WalkSim Third-Person without stretching or 1-frame tracking lag.
- **Dark-Wood Gorilla Tag Aesthetic**: Procedural 32×32 `FilterMode.Point` dark-wood plank texture with metric UVs on URP Unlit materials.
- **Solid Collision & Surface Sounds**: Includes `BoxCollider`s on the frame/glass panel, side pillars, and wooden feet on Layer `0` (`Default`) with `GorillaSurfaceOverride` wood tap sounds (toggleable via `EnableCollision`).
- **Performance Culling**: Automatically skips rendering when you leave the Stump, walk past `RenderDistance`, or stand behind the mirror.

## Installation

1. Make sure **BepInEx 5** is installed in your Gorilla Tag directory.
2. Download `GorillaMirror.dll` from [Releases](https://github.com/skaifrx/GorillaMirror/releases/latest).
3. Place `GorillaMirror.dll` into:
   ```text
   <Gorilla Tag>\BepInEx\plugins\GorillaMirror\GorillaMirror.dll
   ```
4. Launch Gorilla Tag. The config file will be generated at `BepInEx\config\com.skaifrx.gorillamirror.cfg`.

## In-Game Positioning & Debug Controls

When `DebugKeysEnabled` is `true` (default), you can reposition and scale the mirror live inside the Stump (press **F8** to toggle debug mode on/off):

| Key | Action |
| --- | --- |
| **F8** | Toggle placement debug mode ON / OFF |
| **Arrow Keys** | Move mirror horizontally relative to where you are looking |
| **PageUp / PageDown** | Raise or lower mirror height |
| **Q / E** | Rotate mirror yaw |
| **+ / -** (or Numpad `+` / `-`) | Scale mirror up or down |
| **Left Shift** (hold) | Fine-tuning mode (4× slower) |
| **F7** | Place the mirror 1.3 m directly in front of you, facing you |
| **P** or **F9** | Print current `PositionOffset`, `RotationOffset`, and `Scale` to the BepInEx console |

Changes are automatically saved to `BepInEx\config\com.skaifrx.gorillamirror.cfg` ~1 second after you stop nudging.

## Configuration (`com.skaifrx.gorillamirror.cfg`)

| Section | Key | Default | Description |
| --- | --- | --- | --- |
| `General` | `Enabled` | `true` | Enable or disable the Stump mirror. |
| `General` | `EnableCollision` | `true` | Enable solid `BoxCollider`s on the frame, pillars, and feet. |
| `General` | `DebugKeysEnabled` | `true` | Enable in-game debug positioning keys. |
| `General` | `DebugModeOnStart` | `false` | Start with debug mode already ON (`F8` toggles it at any time). |
| `Placement` | `PositionOffset` | `(1.4495, 0, 1.9597)` | Local position offset (meters) relative to the wardrobe anchor. |
| `Placement` | `RotationOffset` | `(0, 39.2488, 0)` | Euler rotation offset (degrees). |
| `Placement` | `Scale` | `0.542184` | Uniform scale multiplier (`0.2`–`2.5`). |
| `Placement` | `SnapToFloor` | `true` | Raycasts down onto the Stump floor so the feet sit flush. |
| `Performance` | `MirrorResolution` | `1024` | Vertical `RenderTexture` resolution in pixels (`256`–`2048`). |
| `Performance` | `RenderDistance` | `15.0` | Maximum reflection render distance in meters (`2`–`50`). |
| `Performance` | `MirrorFpsCap` | `0` | Optional reflection FPS cap (`0` = every frame). |

## Building from Source

1. Update `GamePath` in `Directory.Build.props` to point to your Gorilla Tag installation folder.
2. Run:
   ```powershell
   dotnet build -c Release
   ```

## License

Copyright (C) 2026 **skaifrx** — Licensed under the **GNU General Public License v3.0 (GPL-3.0)**.
