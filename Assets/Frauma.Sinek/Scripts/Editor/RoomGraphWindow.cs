using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Frauma.Sinek.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="RoomGraphWindow"]/*'/>
	public class RoomGraphWindow : EditorWindow {

		[SerializeField] private RoomGraph graph;
		private RoomGraphView view;

		[OnOpenAsset]
		public static bool OnOpenAsset(EntityId entityId, int line) {
			if (EditorUtility.EntityIdToObject(entityId) is RoomGraph asset) {
				Open(asset);
				return true;
			}
			return false;
		}

		[MenuItem("Assets/Open Room Graph", true)]
		private static bool ValidateOpenSelected() => Selection.activeObject is RoomGraph;

		[MenuItem("Assets/Open Room Graph")]
		private static void OpenSelected() => Open((RoomGraph)Selection.activeObject);

		public static void Open(RoomGraph graph) {
			var window = GetWindow<RoomGraphWindow>();
			window.titleContent = new GUIContent("Room Graph");
			window.graph = graph;
			window.Rebuild();
		}

		private void OnEnable() {
			if (graph != null) Rebuild();
		}

		private void Rebuild() {
			rootVisualElement.Clear();
			BuildToolbar();

			view = new RoomGraphView(graph) { style = { flexGrow = 1 } };
			rootVisualElement.Add(view);
		}

		private void BuildToolbar() {
			var toolbar = new Toolbar();
			toolbar.Add(new ToolbarButton(() => view?.CreateNode()) { text = "Add Room" });
			toolbar.Add(new ToolbarButton(() => view?.FrameAll()) { text = "Frame All" });
			toolbar.Add(new ToolbarButton(() => EditorGUIUtility.PingObject(graph)) {
				text = graph != null ? graph.name : "<no graph>"
			});
			rootVisualElement.Add(toolbar);
		}
	}

	public class RoomGraphView : GraphView {

		private readonly RoomGraph graph;

		public RoomGraphView(RoomGraph graph) {
			this.graph = graph;

			SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
			this.AddManipulator(new ContentDragger());
			this.AddManipulator(new SelectionDragger());
			this.AddManipulator(new RectangleSelector());

			var grid = new GridBackground();
			Insert(0, grid);
			grid.StretchToParentSize();

			DrawGraph();
			graphViewChanged = OnGraphViewChanged;
		}

		public void CreateNode() {
			var node = new RoomGraph.Node {
				guid = Guid.NewGuid().ToString("N"),
				displayName = "Room",
				editorPosition = new Vector2(200, 200)
			};
			graph.nodes.Add(node);
			EditorUtility.SetDirty(graph);
			CreateNodeView(node);
		}

		public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter) {
			var compatible = new List<Port>();
			ports.ForEach(port => {
				if (port == startPort) return;
				if (port.node == startPort.node) return;
				if (port.direction == startPort.direction) return;
				if (port.orientation != startPort.orientation) return;
				compatible.Add(port);
			});
			return compatible;
		}

		private void DrawGraph() {
			var viewsByGuid = new Dictionary<string, RoomNodeView>();

			foreach (var node in graph.nodes) {
				if (node == null || string.IsNullOrEmpty(node.guid)) continue;
				viewsByGuid[node.guid] = CreateNodeView(node);
			}

			foreach (var edge in graph.edges) {
				if (edge == null) continue;
				if (!viewsByGuid.TryGetValue(edge.a, out var a)) continue;
				if (!viewsByGuid.TryGetValue(edge.b, out var b)) continue;
				var outPort = a.PortFor(edge.aSide);
				var inPort = b.PortFor(edge.bSide);
				if (outPort.direction != Direction.Output || inPort.direction != Direction.Input) continue;
				AddElement(outPort.ConnectTo(inPort));
			}
		}

		private RoomNodeView CreateNodeView(RoomGraph.Node node) {
			var nodeView = new RoomNodeView(node, graph, SetStartRoom);
			nodeView.SetPosition(new Rect(node.editorPosition, new Vector2(200, 150)));
			nodeView.SetStartMarker(graph.firstRoomGuid == node.guid);
			AddElement(nodeView);
			return nodeView;
		}

		private void SetStartRoom(RoomNodeView start) {
			graph.firstRoomGuid = start.data.guid;
			EditorUtility.SetDirty(graph);
			nodes.ForEach(n => {
				if (n is RoomNodeView roomNode) roomNode.SetStartMarker(roomNode == start);
			});
		}

		private GraphViewChange OnGraphViewChanged(GraphViewChange change) {
			if (change.elementsToRemove != null) {
				foreach (var element in change.elementsToRemove) {
					if (element is RoomNodeView nodeView) {
						graph.nodes.Remove(nodeView.data);
						graph.edges.RemoveAll(e => e.a == nodeView.data.guid || e.b == nodeView.data.guid);
						if (graph.firstRoomGuid == nodeView.data.guid) graph.firstRoomGuid = string.Empty;
					}
					else if (element is Edge edge) {
						RemoveEdge(edge);
					}
				}
			}

			if (change.edgesToCreate != null) {
				foreach (var edge in change.edgesToCreate) {
					AddEdge(edge);
				}
			}

			if (change.movedElements != null) {
				foreach (var element in change.movedElements) {
					if (element is RoomNodeView nodeView) {
						nodeView.data.editorPosition = nodeView.GetPosition().position;
					}
				}
			}

			EditorUtility.SetDirty(graph);
			return change;
		}

		private void AddEdge(Edge edge) {
			var outView = edge.output?.node as RoomNodeView;
			var inView = edge.input?.node as RoomNodeView;
			if (outView == null || inView == null) return;

			var a = outView.data;
			var b = inView.data;
			if (graph.edges.Any(e => (e.a == a.guid && e.b == b.guid) || (e.a == b.guid && e.b == a.guid))) return;

			graph.edges.Add(new RoomGraph.Edge {
				a = a.guid,
				aSide = outView.SideOf(edge.output),
				b = b.guid,
				bSide = inView.SideOf(edge.input)
			});
		}

		private void RemoveEdge(Edge edge) {
			var a = (edge.output?.node as RoomNodeView)?.data;
			var b = (edge.input?.node as RoomNodeView)?.data;
			if (a == null || b == null) return;
			graph.edges.RemoveAll(e => (e.a == a.guid && e.b == b.guid) || (e.a == b.guid && e.b == a.guid));
		}
	}

	public class RoomNodeView : Node {

		public readonly RoomGraph.Node data;

		private readonly Dictionary<RoomGraph.PortSide, Port> ports = new();
		private readonly Label startMarker;
		private readonly Action<RoomNodeView> onSetStart;

		public RoomNodeView(RoomGraph.Node data, RoomGraph graph, Action<RoomNodeView> onSetStart) {
			this.data = data;
			viewDataKey = data.guid;
			title = string.IsNullOrEmpty(data.displayName) ? "Room" : data.displayName;

			style.width = 200;
			style.maxWidth = 200;

			var left = MakePort(RoomGraph.PortSide.Left, Orientation.Horizontal, Direction.Input);
			inputContainer.Add(left);

			var right = MakePort(RoomGraph.PortSide.Right, Orientation.Horizontal, Direction.Output);
			outputContainer.Add(right);

			var top = MakePort(RoomGraph.PortSide.Top, Orientation.Vertical, Direction.Input);
			top.style.alignSelf = Align.Center;
			mainContainer.Insert(0, top);

			var bottom = MakePort(RoomGraph.PortSide.Bottom, Orientation.Vertical, Direction.Output);
			bottom.style.alignSelf = Align.Center;

			var nameField = new TextField("Name") { value = data.displayName };
			nameField.RegisterValueChangedCallback(evt => {
				data.displayName = evt.newValue;
				title = evt.newValue;
				EditorUtility.SetDirty(graph);
			});
			mainContainer.Add(nameField);

			var preview = new Image { scaleMode = ScaleMode.ScaleToFit, image = data.thumbnail };
			preview.style.width = 180;
			preview.style.height = 100;
			preview.style.display = data.thumbnail != null ? DisplayStyle.Flex : DisplayStyle.None;

			var thumbnailField = new ObjectField("Thumbnail") {
				objectType = typeof(Texture2D),
				allowSceneObjects = false,
				value = data.thumbnail
			};
			thumbnailField.RegisterValueChangedCallback(evt => {
				data.thumbnail = evt.newValue as Texture2D;
				preview.image = data.thumbnail;
				preview.style.display = data.thumbnail != null ? DisplayStyle.Flex : DisplayStyle.None;
				EditorUtility.SetDirty(graph);
			});
			mainContainer.Add(thumbnailField);
			mainContainer.Add(preview);

			startMarker = new Label("★ Start Room");
			startMarker.style.display = DisplayStyle.None;
			mainContainer.Add(startMarker);

			mainContainer.Add(bottom);

			this.onSetStart = onSetStart;

			RefreshExpandedState();
			RefreshPorts();
		}

		public Port PortFor(RoomGraph.PortSide side) => ports[side];

		public RoomGraph.PortSide SideOf(Port port) {
			foreach (var pair in ports) {
				if (pair.Value == port) return pair.Key;
			}
			return RoomGraph.PortSide.Left;
		}

		private Port MakePort(RoomGraph.PortSide side, Orientation orientation, Direction direction) {
			var port = InstantiatePort(orientation, direction, Port.Capacity.Multi, typeof(bool));
			port.portName = "";
			ports[side] = port;
			return port;
		}

		public void SetStartMarker(bool isStart) {
			startMarker.style.display = isStart ? DisplayStyle.Flex : DisplayStyle.None;
		}

		public override void BuildContextualMenu(ContextualMenuPopulateEvent evt) {
			evt.menu.AppendAction("Set as Start Room", _ => onSetStart?.Invoke(this));
			base.BuildContextualMenu(evt);
		}
	}
}
