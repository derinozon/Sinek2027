using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	/// <include file='Docs/docs.xml' path='docs/member[@name="RoomOcclusion"]/*'/>
	[System.Serializable]
	public class RoomOcclusion {

		public enum CullingMode {
			CurrentOnly,
			CurrentAndNeighbors
		}

		[Tooltip("Render only the current room, or the current room plus its neighbors.")]
		public CullingMode cullingMode = CullingMode.CurrentAndNeighbors;

		private RoomGraph graph;
		private string currentRoom;
		private readonly HashSet<string> visible = new();
		private readonly Dictionary<string, Room> bindings = new();

		public void Initialize(RoomGraph roomGraph) {
			graph = roomGraph;
			if (graph == null) {
				Debug.LogWarning("RoomOcclusion has no RoomGraph assigned.");
				return;
			}

			graph.Build();
			CollectBindings();

			foreach (var binding in bindings.Values) {
				binding.SetContentActive(false);
			}

			EnterRoom(graph.firstRoomGuid);
		}

		public void EnterRoom(string roomGuid) {
			if (string.IsNullOrEmpty(roomGuid) || currentRoom == roomGuid) return;
			currentRoom = roomGuid;
			Recompute();
		}

		public void ExitRoom(string roomGuid) {
			if (currentRoom != roomGuid) return;
			currentRoom = null;
			Recompute();
		}

		private void CollectBindings() {
			bindings.Clear();
			var found = Object.FindObjectsByType<Room>(FindObjectsInactive.Include);
			foreach (var binding in found) {
				if (binding == null || string.IsNullOrEmpty(binding.NodeGuid)) continue;
				bindings[binding.NodeGuid] = binding;
			}
		}

		private void Recompute() {
			visible.Clear();

			if (!string.IsNullOrEmpty(currentRoom)) {
				visible.Add(currentRoom);

				if (cullingMode == CullingMode.CurrentAndNeighbors) {
					var neighbors = graph.Neighbors(currentRoom);
					for (int i = 0; i < neighbors.Count; i++) {
						visible.Add(neighbors[i]);
					}
				}
			}

			foreach (var pair in bindings) {
				pair.Value.SetContentActive(visible.Contains(pair.Key));
			}
		}
	}
}
