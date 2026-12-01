// GorillaMirror - Copyright (C) 2026 skaifrx (https://github.com/skaifrx/GorillaMirror) - Licensed under GPL-3.0

using System.Collections;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace StumpMirror
{
    /// <summary>
    /// Purely client-side cosmetic mod: spawns a functional, VR-safe standing mirror in the Stump
    /// next to the wardrobe kiosk. No networking, no Harmony patches, no colliders.
    /// </summary>
    [BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        private static readonly string[] TreeRoomPaths =
        {
            "Environment Objects/LocalObjects_Prefab/TreeRoom",
            "LocalObjects_Prefab/TreeRoom",
            "TreeRoom"
        };

        private static readonly string[] WardrobeCandidateNames =
        {
            "TreeRoomInteractables/GorillaWardrobe",
            "TreeRoomInteractables/Wardrobe",
            "Wardrobe",
            "GorillaWardrobe",
            "TreeRoomInteractables/GorillaComputerObject"
        };

        // Default spot: right side of the wardrobe kiosk, toward the wall/ramp entrance, angled at the wardrobe.
        // Best-guess starting point; use debug mode (F8) to nail it exactly, then paste the logged values into the .cfg.
        private static readonly Vector3 DefaultWardrobeLocalPos = new Vector3(2.3f, 0.0f, 0.5f);
        private static readonly Vector3 DefaultWardrobeLocalEuler = new Vector3(0.0f, -125.0f, 0.0f);

        private static readonly Vector3 FallbackTreeRoomLocalPos = new Vector3(-66.4f, 11.4f, -82.1f);
        private static readonly Vector3 FallbackTreeRoomLocalEuler = new Vector3(0.0f, 35.0f, 0.0f);

        // Debug-mode speeds (per second). Hold Left Shift for 4x slower fine-tuning.
        private const float MoveSpeed = 0.6f;
        private const float RotateSpeed = 60f;
        private const float ScaleSpeed = 0.25f;
        private const float FineFactor = 0.25f;
        private const float AutoSaveDelay = 1.0f;

        private ModConfig _config;
        private GameObject _mirrorRoot;
        private MirrorController _mirrorController;
        private Transform _treeRoomTransform;
        private Transform _anchorTransform;
        private bool _anchoredToWardrobe;
        private Coroutine _initCoroutine;

        private bool _debugMode;
        private bool _debugDirty;
        private float _lastNudgeTime;
        private int _floorRayMask = -1;

        private void Awake()
        {
            Log = Logger;

            // Avoid a disk write per setting change while nudging; we save manually (debounced).
            Config.SaveOnConfigSet = false;
            _config = new ModConfig(Config);
            _config.OnConfigChanged += ApplyConfigToMirror;
            Config.Save();

            _debugMode = _config.DebugModeOnStart.Value;

            Logger.LogInfo($"{PluginInfo.Name} v{PluginInfo.Version} loaded.");
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;

            if (_mirrorRoot != null)
            {
                _mirrorRoot.SetActive(_config.Enabled.Value);
            }
            else if (_initCoroutine == null)
            {
                _initCoroutine = StartCoroutine(WaitForStumpAndSpawn());
            }
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;

            if (_initCoroutine != null)
            {
                StopCoroutine(_initCoroutine);
                _initCoroutine = null;
            }

            if (_mirrorRoot != null)
            {
                _mirrorRoot.SetActive(false);
            }
        }

        private void OnDestroy()
        {
            if (_config != null)
            {
                _config.OnConfigChanged -= ApplyConfigToMirror;
            }

            DestroyMirror();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (_mirrorRoot == null && isActiveAndEnabled && _initCoroutine == null)
            {
                _initCoroutine = StartCoroutine(WaitForStumpAndSpawn());
            }
        }

        // ------------------------------------------------------------------ spawn

        private IEnumerator WaitForStumpAndSpawn()
        {
            while (GorillaTagger.Instance == null || (_treeRoomTransform = FindTreeRoom()) == null)
            {
                yield return new WaitForSeconds(0.5f);
            }

            SpawnOrRebuildMirror();
            _initCoroutine = null;
        }

        private void SpawnOrRebuildMirror()
        {
            DestroyMirror();

            if (_treeRoomTransform == null)
            {
                Logger.LogWarning("TreeRoom transform not found; skipping mirror spawn.");
                return;
            }

            _anchorTransform = FindWardrobeAnchor(_treeRoomTransform, out _anchoredToWardrobe);

            _mirrorRoot = MirrorBuilder.BuildStandingMirror(_treeRoomTransform, _config, out MirrorController controller, Logger);
            _mirrorController = controller;

            ApplyPlacement();
            ApplyConfigToMirror();

            Logger.LogInfo(_anchoredToWardrobe
                ? $"Anchored to wardrobe object '{GetPath(_anchorTransform)}' at world {_anchorTransform.position}."
                : "Wardrobe object not found; using TreeRoom fallback coordinates. Use debug mode (F8 > F7) to place it.");
            Logger.LogInfo("Debug mode: F8 toggle | Arrows move | PgUp/PgDn height | Q/E rotate | +/- scale | F7 place in front of me | P (or F9) print coordinates | Shift = fine.");
        }

        // ------------------------------------------------------------------ placement

        private void GetPlacementFrame(out Transform frame, out Vector3 defaultLocalPos, out Quaternion defaultWorldRot)
        {
            if (_anchoredToWardrobe && _anchorTransform != null)
            {
                frame = _anchorTransform;
                defaultLocalPos = DefaultWardrobeLocalPos;
                defaultWorldRot = frame.rotation * Quaternion.Euler(DefaultWardrobeLocalEuler);
            }
            else
            {
                frame = _treeRoomTransform;
                defaultLocalPos = FallbackTreeRoomLocalPos;
                defaultWorldRot = frame.rotation * Quaternion.Euler(FallbackTreeRoomLocalEuler);
            }
        }

        private void ApplyPlacement()
        {
            if (_mirrorRoot == null || _treeRoomTransform == null)
            {
                return;
            }

            GetPlacementFrame(out Transform frame, out Vector3 defLocal, out Quaternion defRot);
            if (frame == null)
            {
                return;
            }

            Vector3 offset = _config.PositionOffset.Value;
            Vector3 worldPos = frame.TransformPoint(defLocal + offset);
            Quaternion worldRot = defRot * Quaternion.Euler(_config.RotationOffset.Value);

            if (_config.SnapToFloor.Value)
            {
                _mirrorController?.SetCollidersEnabled(false);
                worldPos = SnapToFloor(worldPos, offset.y);
                _mirrorController?.SetCollidersEnabled(_config.EnableCollision.Value);
            }

            Transform tf = _mirrorRoot.transform;
            tf.position = worldPos;
            tf.rotation = worldRot;
            tf.localScale = Vector3.one * _config.GetClampedScale();
        }

        private void ApplyConfigToMirror()
        {
            if (_mirrorRoot == null)
            {
                return;
            }

            _mirrorRoot.SetActive(_config.Enabled.Value);
            ApplyPlacement();

            if (_mirrorController != null)
            {
                _mirrorController.ApplyConfig(_config);
            }
        }

        private void DestroyMirror()
        {
            if (_mirrorRoot != null)
            {
                Destroy(_mirrorRoot);
                _mirrorRoot = null;
                _mirrorController = null;
            }
        }

        // ------------------------------------------------------------------ debug mode

        private void Update()
        {
            if (_config == null || !_config.DebugKeysEnabled.Value || _mirrorRoot == null)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.f8Key.wasPressedThisFrame)
            {
                _debugMode = !_debugMode;
                Logger.LogInfo(_debugMode ? "Mirror debug mode ON" : "Mirror debug mode OFF");
                if (!_debugMode)
                {
                    FlushDebugChanges();
                }
            }

            if (!_debugMode)
            {
                return;
            }

            if (kb.pKey.wasPressedThisFrame || kb.f9Key.wasPressedThisFrame)
            {
                LogFinalCoordinates();
            }

            if (kb.f7Key.wasPressedThisFrame)
            {
                PlaceInFrontOfPlayer();
            }

            float dt = Time.unscaledDeltaTime;
            float fine = kb.leftShiftKey.isPressed ? FineFactor : 1f;
            bool changed = false;

            // Movement is relative to where you are looking (flattened), expressed back in the anchor's local space.
            Transform head = GetHead();
            if (head != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
                Vector3 right = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized;
                Vector3 world = Vector3.zero;

                if (kb.upArrowKey.isPressed) world += fwd;
                if (kb.downArrowKey.isPressed) world -= fwd;
                if (kb.rightArrowKey.isPressed) world += right;
                if (kb.leftArrowKey.isPressed) world -= right;
                if (kb.pageUpKey.isPressed) world += Vector3.up;
                if (kb.pageDownKey.isPressed) world -= Vector3.up;

                if (world.sqrMagnitude > 0.0001f)
                {
                    GetPlacementFrame(out Transform frame, out _, out _);
                    if (frame != null)
                    {
                        Vector3 localDelta = frame.InverseTransformVector(world * (MoveSpeed * fine * dt));
                        _config.PositionOffset.Value = _config.PositionOffset.Value + localDelta;
                        changed = true;
                    }
                }
            }

            float yaw = 0f;
            if (kb.qKey.isPressed) yaw -= 1f;
            if (kb.eKey.isPressed) yaw += 1f;
            if (Mathf.Abs(yaw) > 0f)
            {
                Vector3 r = _config.RotationOffset.Value;
                r.y = Mathf.Repeat(r.y + yaw * RotateSpeed * fine * dt + 180f, 360f) - 180f;
                _config.RotationOffset.Value = r;
                changed = true;
            }

            float scaleDir = 0f;
            if (kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed) scaleDir += 1f;
            if (kb.minusKey.isPressed || kb.numpadMinusKey.isPressed) scaleDir -= 1f;
            if (Mathf.Abs(scaleDir) > 0f)
            {
                _config.Scale.Value = Mathf.Clamp(_config.Scale.Value + scaleDir * ScaleSpeed * fine * dt, 0.2f, 2.5f);
                changed = true;
            }

            if (changed)
            {
                _debugDirty = true;
                _lastNudgeTime = Time.unscaledTime;
            }
            else if (_debugDirty && Time.unscaledTime - _lastNudgeTime > AutoSaveDelay)
            {
                FlushDebugChanges();
            }
        }

        private void PlaceInFrontOfPlayer()
        {
            Transform head = GetHead();
            if (head == null)
            {
                return;
            }

            GetPlacementFrame(out Transform frame, out Vector3 defLocal, out Quaternion defRot);
            if (frame == null)
            {
                return;
            }

            Vector3 flatFwd = Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;
            if (flatFwd.sqrMagnitude < 0.0001f)
            {
                return;
            }

            Vector3 worldPos = head.position + flatFwd * 1.3f;
            Quaternion worldRot = Quaternion.LookRotation(-flatFwd, Vector3.up); // glass (+Z) faces you

            Vector3 offset = frame.InverseTransformPoint(worldPos) - defLocal;
            if (_config.SnapToFloor.Value)
            {
                offset.y = 0f;
            }

            Quaternion delta = Quaternion.Inverse(defRot) * worldRot;
            float yaw = Mathf.Repeat(delta.eulerAngles.y + 180f, 360f) - 180f;

            _config.PositionOffset.Value = offset;
            _config.RotationOffset.Value = new Vector3(0f, yaw, 0f);
            _debugDirty = true;
            _lastNudgeTime = Time.unscaledTime;
            Logger.LogInfo("Placed mirror 1.3 m in front of you, facing you. Nudge with the debug keys.");
        }

        private void FlushDebugChanges()
        {
            if (!_debugDirty)
            {
                return;
            }

            _debugDirty = false;
            Config.Save();
            LogFinalCoordinates();
        }

        private void LogFinalCoordinates()
        {
            if (_mirrorRoot == null)
            {
                return;
            }

            Transform t = _mirrorRoot.transform;
            Vector3 p = _config.PositionOffset.Value;
            Vector3 r = _config.RotationOffset.Value;

            Logger.LogInfo("---- StumpMirror final placement ----");
            Logger.LogInfo($"World position : {t.position}");
            Logger.LogInfo($"World rotation : {t.rotation.eulerAngles}");
            Logger.LogInfo($"Lossy scale    : {t.lossyScale}  (config Scale = {_config.Scale.Value:F3})");
            Logger.LogInfo($"Anchor         : {(_anchoredToWardrobe ? GetPath(_anchorTransform) : "TreeRoom fallback")}");
            Logger.LogInfo("Paste into BepInEx/config/" + PluginInfo.GUID + ".cfg :");
            Logger.LogInfo($"  PositionOffset = {p.x:F3}, {p.y:F3}, {p.z:F3}");
            Logger.LogInfo($"  RotationOffset = {r.x:F1}, {r.y:F1}, {r.z:F1}");
            Logger.LogInfo($"  Scale = {_config.Scale.Value:F3}");
        }

        // ------------------------------------------------------------------ helpers

        private static Transform GetHead()
        {
            if (GorillaTagger.Instance != null && GorillaTagger.Instance.mainCamera != null)
            {
                return GorillaTagger.Instance.mainCamera.transform;
            }

            return Camera.main != null ? Camera.main.transform : null;
        }

        private static string GetPath(Transform t)
        {
            if (t == null)
            {
                return "<null>";
            }

            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }

        private static Transform FindTreeRoom()
        {
            foreach (string path in TreeRoomPaths)
            {
                GameObject found = GameObject.Find(path);
                if (found != null)
                {
                    return found.transform;
                }
            }

            return null;
        }

        private static Transform FindWardrobeAnchor(Transform treeRoom, out bool foundWardrobe)
        {
            if (treeRoom != null)
            {
                foreach (string relativePath in WardrobeCandidateNames)
                {
                    Transform candidate = treeRoom.Find(relativePath);
                    if (candidate != null)
                    {
                        foundWardrobe = true;
                        return candidate;
                    }
                }

                Transform[] children = treeRoom.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < children.Length; i++)
                {
                    string lowerName = children[i].name.ToLowerInvariant();
                    if (lowerName.Contains("wardrobe") || lowerName.Contains("cosmeticstand"))
                    {
                        foundWardrobe = true;
                        return children[i];
                    }
                }
            }

            foundWardrobe = false;
            return treeRoom;
        }

        private Vector3 SnapToFloor(Vector3 worldPos, float extraVerticalOffset)
        {
            if (_floorRayMask == -1)
            {
                // Ignore player body/hand/head colliders so the mirror never snaps onto you.
                int mask = Physics.DefaultRaycastLayers;
                for (int i = 0; i < 32; i++)
                {
                    string n = LayerMask.LayerToName(i);
                    if (!string.IsNullOrEmpty(n) &&
                        (n.Contains("Gorilla") || n.Contains("Player") || n.Contains("Mirror") || n.Contains("Cosmetic")))
                    {
                        mask &= ~(1 << i);
                    }
                }

                _floorRayMask = mask;
            }

            Vector3 origin = worldPos + Vector3.up * 1.0f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.0f, _floorRayMask, QueryTriggerInteraction.Ignore))
            {
                return new Vector3(worldPos.x, hit.point.y + extraVerticalOffset, worldPos.z);
            }

            return worldPos;
        }
    }
}
