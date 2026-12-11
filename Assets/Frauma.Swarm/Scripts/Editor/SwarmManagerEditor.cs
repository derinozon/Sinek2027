using UnityEditor;
using UnityEngine;

namespace Frauma.Swarm.Editor {

	[CustomEditor(typeof(SwarmManager), true)]
	public class SwarmManagerEditor : UnityEditor.Editor {

		private SerializedProperty boidPrefabProp, spawnCountProp, spawnRangeProp, minBoidSizeProp, maxBoidSizeProp;
		private bool showSpawnSettings = true;

		private void OnEnable() {
			boidPrefabProp = serializedObject.FindProperty("boidPrefab");
			spawnCountProp = serializedObject.FindProperty("spawnCount");
			spawnRangeProp = serializedObject.FindProperty("spawnRange");
			minBoidSizeProp = serializedObject.FindProperty("minBoidSize");
			maxBoidSizeProp = serializedObject.FindProperty("maxBoidSize");
		}

		public override void OnInspectorGUI() {
			SwarmManager mgr = (SwarmManager)target;
			base.OnInspectorGUI();
			serializedObject.Update();

			showSpawnSettings = EditorGUILayout.Foldout(showSpawnSettings, "Spawn Settings", true);
			if (showSpawnSettings) {
				EditorGUI.indentLevel++;
				EditorGUILayout.PropertyField(boidPrefabProp);
				EditorGUILayout.PropertyField(spawnCountProp);
				EditorGUILayout.PropertyField(spawnRangeProp);

				float minLimit = 0.1f;
				float maxLimit = 2f;
				EditorGUILayout.PropertyField(minBoidSizeProp);
				EditorGUILayout.PropertyField(maxBoidSizeProp);
				if (mgr.minBoidSize > mgr.maxBoidSize) {
					mgr.minBoidSize = mgr.maxBoidSize;
				}
				if (mgr.maxBoidSize < mgr.minBoidSize) {
					mgr.maxBoidSize = mgr.minBoidSize;
				}
				EditorGUILayout.MinMaxSlider(ref mgr.minBoidSize, ref mgr.maxBoidSize, minLimit, maxLimit);
				EditorGUI.indentLevel--;

				EditorGUILayout.Space();

				if (GUILayout.Button("Spawn Swarm")) {
					ClearSwarm(mgr);
					mgr.SpawnSwarm(() => (GameObject)PrefabUtility.InstantiatePrefab(mgr.boidPrefab));
				}
				if (GUILayout.Button("Clear Swarm")) {
					ClearSwarm(mgr);
				}
			}

			serializedObject.ApplyModifiedProperties();
		}

		private void OnSceneGUI() {
			var mgr = (SwarmManager)target;
			if (mgr == null) return;

			Handles.color = new Color(0f, 1f, 1f, 0.1f);
			Handles.SphereHandleCap(0, mgr.transform.position, Quaternion.identity, mgr.spawnRange * 2, EventType.Repaint);
		}

		private void ClearSwarm(SwarmManager mgr) {
			foreach (var boid in mgr.GetComponentsInChildren<Boid>(true)) {
				DestroyImmediate(boid.gameObject);
			}
		}
	}
}
