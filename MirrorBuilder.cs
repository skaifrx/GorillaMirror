// GorillaMirror - Copyright (C) 2026 skaifrx (https://github.com/skaifrx/GorillaMirror) - Licensed under GPL-3.0

using System.Collections.Generic;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace StumpMirror
{
    /// <summary>
    /// Builds the low-poly standing mirror. All frame parts use our OWN procedural point-filtered
    /// wood texture on a plain URP Unlit material (never a Stump atlas material).
    /// </summary>
    internal static class MirrorBuilder
    {
        internal const float PaneWidth = 0.82f;
        internal const float PaneHeight = 1.56f;

        private const float FrameBorder = 0.075f;
        private const float FrameDepth = 0.065f;
        private const float BottomClearance = 0.14f;

        private const float PillarWidth = 0.068f;
        private const float PillarDepth = 0.075f;
        private const float PillarHeight = 1.12f;
        private const float PillarGap = 0.045f;

        private const float FootWidth = 0.085f;
        private const float FootHeight = 0.055f;
        private const float FootLength = 0.56f;

        private const float FrameTiltDegrees = -2.5f;

        // One texture repeat per this many meters, so grain pixels are the same size on every part.
        private const float MetersPerTexture = 0.3f;

        public static GameObject BuildStandingMirror(
            Transform parent,
            ModConfig config,
            out MirrorController controller,
            ManualLogSource logger)
        {
            var ownedAssets = new List<Object>();
            var colliders = new List<Collider>();

            int woodSurfaceIndex = FindStumpWoodSurfaceIndex(parent);
            logger.LogInfo($"Using GorillaSurfaceOverride index {woodSurfaceIndex} on Default layer (0) for mirror colliders.");

            GameObject root = new GameObject("StumpStandingMirror");
            root.transform.SetParent(parent, false);

            Shader shader = FindSafeShader(logger);

            Texture2D woodTex = GeneratePixelWoodTexture();
            ownedAssets.Add(woodTex);

            Material woodMat = CreateTexturedMaterial("StumpMirrorWoodMat", shader, woodTex, Color.white, ownedAssets);
            Material darkWoodMat = CreateTexturedMaterial("StumpMirrorDarkWoodMat", shader, woodTex,
                new Color(0.85f, 0.82f, 0.80f, 1f), ownedAssets);
            Material mirrorMat = CreateTexturedMaterial("StumpMirrorSurfaceMat", shader, null,
                new Color(0.95f, 0.96f, 0.97f, 1f), ownedAssets);

            float frameOuterWidth = PaneWidth + FrameBorder * 2f;
            float frameOuterHeight = PaneHeight + FrameBorder * 2f;
            float frameCenterY = BottomClearance + frameOuterHeight * 0.5f;

            float pillarX = frameOuterWidth * 0.5f + PillarGap + PillarWidth * 0.5f;

            // Feet (with solid BoxColliders)
            GameObject leftFoot = Box("LeftFoot", root.transform, new Vector3(-pillarX, FootHeight * 0.5f, 0f),
                new Vector3(FootWidth, FootHeight, FootLength), darkWoodMat, ownedAssets);
            AddSolidBoxCollider(leftFoot, new Vector3(FootWidth, FootHeight, FootLength), woodSurfaceIndex, colliders, config.EnableCollision.Value);

            GameObject rightFoot = Box("RightFoot", root.transform, new Vector3(pillarX, FootHeight * 0.5f, 0f),
                new Vector3(FootWidth, FootHeight, FootLength), darkWoodMat, ownedAssets);
            AddSolidBoxCollider(rightFoot, new Vector3(FootWidth, FootHeight, FootLength), woodSurfaceIndex, colliders, config.EnableCollision.Value);

            // Pillars (with solid BoxColliders)
            GameObject leftPillar = Box("LeftSupportPillar", root.transform, new Vector3(-pillarX, FootHeight + PillarHeight * 0.5f, 0f),
                new Vector3(PillarWidth, PillarHeight, PillarDepth), woodMat, ownedAssets);
            AddSolidBoxCollider(leftPillar, new Vector3(PillarWidth, PillarHeight, PillarDepth), woodSurfaceIndex, colliders, config.EnableCollision.Value);

            GameObject rightPillar = Box("RightSupportPillar", root.transform, new Vector3(pillarX, FootHeight + PillarHeight * 0.5f, 0f),
                new Vector3(PillarWidth, PillarHeight, PillarDepth), woodMat, ownedAssets);
            AddSolidBoxCollider(rightPillar, new Vector3(PillarWidth, PillarHeight, PillarDepth), woodSurfaceIndex, colliders, config.EnableCollision.Value);

            // Pivot pegs
            float pivotY = FootHeight + PillarHeight - 0.14f;
            float pegLength = PillarGap + 0.03f;
            float pegX = frameOuterWidth * 0.5f + PillarGap * 0.5f;
            Box("LeftPivotPeg", root.transform, new Vector3(-pegX, pivotY, 0f),
                new Vector3(pegLength, 0.045f, 0.045f), darkWoodMat, ownedAssets);
            Box("RightPivotPeg", root.transform, new Vector3(pegX, pivotY, 0f),
                new Vector3(pegLength, 0.045f, 0.045f), darkWoodMat, ownedAssets);

            // Tilted frame (single clean BoxCollider covering the entire frame + glass panel)
            GameObject framePivot = new GameObject("MirrorFramePivot");
            framePivot.transform.SetParent(root.transform, false);
            framePivot.transform.localPosition = new Vector3(0f, frameCenterY, 0f);
            framePivot.transform.localRotation = Quaternion.Euler(FrameTiltDegrees, 0f, 0f);
            AddSolidBoxCollider(framePivot, new Vector3(frameOuterWidth, frameOuterHeight, FrameDepth), woodSurfaceIndex, colliders, config.EnableCollision.Value);

            Box("FrameTop", framePivot.transform, new Vector3(0f, (PaneHeight + FrameBorder) * 0.5f, 0f),
                new Vector3(frameOuterWidth, FrameBorder, FrameDepth), woodMat, ownedAssets);
            Box("FrameBottom", framePivot.transform, new Vector3(0f, -(PaneHeight + FrameBorder) * 0.5f, 0f),
                new Vector3(frameOuterWidth, FrameBorder, FrameDepth), woodMat, ownedAssets);
            Box("FrameLeft", framePivot.transform, new Vector3(-(PaneWidth + FrameBorder) * 0.5f, 0f, 0f),
                new Vector3(FrameBorder, PaneHeight, FrameDepth), woodMat, ownedAssets);
            Box("FrameRight", framePivot.transform, new Vector3((PaneWidth + FrameBorder) * 0.5f, 0f, 0f),
                new Vector3(FrameBorder, PaneHeight, FrameDepth), woodMat, ownedAssets);

            // Back panel (same clean wood material)
            Box("FrameBackplate", framePivot.transform, new Vector3(0f, 0f, -FrameDepth * 0.35f),
                new Vector3(PaneWidth + 0.02f, PaneHeight + 0.02f, FrameDepth * 0.3f), darkWoodMat, ownedAssets);

            // Mirror surface (faces local +Z)
            GameObject mirrorSurface = new GameObject("MirrorSurface");
            mirrorSurface.transform.SetParent(framePivot.transform, false);
            mirrorSurface.transform.localPosition = new Vector3(0f, 0f, FrameDepth * 0.12f);

            Mesh paneMesh = CreateMirrorPaneMesh(PaneWidth, PaneHeight);
            ownedAssets.Add(paneMesh);
            mirrorSurface.AddComponent<MeshFilter>().sharedMesh = paneMesh;

            MeshRenderer mr = mirrorSurface.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mirrorMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // Reflection camera
            // Deliberately NOT parented to the mirror: a camera under a scaled parent gets that scale baked
            // into its view matrix, which breaks the off-axis reflection math. MirrorController destroys it.
            GameObject camObj = new GameObject("StumpMirrorReflectionCamera");

            Camera mirrorCam = camObj.AddComponent<Camera>();
            mirrorCam.enabled = false;
            mirrorCam.stereoTargetEye = StereoTargetEyeMask.None;
            mirrorCam.allowHDR = false;
            mirrorCam.allowMSAA = false;
            mirrorCam.useOcclusionCulling = false;

            // Explicitly disable URP XR rendering on the reflection camera so OpenXR/SteamVR
            // never overrides our custom off-axis projection matrix with VR eye matrices.
            UniversalAdditionalCameraData urpCamData = mirrorCam.GetUniversalAdditionalCameraData();
            if (urpCamData != null)
            {
                urpCamData.allowXRRendering = false;
                urpCamData.renderPostProcessing = false;
                urpCamData.renderShadows = false;
            }

            controller = root.AddComponent<MirrorController>();
            controller.Initialize(mirrorSurface.transform, mirrorCam, mirrorMat, PaneWidth, PaneHeight, ownedAssets, colliders.ToArray());

            return root;
        }

        private static void AddSolidBoxCollider(
            GameObject target,
            Vector3 size,
            int woodSurfaceIndex,
            List<Collider> colliders,
            bool enabled)
        {
            // Layer 0 (Default) is Gorilla Tag's standard walkable/touchable surface layer.
            target.layer = 0;

            BoxCollider col = target.AddComponent<BoxCollider>();
            col.size = size;
            col.center = Vector3.zero;
            col.isTrigger = false;
            col.enabled = enabled;

            GorillaSurfaceOverride surface = target.AddComponent<GorillaSurfaceOverride>();
            surface.overrideIndex = woodSurfaceIndex;

            colliders.Add(col);
        }

        private static int FindStumpWoodSurfaceIndex(Transform stumpRoot)
        {
            if (stumpRoot != null)
            {
                GorillaSurfaceOverride[] overrides = stumpRoot.GetComponentsInChildren<GorillaSurfaceOverride>(true);
                for (int i = 0; i < overrides.Length; i++)
                {
                    if (overrides[i] != null && overrides[i].overrideIndex > 0)
                    {
                        return overrides[i].overrideIndex;
                    }
                }
            }

            // Standard wood surface index fallback in Gorilla Tag.
            return 7;
        }

        /// <summary>
        /// Gorilla Tag runs URP; pick a plain unlit shader that is guaranteed to be in the build
        /// (verified present: URP/Unlit and Unlit/Texture).
        /// </summary>
        private static Shader FindSafeShader(ManualLogSource logger)
        {
            string[] names =
            {
                "Universal Render Pipeline/Unlit",
                "Unlit/Texture",
                "Mobile/Unlit (Supports Lightmap)",
                "Sprites/Default"
            };

            foreach (string n in names)
            {
                Shader s = Shader.Find(n);
                if (s != null && s.isSupported)
                {
                    logger.LogInfo($"Using shader '{n}' for mirror materials.");
                    return s;
                }
            }

            logger.LogWarning("No preferred unlit shader found; falling back to default shader.");
            return Shader.Find("Hidden/InternalErrorShader");
        }

        private static Material CreateTexturedMaterial(string name, Shader shader, Texture tex, Color tint, List<Object> owned)
        {
            Material mat = new Material(shader) { name = name };

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

            owned.Add(mat);
            return mat;
        }

        private static GameObject Box(string name, Transform parent, Vector3 localPos, Vector3 size,
            Material material, List<Object> owned)
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;

            // Size is baked into the mesh (with metric UVs), so no non-uniform scale and no stretched texture.
            Mesh mesh = CreateBoxMesh(size);
            owned.Add(mesh);

            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = part.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            // No collider: purely cosmetic, never affects movement.
            return part;
        }

        /// <summary>Box mesh with per-face UVs in meters; grain (U) runs along each face's longer edge.</summary>
        private static Mesh CreateBoxMesh(Vector3 size)
        {
            Vector3 h = size * 0.5f;

            // (normal, right, up) with cross(right, up) == -normal -> clockwise winding seen from outside.
            Vector3[,] faces =
            {
                { Vector3.forward, Vector3.left,    Vector3.up      },
                { Vector3.back,    Vector3.right,   Vector3.up      },
                { Vector3.right,   Vector3.forward, Vector3.up      },
                { Vector3.left,    Vector3.back,    Vector3.up      },
                { Vector3.up,      Vector3.right,   Vector3.forward },
                { Vector3.down,    Vector3.right,   Vector3.back    }
            };

            var verts = new List<Vector3>(24);
            var norms = new List<Vector3>(24);
            var uvs = new List<Vector2>(24);
            var tris = new List<int>(36);

            for (int f = 0; f < 6; f++)
            {
                Vector3 n = faces[f, 0];
                Vector3 r = faces[f, 1];
                Vector3 u = faces[f, 2];

                float w = Mathf.Abs(Vector3.Dot(r, size));
                float hgt = Mathf.Abs(Vector3.Dot(u, size));
                Vector3 center = Vector3.Scale(n, h);
                Vector3 rh = r * (w * 0.5f);
                Vector3 uh = u * (hgt * 0.5f);

                int b = verts.Count;
                verts.Add(center - rh - uh);
                verts.Add(center - rh + uh);
                verts.Add(center + rh + uh);
                verts.Add(center + rh - uh);
                for (int i = 0; i < 4; i++) norms.Add(n);

                bool swap = hgt > w;
                Vector2[] c = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                for (int i = 0; i < 4; i++)
                {
                    float a = c[i].x * w / MetersPerTexture;
                    float v = c[i].y * hgt / MetersPerTexture;
                    uvs.Add(swap ? new Vector2(v, a) : new Vector2(a, v));
                }

                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }

            var mesh = new Mesh { name = "StumpMirrorBox" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateMirrorPaneMesh(float width, float height)
        {
            float hw = width * 0.5f;
            float hh = height * 0.5f;

            var mesh = new Mesh
            {
                name = "StumpMirrorPaneMesh",
                vertices = new[]
                {
                    new Vector3( hw, -hh, 0f),
                    new Vector3( hw,  hh, 0f),
                    new Vector3(-hw,  hh, 0f),
                    new Vector3(-hw, -hh, 0f)
                },
                normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward },
                uv = new[] { new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };

            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>32x32 point-filtered dark-wood texture with horizontal grain streaks.</summary>
        private static Texture2D GeneratePixelWoodTexture()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "StumpMirrorPixelWoodTex",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                anisoLevel = 0
            };

            Color[] palette =
            {
                new Color(0.30f, 0.19f, 0.12f, 1f), // rich dark brown base
                new Color(0.35f, 0.23f, 0.15f, 1f), // subtle highlight
                new Color(0.24f, 0.15f, 0.09f, 1f), // mid grain
                new Color(0.15f, 0.09f, 0.055f, 1f) // dark grain line
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                // Whole rows share a base tone so the grain reads as horizontal streaks.
                int rowHash = ((y * 73856093) ^ 0x5bd1e995) & 0x7fffffff;
                int rowTone = rowHash % 7 == 0 ? 3 : (rowHash % 3 == 0 ? 2 : (rowHash % 4 == 0 ? 1 : 0));

                for (int x = 0; x < size; x++)
                {
                    int hash = ((x * 19349663) ^ (y * 83492791)) & 0x7fffffff;
                    int idx = rowTone;
                    if (hash % 11 == 0) idx = Mathf.Min(3, idx + 1);
                    else if (hash % 9 == 0) idx = Mathf.Max(0, idx - 1);
                    pixels[y * size + x] = palette[idx];
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
