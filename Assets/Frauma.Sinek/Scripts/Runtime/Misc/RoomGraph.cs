using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {

	/// <include file='Docs/docs.xml' path='docs/member[@name="RoomGraph"]/*'/>
	[CreateAssetMenu(fileName = "Room Graph", menuName = "Frauma/Sinek/Room Graph")]
	public class RoomGraph : ScriptableObject {

		// Which side of a node a connection leaves from / arrives at. Editor layout only;
		// the runtime treats every edge as undirected adjacency and ignores the sides.
		public enum PortSide {
			Left,
			Right,
			Top,
			Bottom
		}

		[Serializable]
		public class Node {
			public string guid;
			public string displayName;
			public Vector2 editorPosition;

			[Tooltip("World-space 3D bounds of this room, used for export/plotting.")]
			public Vector3 boundsCenter;
			public Vector3 boundsSize = Vector3.one;

#if UNITY_EDITOR
			// Editor-only authoring aid shown in the Room Graph window. Guarded so it is stripped from
			// player builds - the texture is never serialized into the SO at runtime and never ships.
			public Texture2D thumbnail;
#endif
		}

		[Serializable]
		public class Edge {
			// a is the output end (Right/Bottom side), b is the input end (Left/Top side).
			public string a;
			public PortSide aSide = PortSide.Right;
			public string b;
			public PortSide bSide = PortSide.Left;
		}

		public List<Node> nodes = new();
		public List<Edge> edges = new();
		public string firstRoomGuid;

		private Dictionary<string, Node> nodeLookup;
		private Dictionary<string, List<string>> adjacency;

		public void Build() {
			nodeLookup = new Dictionary<string, Node>(nodes.Count);
			adjacency = new Dictionary<string, List<string>>(nodes.Count);

			foreach (var node in nodes) {
				if (node == null || string.IsNullOrEmpty(node.guid)) continue;
				nodeLookup[node.guid] = node;
				if (!adjacency.ContainsKey(node.guid)) adjacency[node.guid] = new List<string>();
			}

			foreach (var edge in edges) {
				if (edge == null) continue;
				AddAdjacency(edge.a, edge.b);
				AddAdjacency(edge.b, edge.a);
			}
		}

		private void AddAdjacency(string from, string to) {
			if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return;
			if (!adjacency.TryGetValue(from, out var list)) {
				list = new List<string>();
				adjacency[from] = list;
			}
			if (!list.Contains(to)) list.Add(to);
		}

		public bool TryGetNode(string guid, out Node node) {
			if (nodeLookup == null) Build();
			return nodeLookup.TryGetValue(guid ?? string.Empty, out node);
		}

		public IReadOnlyList<string> Neighbors(string guid) {
			if (adjacency == null) Build();
			return adjacency.TryGetValue(guid ?? string.Empty, out var list) ? list : Array.Empty<string>();
		}
	}
}
