using UnityEditor;
using UnityEngine;
using Frauma.Core.Editor;

namespace Frauma.Sinek.Editor {
	[CustomEditor(typeof(Room))]
	public class RoomEditor : BoundingShapeEditor {

		private Room room;
		private SerializedProperty nodeGuid, objects;

		protected override void OnEnable() {
			base.OnEnable();
			room = (Room)target;
			nodeGuid = serializedObject.FindProperty("nodeGuid");
			objects = serializedObject.FindProperty("objects");
		}

		public override void OnInspectorGUI() {
			base.OnInspectorGUI();

			serializedObject.Update();

			var graph = GetGraph();
			if (graph == null) {
				EditorGUILayout.HelpBox("Add a LevelManager to the scene and assign its Level Data (with a Room Graph) to pick which room this is.", MessageType.Info);
			}
			else {
				DrawRoomPopup(graph);
			}

			EditorGUILayout.PropertyField(objects, true);

			serializedObject.ApplyModifiedProperties();

			SyncBoundsToGraph();
		}

		protected override void OnSceneGUI() {
			base.OnSceneGUI();
			SyncBoundsToGraph();
		}

		// Mirror the room's world-space box into its RoomGraph node so the graph (and the export) stay
		// in sync with the handles. Only writes when a value actually changed, so it never spams Undo.
		private void SyncBoundsToGraph() {
			var graph = GetGraph();
			if (graph == null || string.IsNullOrEmpty(room.NodeGuid)) return;
			if (!graph.TryGetNode(room.NodeGuid, out var node)) return;

			Vector3 center = room.WorldCenter;
			Vector3 size = Vector3.Scale(room.size, room.transform.lossyScale);

			if (node.boundsCenter == center && node.boundsSize == size) return;

			Undo.RecordObject(graph, "Edit Room Bounds");
			node.boundsCenter = center;
			node.boundsSize = size;
			EditorUtility.SetDirty(graph);
		}

		private RoomGraph GetGraph() {
			var levelManager = FindAnyObjectByType<LevelManager>();
			return levelManager != null && levelManager.levelData != null ? levelManager.levelData.graph : null;
		}

		private void DrawRoomPopup(RoomGraph roomGraph) {
			var nodes = roomGraph.nodes;
			var names = new string[nodes.Count + 1];
			names[0] = "<none>";
			int current = 0;

			for (int i = 0; i < nodes.Count; i++) {
				var node = nodes[i];
				names[i + 1] = string.IsNullOrEmpty(node.displayName) ? node.guid : node.displayName;
				if (node.guid == nodeGuid.stringValue) current = i + 1;
			}

			int selected = EditorGUILayout.Popup("Room", current, names);
			if (selected != current) {
				nodeGuid.stringValue = selected == 0 ? string.Empty : nodes[selected - 1].guid;
			}
		}
	}
}
