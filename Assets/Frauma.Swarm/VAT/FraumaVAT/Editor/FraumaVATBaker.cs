#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Frauma.Swarm
{
    /// <include file='Docs/docs.xml' path='docs/member[@name="FraumaVATBaker"]/*'/>
    public static class FraumaVATBaker
    {
        public const int MaxTextureDimension = 4096;

        public struct ClipRequest
        {
            public AnimationClip clip;
            public string name;
            public bool loop;
        }

        public struct Settings
        {
            public float fps;
            public bool correctRotation;
            public bool cancelHorizontalRootMotion;
            public bool bakeNormals;
            public bool halfPrecision; // RGBAHalf instead of RGBAFloat
        }

        public static bool Bake(
            SkinnedMeshRenderer smr,
            ClipRequest[] clips,
            Settings settings,
            string saveFolder,
            string assetName,
            out string error)
        {
            error = null;

            if (smr == null || smr.sharedMesh == null)
            {
                error = "Assign a SkinnedMeshRenderer with a mesh.";
                return false;
            }

            if (clips == null || clips.Length == 0)
            {
                error = "Assign at least one animation clip.";
                return false;
            }

            foreach (var c in clips)
            {
                if (c.clip == null)
                {
                    error = $"Clip '{c.name}' is not assigned.";
                    return false;
                }
            }

            if (settings.fps <= 0f)
            {
                error = "FPS must be greater than zero.";
                return false;
            }

            if (string.IsNullOrEmpty(assetName))
            {
                error = "Asset name is empty.";
                return false;
            }

            int vertexCount = smr.sharedMesh.vertexCount;
            if (vertexCount > MaxTextureDimension)
            {
                error = $"Mesh has {vertexCount} vertices, exceeding the {MaxTextureDimension} texture size limit.";
                return false;
            }

            // ---- Frame layout ---------------------------------------------------

            int[] frameCounts = new int[clips.Length];
            int totalFrames = 0;
            for (int i = 0; i < clips.Length; i++)
            {
                int fc = Mathf.Max(1, Mathf.RoundToInt(clips[i].clip.length * settings.fps));
                if (!clips[i].loop)
                    fc = Mathf.Max(2, fc + 1); // include the exact end frame for one-shots
                frameCounts[i] = fc;
                totalFrames += fc;
            }

            if (totalFrames > MaxTextureDimension)
            {
                error = $"Baking at {settings.fps} FPS needs {totalFrames} frame rows, exceeding the " +
                         $"{MaxTextureDimension} texture size limit. Lower the FPS, drop clips, or split the bake.";
                return false;
            }

            // ---- Resolve animation root ------------------------------------------
            // SampleAnimation drives the GameObject the clip's curve bindings target,
            // which is normally the Animator root, not the SkinnedMeshRenderer itself.
            Animator animator = smr.GetComponentInParent<Animator>();
            GameObject root = animator != null ? animator.gameObject : smr.gameObject;

            TextureFormat format = settings.halfPrecision ? TextureFormat.RGBAHalf : TextureFormat.RGBAFloat;

            var positionTex = new Texture2D(vertexCount, totalFrames, format, false, true);
            positionTex.filterMode = FilterMode.Point;
            positionTex.wrapMode = TextureWrapMode.Clamp;

            Texture2D normalTex = null;
            if (settings.bakeNormals)
            {
                normalTex = new Texture2D(vertexCount, totalFrames, format, false, true);
                normalTex.filterMode = FilterMode.Point;
                normalTex.wrapMode = TextureWrapMode.Clamp;
            }

            Quaternion rotCorrection = settings.correctRotation ? smr.transform.localRotation : Quaternion.identity;

            // Remember the full hierarchy so sampling frames doesn't leave bones posed
            // at the last-baked frame once we're done.
            Undo.RegisterFullObjectHierarchyUndo(root, "Frauma VAT Bake");

            var bakedMesh = new Mesh();
            var strips = new FraumaVATClipData.ClipStrip[clips.Length];
            int frameRow = 0;

            try
            {
                for (int ci = 0; ci < clips.Length; ci++)
                {
                    AnimationClip clip = clips[ci].clip;
                    int numFrames = frameCounts[ci];
                    bool loop = clips[ci].loop;
                    float length = clip.length;

                    float SampleTime(int f)
                    {
                        return loop
                            ? (f / (float)numFrames) * length
                            : (f / (float)Mathf.Max(numFrames - 1, 1)) * length;
                    }

                    // Baseline centroid for locomotion cancellation.
                    clip.SampleAnimation(root, SampleTime(0));
                    smr.BakeMesh(bakedMesh);
                    Vector3[] baseVerts = bakedMesh.vertices;
                    Vector3 centroid0 = Vector3.zero;
                    if (settings.cancelHorizontalRootMotion)
                    {
                        for (int v = 0; v < vertexCount; v++)
                            centroid0 += rotCorrection * baseVerts[v];
                        centroid0 /= vertexCount;
                    }

                    var posPixels = new Color[vertexCount];
                    var normPixels = settings.bakeNormals ? new Color[vertexCount] : null;

                    for (int f = 0; f < numFrames; f++)
                    {
                        float t = SampleTime(f);
                        EditorUtility.DisplayProgressBar(
                            "Frauma VAT",
                            $"Baking '{clips[ci].name}' frame {f + 1}/{numFrames}",
                            frameRow / (float)totalFrames);

                        clip.SampleAnimation(root, t);
                        smr.BakeMesh(bakedMesh);

                        Vector3[] verts = bakedMesh.vertices;
                        Vector3 locoOffset = Vector3.zero;
                        if (settings.cancelHorizontalRootMotion)
                        {
                            Vector3 centroidN = Vector3.zero;
                            for (int v = 0; v < vertexCount; v++)
                                centroidN += rotCorrection * verts[v];
                            centroidN /= vertexCount;
                            locoOffset = centroidN - centroid0;
                            locoOffset.y = 0f; // keep vertical motion (e.g. a jump), cancel only drift
                        }

                        for (int v = 0; v < vertexCount; v++)
                        {
                            Vector3 pos = rotCorrection * verts[v] - locoOffset;
                            posPixels[v] = new Color(pos.x, pos.y, pos.z, 1f);
                        }
                        positionTex.SetPixels(0, frameRow, vertexCount, 1, posPixels);

                        if (settings.bakeNormals)
                        {
                            Vector3[] normals = bakedMesh.normals;
                            for (int v = 0; v < vertexCount; v++)
                            {
                                Vector3 n = rotCorrection * normals[v];
                                normPixels[v] = new Color(n.x, n.y, n.z, 1f);
                            }
                            normalTex.SetPixels(0, frameRow, vertexCount, 1, normPixels);
                        }

                        frameRow++;
                    }

                    strips[ci] = new FraumaVATClipData.ClipStrip
                    {
                        name = clips[ci].name,
                        startFrame = frameRow - numFrames,
                        frameCount = numFrames,
                        fps = settings.fps,
                        loop = loop
                    };
                }

                positionTex.Apply();
                normalTex?.Apply();
            }
            finally
            {
                Object.DestroyImmediate(bakedMesh);
                Undo.PerformUndo(); // restore the pose the hierarchy was in before baking
                EditorUtility.ClearProgressBar();
            }

            // ---- Build the UV2-mapped static mesh --------------------------------

            Mesh staticMesh = Object.Instantiate(smr.sharedMesh);
            staticMesh.name = assetName + "_Mesh";
            var uv2 = new Vector2[vertexCount];
            for (int v = 0; v < vertexCount; v++)
                uv2[v] = new Vector2((v + 0.5f) / vertexCount, 0f);
            staticMesh.uv2 = uv2;

            // ---- Save assets ------------------------------------------------------

            if (!saveFolder.EndsWith("/"))
                saveFolder += "/";
            Directory.CreateDirectory(Path.Combine(Application.dataPath, "..", saveFolder));

            string texPath = saveFolder + assetName + "_Positions.asset";
            string normPath = saveFolder + assetName + "_Normals.asset";
            string meshPath = saveFolder + assetName + "_Mesh.asset";
            string dataPath = saveFolder + assetName + "_ClipData.asset";

            AssetDatabase.DeleteAsset(texPath);
            AssetDatabase.DeleteAsset(normPath);
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.DeleteAsset(dataPath);

            AssetDatabase.CreateAsset(positionTex, texPath);
            if (normalTex != null)
                AssetDatabase.CreateAsset(normalTex, normPath);
            AssetDatabase.CreateAsset(staticMesh, meshPath);

            var data = ScriptableObject.CreateInstance<FraumaVATClipData>();
            data.positionTexture = positionTex;
            data.normalTexture = normalTex;
            data.vertexCount = vertexCount;
            data.totalFrames = totalFrames;
            data.clips = strips;
            AssetDatabase.CreateAsset(data, dataPath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return true;
        }
    }
}
#endif
