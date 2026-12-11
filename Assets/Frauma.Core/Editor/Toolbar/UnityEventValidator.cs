using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Frauma.Core.Editor {

	public enum EventIssueSeverity { Warning, Error }

	public struct EventIssue {
		public EventIssueSeverity severity;
		public string assetPath;
		public string objectPath;
		public string component;
		public string property;
		public string message;
		public bool isScene;

		public string Describe() => $"{assetPath} :: {objectPath} :: {component}.{property} - {message}";
	}

	public static class UnityEventValidator {

		private const string BuildCheckPref = "Frauma.Core.ValidateUnityEventsOnBuild";

		public static bool ValidateOnBuild {
			get => EditorPrefs.GetBool(BuildCheckPref, true);
			set => EditorPrefs.SetBool(BuildCheckPref, value);
		}

		public static List<EventIssue> ValidateAll(bool fraumaOnly, IEnumerable<string> scenePathFilter = null) {
			var issues = new List<EventIssue>();

			bool InScope(string path) =>
				path.StartsWith("Assets/") &&
				(!fraumaOnly || path.Split('/').Any(f => f.StartsWith("Frauma", StringComparison.OrdinalIgnoreCase)));

			var prefabPaths = AssetDatabase.FindAssets("t:Prefab")
				.Select(AssetDatabase.GUIDToAssetPath)
				.Where(InScope)
				.Distinct()
				.OrderBy(p => p)
				.ToArray();

			var scenePaths = (scenePathFilter ?? AssetDatabase.FindAssets("t:Scene").Select(AssetDatabase.GUIDToAssetPath))
				.Where(InScope)
				.Distinct()
				.OrderBy(p => p)
				.ToArray();

			int total = Mathf.Max(1, prefabPaths.Length + scenePaths.Length);
			int done = 0;

			try {
				foreach (var path in prefabPaths) {
					if (EditorUtility.DisplayCancelableProgressBar("Validating UnityEvents", path, (float)done / total)) break;
					done++;

					var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
					if (root == null) continue;

					foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
						CollectFromGameObject(t.gameObject, path, isScene: false, issues);
					}
				}

				var alreadyOpen = new HashSet<string>();
				for (int i = 0; i < SceneManager.sceneCount; i++) {
					alreadyOpen.Add(SceneManager.GetSceneAt(i).path);
				}

				foreach (var path in scenePaths) {
					if (EditorUtility.DisplayCancelableProgressBar("Validating UnityEvents", path, (float)done / total)) break;
					done++;

					bool wasOpen = alreadyOpen.Contains(path);
					Scene scene;

					if (wasOpen) {
						scene = SceneManager.GetSceneByPath(path);
					}
					else {
						try {
							scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
						}
						catch (Exception e) {
							Debug.LogWarning($"[UnityEventValidator] Could not open {path}: {e.Message}");
							continue;
						}
					}

					if (scene.IsValid() && scene.isLoaded) {
						foreach (var root in scene.GetRootGameObjects()) {
							foreach (var t in root.GetComponentsInChildren<Transform>(true)) {
								CollectFromGameObject(t.gameObject, path, isScene: true, issues);
							}
						}
					}

					if (!wasOpen && scene.IsValid()) {
						EditorSceneManager.CloseScene(scene, true);
					}
				}
			}
			finally {
				EditorUtility.ClearProgressBar();
			}

			return issues;
		}

		private static void CollectFromGameObject(GameObject go, string assetPath, bool isScene, List<EventIssue> issues) {
			var components = go.GetComponents<Component>();
			string objectPath = HierarchyPath(go.transform);

			for (int i = 0; i < components.Length; i++) {
				var component = components[i];

				if (component == null) {
					issues.Add(new EventIssue {
						severity = EventIssueSeverity.Error,
						assetPath = assetPath,
						objectPath = objectPath,
						component = $"<missing script at index {i}>",
						property = "-",
						message = "Missing script. Any UnityEvents it held are unrecoverable.",
						isScene = isScene
					});
					continue;
				}

				CollectFromComponent(component, assetPath, objectPath, isScene, issues);
			}
		}

		private static void CollectFromComponent(Component component, string assetPath, string objectPath, bool isScene, List<EventIssue> issues) {
			using var so = new SerializedObject(component);
			var prop = so.GetIterator();

			// Descending only into Generic properties keeps us out of leaf data while still recursing
			// through nested structs, arrays and lists - which is how we reach the UnityEvents buried
			// inside things like SplineMarker's SplineEvent struct.
			bool enterChildren = true;
			while (prop.Next(enterChildren)) {
				enterChildren = prop.propertyType == SerializedPropertyType.Generic;

				if (prop.name != "m_PersistentCalls") continue;

				var calls = prop.FindPropertyRelative("m_Calls");
				if (calls == null || !calls.isArray) continue;

				string eventPath = TrimEventPath(prop.propertyPath);

				for (int i = 0; i < calls.arraySize; i++) {
					var call = calls.GetArrayElementAtIndex(i);
					InspectCall(call, component, assetPath, objectPath, $"{eventPath}[{i}]", isScene, issues);
				}

				enterChildren = false;
			}
		}

		private static void InspectCall(SerializedProperty call, Component component, string assetPath,
			string objectPath, string property, bool isScene, List<EventIssue> issues) {

			var targetProp = call.FindPropertyRelative("m_Target");
			var typeNameProp = call.FindPropertyRelative("m_TargetAssemblyTypeName");
			var methodProp = call.FindPropertyRelative("m_MethodName");
			var stateProp = call.FindPropertyRelative("m_CallState");

			var target = targetProp?.objectReferenceValue;
			string declaredTypeName = typeNameProp?.stringValue ?? string.Empty;
			string methodName = methodProp?.stringValue ?? string.Empty;
			// 0 = Off, 1 = EditorAndRuntime, 2 = RuntimeOnly
			bool callDisabled = stateProp != null && stateProp.enumValueIndex == 0;
			string suffix = callDisabled ? " (call state is Off)" : string.Empty;

			void Add(EventIssueSeverity severity, string message) {
				issues.Add(new EventIssue {
					severity = severity,
					assetPath = assetPath,
					objectPath = objectPath,
					component = component.GetType().Name,
					property = property,
					message = message + suffix,
					isScene = isScene
				});
			}

			bool hasTarget = target != null;
			bool hasMethod = !string.IsNullOrEmpty(methodName);
			bool hasDeclaredType = !string.IsNullOrEmpty(declaredTypeName);

			if (!hasTarget && !hasMethod && !hasDeclaredType) {
				Add(EventIssueSeverity.Warning, "Empty listener slot (no target, no method).");
				return;
			}

			// No target, but a call is recorded. In a scene that means the reference was lost. In a
			// prefab asset it is usually legitimate: prefabs cannot store references to scene objects,
			// so instances supply the target through a prefab override. Still check the method, which
			// is verifiable either way and is where renames actually bite.
			if (!hasTarget) {
				var recordedType = ResolveType(declaredTypeName);

				if (recordedType != null && hasMethod && !HasMethod(recordedType, methodName)) {
					Add(EventIssueSeverity.Error,
						$"Method '{methodName}' not found on recorded type '{recordedType.Name}'. " +
						"Renamed or removed - this listener can never fire, however its target is supplied.");
					return;
				}

				if (isScene) {
					Add(EventIssueSeverity.Error,
						$"Target is missing, but a call to '{(hasMethod ? methodName : "?")}' on " +
						$"'{ShortTypeName(declaredTypeName)}' is still recorded. This listener will never fire.");
				}
				else {
					Add(EventIssueSeverity.Warning,
						$"No target stored for '{ShortTypeName(declaredTypeName)}.{(hasMethod ? methodName : "?")}'. " +
						"Normal if scene instances override it - broken if they do not.");
				}
				return;
			}

			if (!hasMethod) {
				Add(EventIssueSeverity.Warning,
					$"Target '{target.name}' is assigned but no method is selected. This listener does nothing.");
				return;
			}

			var declaredType = ResolveType(declaredTypeName);
			var actualType = target.GetType();

			if (declaredType != null) {
				if (HasMethod(declaredType, methodName)) return;

				Add(EventIssueSeverity.Error,
					$"Method '{methodName}' not found on '{declaredType.Name}' (target '{target.name}'). " +
					"Renamed or removed - this listener silently does nothing.");
				return;
			}

			if (HasMethod(actualType, methodName)) {
				Add(EventIssueSeverity.Warning,
					$"Recorded type '{ShortTypeName(declaredTypeName)}' could not be resolved, though " +
					$"'{methodName}' exists on '{actualType.Name}'. Re-assign this listener to refresh it.");
				return;
			}

			Add(EventIssueSeverity.Error,
				$"Neither type '{ShortTypeName(declaredTypeName)}' nor method '{methodName}' could be resolved " +
				$"(target '{target.name}'). This listener will never fire.");
		}

		private static bool HasMethod(Type type, string methodName) {
			// GetMethods rather than GetMethod: overloads would throw AmbiguousMatchException, and for
			// dynamic-mode calls we only care that a method by that name exists at all.
			const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
				| BindingFlags.Static | BindingFlags.DeclaredOnly;

			for (var t = type; t != null; t = t.BaseType) {
				if (t.GetMethods(flags).Any(m => m.Name == methodName)) return true;
			}
			return false;
		}

		private static Type ResolveType(string assemblyQualifiedName) {
			if (string.IsNullOrEmpty(assemblyQualifiedName)) return null;

			var direct = Type.GetType(assemblyQualifiedName, throwOnError: false);
			if (direct != null) return direct;

			// Assembly may have been renamed; fall back to a name-only sweep. UnityEvent targets are
			// always UnityEngine.Objects, so TypeCache covers every candidate without touching
			// AppDomain assemblies (which may be unloaded).
			string bare = ShortTypeName(assemblyQualifiedName);
			foreach (var type in TypeCache.GetTypesDerivedFrom<UnityEngine.Object>()) {
				if (type.FullName == bare) return type;
			}
			return null;
		}

		private static string ShortTypeName(string assemblyQualifiedName) {
			if (string.IsNullOrEmpty(assemblyQualifiedName)) return "?";
			int comma = assemblyQualifiedName.IndexOf(',');
			return comma < 0 ? assemblyQualifiedName : assemblyQualifiedName.Substring(0, comma).Trim();
		}

		private static string TrimEventPath(string propertyPath) {
			const string tail = ".m_PersistentCalls";
			return propertyPath.EndsWith(tail)
				? propertyPath.Substring(0, propertyPath.Length - tail.Length)
				: propertyPath;
		}

		private static string HierarchyPath(Transform t) {
			var stack = new Stack<string>();
			while (t != null) {
				stack.Push(t.name);
				t = t.parent;
			}
			return string.Join("/", stack);
		}

		public class BuildCheck : IPreprocessBuildWithReport {
			public int callbackOrder => 0;

			public void OnPreprocessBuild(BuildReport report) {
				if (!ValidateOnBuild) return;

				var buildScenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path);
				var issues = ValidateAll(fraumaOnly: false, scenePathFilter: buildScenes);
				var errors = issues.Where(i => i.severity == EventIssueSeverity.Error).ToList();

				foreach (var issue in errors) {
					Debug.LogError($"[UnityEventValidator] {issue.Describe()}");
				}

				if (errors.Count > 0) {
					throw new BuildFailedException(
						$"{errors.Count} broken UnityEvent listener(s) found. See the Console, or run " +
						"Frauma/Core/Validate UnityEvents. Disable this gate under Frauma/Core/Validate UnityEvents On Build.");
				}
			}
		}
	}

	public class UnityEventValidatorWindow : EditorWindow {

		private List<EventIssue> issues = new List<EventIssue>();
		private Vector2 scrollPos;
		private bool fraumaOnly = true;
		private bool showWarnings = true;
		private bool hasScanned;

		[MenuItem("Frauma/Core/Validate UnityEvents")]
		public static void ShowWindow() {
			GetWindow<UnityEventValidatorWindow>("UnityEvent Validator");
		}

		[MenuItem("Frauma/Core/Validate UnityEvents On Build")]
		private static void ToggleBuildCheck() {
			UnityEventValidator.ValidateOnBuild = !UnityEventValidator.ValidateOnBuild;
		}

		[MenuItem("Frauma/Core/Validate UnityEvents On Build", true)]
		private static bool ToggleBuildCheckValidate() {
			Menu.SetChecked("Frauma/Core/Validate UnityEvents On Build", UnityEventValidator.ValidateOnBuild);
			return true;
		}

		private void OnGUI() {
			EditorGUILayout.LabelField("UnityEvent Listener Validation", EditorStyles.boldLabel);
			EditorGUILayout.LabelField(
				"Finds inspector-wired listeners whose target or method no longer resolves.",
				EditorStyles.wordWrappedMiniLabel);
			EditorGUILayout.Space();

			fraumaOnly = EditorGUILayout.Toggle("Frauma Folders Only", fraumaOnly);
			showWarnings = EditorGUILayout.Toggle("Show Warnings", showWarnings);

			EditorGUILayout.Space();

			if (GUILayout.Button("Scan Scenes & Prefabs", GUILayout.Height(28))) {
				if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) {
					issues = UnityEventValidator.ValidateAll(fraumaOnly);
					hasScanned = true;
				}
			}

			EditorGUILayout.Space();

			if (!hasScanned) {
				EditorGUILayout.HelpBox("Scenes are opened additively during the scan and closed again afterwards.", MessageType.Info);
				return;
			}

			int errorCount = issues.Count(i => i.severity == EventIssueSeverity.Error);
			int warningCount = issues.Count - errorCount;

			if (errorCount == 0 && warningCount == 0) {
				EditorGUILayout.HelpBox("No issues found. Every wired listener resolves.", MessageType.Info);
				return;
			}

			EditorGUILayout.HelpBox(
				$"{errorCount} error(s), {warningCount} warning(s).",
				errorCount > 0 ? MessageType.Error : MessageType.Warning);

			var shown = issues
				.Where(i => showWarnings || i.severity == EventIssueSeverity.Error)
				.OrderBy(i => i.severity == EventIssueSeverity.Error ? 0 : 1)
				.ThenBy(i => i.assetPath)
				.ToList();

			scrollPos = EditorGUILayout.BeginScrollView(scrollPos);

			string lastAsset = null;
			foreach (var issue in shown) {
				if (issue.assetPath != lastAsset) {
					EditorGUILayout.Space(6);
					EditorGUILayout.LabelField(issue.assetPath, EditorStyles.boldLabel);
					lastAsset = issue.assetPath;
				}

				EditorGUILayout.BeginVertical(EditorStyles.helpBox);

				EditorGUILayout.BeginHorizontal();
				var icon = issue.severity == EventIssueSeverity.Error ? "console.erroricon.sml" : "console.warnicon.sml";
				GUILayout.Label(EditorGUIUtility.IconContent(icon), GUILayout.Width(20));
				EditorGUILayout.LabelField(issue.objectPath, EditorStyles.miniBoldLabel);
				if (GUILayout.Button("Select", GUILayout.Width(60))) {
					Select(issue);
				}
				EditorGUILayout.EndHorizontal();

				EditorGUILayout.LabelField($"{issue.component}.{issue.property}", EditorStyles.miniLabel);
				EditorGUILayout.LabelField(issue.message, EditorStyles.wordWrappedMiniLabel);

				EditorGUILayout.EndVertical();
			}

			EditorGUILayout.EndScrollView();
		}

		private static void Select(EventIssue issue) {
			if (issue.isScene) {
				if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

				var scene = SceneManager.GetSceneByPath(issue.assetPath);
				if (!scene.isLoaded) {
					scene = EditorSceneManager.OpenScene(issue.assetPath, OpenSceneMode.Additive);
				}

				var parts = issue.objectPath.Split('/');
				var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == parts[0]);
				if (root == null) return;

				var target = parts.Length == 1
					? root.transform
					: root.transform.Find(string.Join("/", parts.Skip(1)));

				if (target != null) {
					Selection.activeGameObject = target.gameObject;
					EditorGUIUtility.PingObject(target.gameObject);
				}
				return;
			}

			var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(issue.assetPath);
			if (prefab != null) {
				Selection.activeObject = prefab;
				EditorGUIUtility.PingObject(prefab);
			}
		}
	}
}
