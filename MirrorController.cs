// GorillaMirror - Copyright (C) 2026 skaifrx (https://github.com/skaifrx/GorillaMirror) - Licensed under GPL-3.0

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace StumpMirror
{
    /// <summary>
    /// Drives real-time, VR-safe planar reflection using exact 4-corner Kooima off-axis
    /// asymmetric frustum projection hooked into URP's RenderPipelineManager.beginCameraRendering.
    /// Automatically tracks whichever Game camera is currently rendering (VR HMD, Desktop
    /// First-Person, or WalkSim Third-Person) with zero 1-frame lag, and pauses rendering when
    /// the player leaves the Stump, walks past RenderDistance, or stands behind the mirror.
    /// </summary>
    public sealed class MirrorController : MonoBehaviour
    {
        private Transform _mirrorSurface;
        private Camera _mirrorCamera;
        private Material _mirrorMaterial;
        private float _paneWidth;
        private float _paneHeight;

        private RenderTexture _renderTexture;
        private List<Object> _ownedAssets;
        private Collider[] _colliders;

        private int _currentResolution;
        private float _renderDistance = 15f;
        private int _fpsCap;
        private float _nextRenderTime;
        private bool _cullingMaskInitialized;
        private int _cachedCullingMask;
        private bool _isRenderingMirror;

        public void Initialize(
            Transform mirrorSurface,
            Camera mirrorCamera,
            Material mirrorMaterial,
            float paneWidth,
            float paneHeight,
            List<Object> ownedAssets,
            Collider[] colliders)
        {
            _mirrorSurface = mirrorSurface;
            _mirrorCamera = mirrorCamera;
            _mirrorMaterial = mirrorMaterial;
            _paneWidth = paneWidth;
            _paneHeight = paneHeight;
            _ownedAssets = ownedAssets;
            _colliders = colliders;
        }

        public void SetCollidersEnabled(bool enabled)
        {
            if (_colliders == null)
            {
                return;
            }

            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null)
                {
                    _colliders[i].enabled = enabled;
                }
            }
        }

        public void ApplyConfig(ModConfig config)
        {
            if (config == null)
            {
                return;
            }

            SetCollidersEnabled(config.EnableCollision.Value);
            _renderDistance = Mathf.Max(2f, config.RenderDistance.Value);
            _fpsCap = Mathf.Clamp(config.MirrorFpsCap.Value, 0, 144);

            int targetRes = config.GetClampedResolution();
            if (_renderTexture == null || _currentResolution != targetRes)
            {
                AllocateRenderTexture(targetRes);
            }
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;

            if (_mirrorCamera != null)
            {
                _mirrorCamera.enabled = false;
            }
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            ReleaseRenderTexture();

            if (_mirrorCamera != null)
            {
                Destroy(_mirrorCamera.gameObject);
                _mirrorCamera = null;
            }

            if (_ownedAssets != null)
            {
                for (int i = 0; i < _ownedAssets.Count; i++)
                {
                    if (_ownedAssets[i] != null)
                    {
                        Destroy(_ownedAssets[i]);
                    }
                }

                _ownedAssets.Clear();
            }
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera activeCam)
        {
            if (_isRenderingMirror || _mirrorSurface == null || _mirrorCamera == null || _renderTexture == null)
            {
                return;
            }

            if (activeCam == null || activeCam == _mirrorCamera)
            {
                return;
            }

            // Only render reflections for primary Game cameras targeting the screen/HMD
            // (covers VR HMD, Desktop First-Person, and WalkSim Third-Person while ignoring
            // other RenderTexture cameras, preview cameras, or UI overlays).
            if (activeCam.cameraType != CameraType.Game || activeCam.targetTexture != null)
            {
                return;
            }

            // Optional FPS cap for extra VR GPU headroom.
            if (_fpsCap > 0)
            {
                if (Time.unscaledTime < _nextRenderTime)
                {
                    return;
                }

                _nextRenderTime = Time.unscaledTime + (1f / _fpsCap);
            }

            // Distance culling: skip rendering when the viewer leaves the Stump area.
            Vector3 eyePos = activeCam.transform.position;
            Vector3 planePoint = _mirrorSurface.position;
            if ((eyePos - planePoint).sqrMagnitude > _renderDistance * _renderDistance)
            {
                return;
            }

            // Orthonormal basis of the mirror plane in world space (+Z faces out of the mirror).
            Vector3 vr = _mirrorSurface.right.normalized;
            Vector3 vu = _mirrorSurface.up.normalized;
            Vector3 vn = _mirrorSurface.forward.normalized;

            // Perpendicular distance from the active viewer camera to the mirror plane.
            float distToGlass = Vector3.Dot(eyePos - planePoint, vn);

            // Behind the mirror or practically touching the glass: skip rendering.
            if (distToGlass < 0.05f)
            {
                return;
            }

            SyncCameraSettings(activeCam);

            _isRenderingMirror = true;
            try
            {
                RenderPlanarReflection(context, eyePos, planePoint, vr, vu, vn, distToGlass, activeCam.farClipPlane);
            }
            finally
            {
                _isRenderingMirror = false;
            }
        }

        private void RenderPlanarReflection(
            ScriptableRenderContext context,
            Vector3 eyePos,
            Vector3 planePoint,
            Vector3 vr,
            Vector3 vu,
            Vector3 vn,
            float distToGlass,
            float farClip)
        {
            // World-space half-extents of the mirror glass quad.
            Vector3 lossy = _mirrorSurface.lossyScale;
            float halfW = _paneWidth * 0.5f * Mathf.Abs(lossy.x);
            float halfH = _paneHeight * 0.5f * Mathf.Abs(lossy.y);

            // World-space corners of the mirror surface quad (camera-left = -vr, camera-right = +vr).
            Vector3 pa = planePoint - vr * halfW - vu * halfH; // bottom-left
            Vector3 pb = planePoint + vr * halfW - vu * halfH; // bottom-right
            Vector3 pc = planePoint - vr * halfW + vu * halfH; // top-left

            // Reflect the active viewer camera position across the mirror plane.
            Vector3 pe = eyePos - 2f * distToGlass * vn;

            // Position the unscaled reflection camera at the reflected eye, aligned with the mirror plane.
            Transform camTf = _mirrorCamera.transform;
            camTf.SetPositionAndRotation(pe, Quaternion.LookRotation(vn, vu));
            _mirrorCamera.ResetWorldToCameraMatrix();

            // Vectors from the reflected eye to the 3 defining corners of the mirror quad.
            Vector3 va = pa - pe;
            Vector3 vb = pb - pe;
            Vector3 vc = pc - pe;

            // Perpendicular distance from the reflected eye to the mirror plane (equals distToGlass).
            float dist = Mathf.Max(0.05f, Vector3.Dot(va, vn));

            // Near plane sits exactly on the mirror surface so geometry behind the mirror is cleanly
            // clipped and the asymmetric frustum maps 1:1 to the 4 corners of the mirror quad.
            float near = dist;
            float far = Mathf.Max(near + 10f, Mathf.Min(farClip, 80f));
            float scale = near / dist;

            float left = Vector3.Dot(vr, va) * scale;
            float right = Vector3.Dot(vr, vb) * scale;
            float bottom = Vector3.Dot(vu, va) * scale;
            float top = Vector3.Dot(vu, vc) * scale;

            _mirrorCamera.stereoTargetEye = StereoTargetEyeMask.None;
            _mirrorCamera.nearClipPlane = near;
            _mirrorCamera.farClipPlane = far;
            _mirrorCamera.projectionMatrix = Matrix4x4.Frustum(left, right, bottom, top, near, far);
            _mirrorCamera.targetTexture = _renderTexture;

#pragma warning disable CS0618
            UniversalRenderPipeline.RenderSingleCamera(context, _mirrorCamera);
#pragma warning restore CS0618
        }

        private void SyncCameraSettings(Camera viewerCam)
        {
            _mirrorCamera.clearFlags = viewerCam.clearFlags;
            _mirrorCamera.backgroundColor = viewerCam.backgroundColor;

            if (!_cullingMaskInitialized)
            {
                int mask = viewerCam.cullingMask;

                // Layers verified in Gorilla Tag's TagManager:
                //  - MirrorOnly      : third-person copy of the local head/cosmetics -> ADD.
                //  - FirstPersonOnly : first-person cosmetic copies -> REMOVE (avoids duplicates/clipping).
                //  - NoMirror        : objects explicitly hidden from mirrors -> REMOVE.
                //  - UI              : never reflect UI.
                mask = SetLayer(mask, "MirrorOnly", true);
                mask = SetLayer(mask, "FirstPersonOnly", false);
                mask = SetLayer(mask, "NoMirror", false);
                mask = SetLayer(mask, "UI", false);

                _cachedCullingMask = mask;
                _cullingMaskInitialized = true;

                Plugin.Log?.LogInfo($"Mirror culling mask = {DescribeMask(mask)}");
            }

            _mirrorCamera.cullingMask = _cachedCullingMask;
        }

        private static int SetLayer(int mask, string layerName, bool include)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0)
            {
                return mask;
            }

            return include ? (mask | (1 << layer)) : (mask & ~(1 << layer));
        }

        private static string DescribeMask(int mask)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 32; i++)
            {
                if ((mask & (1 << i)) != 0)
                {
                    string n = LayerMask.LayerToName(i);
                    sb.Append(string.IsNullOrEmpty(n) ? i.ToString() : n).Append(", ");
                }
            }

            return sb.ToString();
        }

        private void AllocateRenderTexture(int verticalResolution)
        {
            ReleaseRenderTexture();

            float aspect = _paneWidth / Mathf.Max(0.01f, _paneHeight);
            int height = Mathf.Clamp(verticalResolution, 256, 2048);
            int width = Mathf.Clamp(Mathf.RoundToInt(height * aspect), 128, 2048);

            _renderTexture = new RenderTexture(width, height, 16, RenderTextureFormat.Default)
            {
                name = "StumpMirrorRT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1
            };
            _renderTexture.Create();
            _currentResolution = height;

            if (_mirrorCamera != null)
            {
                _mirrorCamera.targetTexture = _renderTexture;
            }

            if (_mirrorMaterial != null)
            {
                if (_mirrorMaterial.HasProperty("_BaseMap"))
                {
                    _mirrorMaterial.SetTexture("_BaseMap", _renderTexture);
                }

                if (_mirrorMaterial.HasProperty("_MainTex"))
                {
                    _mirrorMaterial.SetTexture("_MainTex", _renderTexture);
                }
            }
        }

        private void ReleaseRenderTexture()
        {
            if (_mirrorCamera != null)
            {
                _mirrorCamera.targetTexture = null;
            }

            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }
    }
}
