using UnityEngine;
using UnityEngine.Animations.Rigging;
using UnityEditor;

namespace Frauma.Core.Editor {
	public class RigHelper : EditorWindow {

		float dampPosition = 0.3f;

		[MenuItem("Frauma/Swarm/RigHelper")]
		public static void OpenWindow() {
			GetWindow<RigHelper>("RigHelper");
		}

		void OnGUI() {

			dampPosition = EditorGUILayout.Slider("Damp Position", dampPosition, 0, 1);
			if (GUILayout.Button("Change Damp Position")) {
				ChangePositionValue();
			}
			if (GUILayout.Button("Create Rig")) {
				CreateRig();
				ChangePositionValue();
			}
		}

		void CreateRig() {

			Transform GetJoint(Transform parent) {
				int i = 0;
				Transform ret = parent.GetChild(i);
				while (!ret.name.Contains("joint")) {
					i++;
					ret = parent.GetChild(i);
				}
				return ret;
			}

			GameObject go = Selection.activeGameObject;
			RigBuilder builder = go.AddComponent<RigBuilder>();
			Rig rig = go.AddComponent<Rig>();
			builder.layers.Add(new RigLayer(rig));

			Transform parent = go.transform;
			Transform child = GetJoint(parent);

			while (child) {
				var dt = child.gameObject.AddComponent<DampedTransform>();
				dt.data.sourceObject = parent;
				dt.data.constrainedObject = child;

				parent = child;
				if (parent.childCount != 0) {
					child = GetJoint(parent);
				}
				else {
					child = null;
				}
			}
		}

		void ChangePositionValue() {
			DampedTransform[] arr = Selection.activeGameObject.GetComponentsInChildren<DampedTransform>();
			foreach (DampedTransform dt in arr) {
				dt.data.dampPosition = dampPosition;
			}
		}

	}
}