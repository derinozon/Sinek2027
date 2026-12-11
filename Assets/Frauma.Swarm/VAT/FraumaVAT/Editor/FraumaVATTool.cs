#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Frauma.Swarm
{
    public class FraumaVATTool : EditorWindow
    {
        [System.Serializable]
        private class ClipEntry
        {
            public AnimationClip clip;
            public string clipName = "";
            public bool loop = true;
        }

        private SkinnedMeshRenderer skinnedMeshRenderer;
        private readonly List<ClipEntry> clipEntries = new List<ClipEntry> { new ClipEntry() };

        private float fps = 30f;
        private bool correctRotation = true;
        private bool cancelHorizontalRootMotion = true;
        private bool bakeNormals = true;
        private bool halfPrecision = true;

        private string assetName = "VAT";
        private string saveFolder = "Assets/";

        [MenuItem("Tools/Frauma/VAT Tool")]
        private static void Init()
        {
            var window = GetWindow<FraumaVATTool>();
            window.titleContent = new GUIContent("Frauma VAT Tool");
            window.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Source", EditorStyles.boldLabel);
            skinnedMeshRenderer = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(
                "Skinned Mesh Renderer", skinnedMeshRenderer, typeof(SkinnedMeshRenderer), true);

            if (skinnedMeshRenderer != null && skinnedMeshRenderer.sharedMesh != null)
            {
                int subMeshCount = skinnedMeshRenderer.sharedMesh.subMeshCount;
                if (subMeshCount > 1)
                {
                    EditorGUILayout.HelpBox(
                        $"Mesh has {subMeshCount} submeshes/materials. That's fine here — vertex " +
                        "correspondence is carried on a baked UV2 column index, not SV_VertexID, so " +
                        "multi-material meshes bake correctly.",
                        MessageType.Info);
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Clips", EditorStyles.boldLabel);
            for (int i = 0; i < clipEntries.Count; i++)
            {
                ClipEntry entry = clipEntries[i];
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);

                entry.clip = (AnimationClip)EditorGUILayout.ObjectField("Clip", entry.clip, typeof(AnimationClip), false);
                if (entry.clip != null && string.IsNullOrEmpty(entry.clipName))
                    entry.clipName = entry.clip.name;
                entry.clipName = EditorGUILayout.TextField("Strip Name", entry.clipName);
                entry.loop = EditorGUILayout.Toggle(
                    new GUIContent("Loops", "Looping clips sample [0, length) so the wrap frame isn't a " +
                                             "duplicate of frame 0. One-shots sample [0, length] inclusive."),
                    entry.loop);

                using (new EditorGUI.DisabledScope(clipEntries.Count <= 1))
                {
                    if (GUILayout.Button("Remove Clip"))
                    {
                        clipEntries.RemoveAt(i);
                        EditorGUILayout.EndVertical();
                        break;
                    }
                }

                EditorGUILayout.EndVertical();
            }

            if (GUILayout.Button("Add Clip"))
                clipEntries.Add(new ClipEntry());

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Bake Settings", EditorStyles.boldLabel);
            fps = EditorGUILayout.FloatField("Sampling Rate (FPS)", fps);
            correctRotation = EditorGUILayout.Toggle(
                new GUIContent("Correct Rotation", "Rotates baked vertices by the renderer's local rotation " +
                                                     "so positions line up with the parent's space. Enable for " +
                                                     "models whose mesh node carries a rotation offset (e.g. " +
                                                     "Z-up FBX imports)."),
                correctRotation);
            cancelHorizontalRootMotion = EditorGUILayout.Toggle(
                new GUIContent("Cancel Horizontal Root Motion", "Keeps the mesh centred in place by " +
                                                                   "subtracting XZ centroid drift each frame. " +
                                                                   "Turn off if you want locomotion baked in " +
                                                                   "(e.g. a travelling jump)."),
                cancelHorizontalRootMotion);
            bakeNormals = EditorGUILayout.Toggle(
                new GUIContent("Bake Normals", "Also writes a normal texture so the shader samples real " +
                                                 "per-vertex normals instead of a derived flat/faceted normal."),
                bakeNormals);
            halfPrecision = EditorGUILayout.Toggle(
                new GUIContent("Half Precision", "RGBAHalf instead of RGBAFloat. Half the memory footprint; " +
                                                   "fine for typical mesh scales. Disable if you see banding " +
                                                   "on a very large or very fine-detail mesh."),
                halfPrecision);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            assetName = EditorGUILayout.TextField("Asset Name", assetName);
            EditorGUILayout.BeginHorizontal();
            saveFolder = EditorGUILayout.TextField("Save Folder", saveFolder);
            if (GUILayout.Button("Browse", GUILayout.Width(70)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Save Folder", saveFolder, "");
                if (!string.IsNullOrEmpty(picked))
                {
                    if (picked.StartsWith(Application.dataPath))
                        saveFolder = "Assets" + picked.Substring(Application.dataPath.Length);
                    else
                        EditorUtility.DisplayDialog("Frauma VAT", "Pick a folder inside this project's Assets folder.", "OK");
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space();
            bool canBake = skinnedMeshRenderer != null
                && skinnedMeshRenderer.sharedMesh != null
                && fps > 0f
                && !string.IsNullOrEmpty(assetName);
            foreach (ClipEntry e in clipEntries)
                canBake &= e.clip != null && !string.IsNullOrEmpty(e.clipName);

            using (new EditorGUI.DisabledScope(!canBake))
            {
                if (GUILayout.Button("Bake"))
                    Bake();
            }
        }

        private void Bake()
        {
            var clips = new FraumaVATBaker.ClipRequest[clipEntries.Count];
            for (int i = 0; i < clipEntries.Count; i++)
            {
                clips[i] = new FraumaVATBaker.ClipRequest
                {
                    clip = clipEntries[i].clip,
                    name = clipEntries[i].clipName,
                    loop = clipEntries[i].loop
                };
            }

            var settings = new FraumaVATBaker.Settings
            {
                fps = fps,
                correctRotation = correctRotation,
                cancelHorizontalRootMotion = cancelHorizontalRootMotion,
                bakeNormals = bakeNormals,
                halfPrecision = halfPrecision
            };

            bool ok = FraumaVATBaker.Bake(skinnedMeshRenderer, clips, settings, saveFolder, assetName, out string error);

            if (ok)
                EditorUtility.DisplayDialog("Frauma VAT", "Bake complete.", "OK");
            else
                EditorUtility.DisplayDialog("Frauma VAT", "Bake failed:\n\n" + error, "OK");
        }
    }
}
#endif
