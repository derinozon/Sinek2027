using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeModifier"]/*'/>
	[ExecuteAlways]
	[DisallowMultipleComponent]
	[RequireComponent(typeof(MeshFilter))]
	public class LatticeModifier : MonoBehaviour {
		public enum UpdateMode { Manual, WhenVisible, Always }
		public enum ApplyMethod { Position, PositionNormalTangent }
		public enum MaskMode { None, VertexRed, VertexGreen, VertexBlue, VertexAlpha }

		private const int BatchSize = 64;

		public Lattice[] lattices;
		public UpdateMode updateMode = UpdateMode.Always;
		public ApplyMethod applyMethod = ApplyMethod.PositionNormalTangent;
		public MaskMode maskMode = MaskMode.None;
		[Range(0f, 1f)] public float strength = 1f;
		public bool global;
		[Min(0f)] public float falloff;
		[SerializeField] private Mesh originalMesh;

		private MeshFilter filter;
		private Renderer meshRenderer;
		private Mesh workingMesh;
		private Mesh skippedMesh;
		private bool hasNormals;
		private bool hasTangents;
		private bool hasColors;
		private bool normalsDeformed;
		private bool warnedMissingColors;
		private bool updateRequested;

		private NativeArray<float3> restPositions;
		private NativeArray<float3> restNormals;
		private NativeArray<float4> restTangents;
		private NativeArray<float4> colors;
		private NativeArray<float3> positions;
		private NativeArray<float3> normals;
		private NativeArray<float4> tangents;

		private AppliedLattice[] applied = new AppliedLattice[0];
		private float appliedStrength;
		private MaskMode appliedMask;
		private ApplyMethod appliedMethod;
		private bool appliedGlobal;
		private float appliedFalloff;

		private struct AppliedLattice {
			public Lattice lattice;
			public bool active;
			public int version;
			public Matrix4x4 toLattice;
		}

		void OnEnable() {
			filter = GetComponent<MeshFilter>();
			meshRenderer = GetComponent<Renderer>();

			Mesh source = filter.sharedMesh;
			if (source == null || (source.hideFlags & HideFlags.DontSave) != 0)
				source = originalMesh;
			Setup(source);
		}

		void OnDisable() {
			Release();
		}

		void LateUpdate() {
			Mesh current = filter.sharedMesh;
			if (current != workingMesh && current != skippedMesh) {
				Release();
				Setup(current);
			}
			if (workingMesh == null)
				return;

			if (Application.isPlaying) {
				if (updateMode == UpdateMode.Manual && !updateRequested)
					return;
				if (updateMode == UpdateMode.WhenVisible && meshRenderer != null && !meshRenderer.isVisible)
					return;
			}

			bool changed = SettingsChanged() | LatticesChanged();
			if (!changed && !updateRequested)
				return;

			updateRequested = false;
			Deform();
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="LatticeModifier.RequestUpdate"]/*'/>
		public void RequestUpdate() {
			updateRequested = true;
		}

		void Setup(Mesh source) {
			skippedMesh = filter.sharedMesh;
			if (source == null)
				return;

			if (!IsSourceMesh(source)) {
				Debug.LogWarning($"[LatticeModifier] '{source.name}' on {name} is not a mesh asset, so it is not deformed. Assign the original mesh asset to the MeshFilter.", this);
				return;
			}
			if (!source.isReadable) {
				Debug.LogError($"[LatticeModifier] Mesh '{source.name}' on {name} is not readable. Enable Read/Write in its import settings, then re-enable the modifier.", this);
				return;
			}

			skippedMesh = null;
			originalMesh = source;
			using (Mesh.MeshDataArray dataArray = Mesh.AcquireReadOnlyMeshData(source)) {
				Mesh.MeshData data = dataArray[0];
				int count = data.vertexCount;
				restPositions = new NativeArray<float3>(count, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
				restNormals = new NativeArray<float3>(count, Allocator.Persistent);
				restTangents = new NativeArray<float4>(count, Allocator.Persistent);
				colors = new NativeArray<float4>(count, Allocator.Persistent);
				data.GetVertices(restPositions.Reinterpret<Vector3>());
				hasNormals = data.HasVertexAttribute(VertexAttribute.Normal);
				if (hasNormals)
					data.GetNormals(restNormals.Reinterpret<Vector3>());
				hasTangents = data.HasVertexAttribute(VertexAttribute.Tangent);
				if (hasTangents)
					data.GetTangents(restTangents.Reinterpret<Vector4>());
				hasColors = data.HasVertexAttribute(VertexAttribute.Color);
				if (hasColors)
					data.GetColors(colors.Reinterpret<Color>());
			}
			positions = new NativeArray<float3>(restPositions, Allocator.Persistent);
			normals = new NativeArray<float3>(restNormals, Allocator.Persistent);
			tangents = new NativeArray<float4>(restTangents, Allocator.Persistent);

			workingMesh = Instantiate(source);
			workingMesh.name = source.name + " (Lattice)";
			workingMesh.hideFlags = HideFlags.DontSave;
			workingMesh.MarkDynamic();
			filter.sharedMesh = workingMesh;

			normalsDeformed = false;
			warnedMissingColors = false;
			updateRequested = true;
#if UNITY_EDITOR
			if (!Application.isPlaying)
				EditorApplication.QueuePlayerLoopUpdate();
#endif
		}

		void Release() {
			if (workingMesh != null) {
				if (filter != null && filter.sharedMesh == workingMesh)
					filter.sharedMesh = originalMesh;
				if (Application.isPlaying)
					Destroy(workingMesh);
				else
					DestroyImmediate(workingMesh);
				workingMesh = null;
			}

			Dispose(ref restPositions);
			Dispose(ref restNormals);
			Dispose(ref restTangents);
			Dispose(ref colors);
			Dispose(ref positions);
			Dispose(ref normals);
			Dispose(ref tangents);
		}

		void Deform() {
			bool deformNormals = applyMethod == ApplyMethod.PositionNormalTangent && (hasNormals || hasTangents);
			NativeArray<float3>.Copy(restPositions, positions);
			if (deformNormals) {
				NativeArray<float3>.Copy(restNormals, normals);
				NativeArray<float4>.Copy(restTangents, tangents);
			}

			Matrix4x4 localToWorld = transform.localToWorldMatrix;
			Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
			int count = positions.Length;
			JobHandle handle = default;
			for (int i = 0; i < applied.Length; i++) {
				if (!applied[i].active)
					continue;

				Lattice lattice = applied[i].lattice;
				Transform latticeTransform = lattice.transform;
				Vector3Int resolution = lattice.Resolution;
				handle = new LatticeDeformJob {
					offsets = lattice.GetNativeOffsets(),
					resolution = new int3(resolution.x, resolution.y, resolution.z),
					size = lattice.Size,
					interpolation = lattice.Interpolation,
					global = global,
					falloff = falloff,
					toLattice = latticeTransform.worldToLocalMatrix * localToWorld,
					fromLattice = worldToLocal * latticeTransform.localToWorldMatrix,
					deformNormals = deformNormals,
					positions = positions,
					normals = normals,
					tangents = tangents
				}.Schedule(count, BatchSize, handle);
			}

			if (maskMode != MaskMode.None && !hasColors && !warnedMissingColors) {
				Debug.LogWarning($"[LatticeModifier] Mesh '{originalMesh.name}' on {name} has no vertex colours, so the {maskMode} mask is ignored.", this);
				warnedMissingColors = true;
			}
			int channel = maskMode == MaskMode.None || !hasColors ? -1 : (int)maskMode - 1;
			if (strength < 1f || channel >= 0) {
				handle = new LatticeBlendJob {
					restPositions = restPositions,
					restNormals = restNormals,
					restTangents = restTangents,
					colors = colors,
					strength = strength,
					channel = channel,
					deformNormals = deformNormals,
					positions = positions,
					normals = normals,
					tangents = tangents
				}.Schedule(count, BatchSize, handle);
			}
			handle.Complete();

			workingMesh.SetVertices(positions);
			if (deformNormals) {
				if (hasNormals)
					workingMesh.SetNormals(normals);
				if (hasTangents)
					workingMesh.SetTangents(tangents);
			}
			else if (normalsDeformed) {
				if (hasNormals)
					workingMesh.SetNormals(restNormals);
				if (hasTangents)
					workingMesh.SetTangents(restTangents);
			}
			normalsDeformed = deformNormals;
		}

		bool SettingsChanged() {
			bool changed = strength != appliedStrength || maskMode != appliedMask || applyMethod != appliedMethod || global != appliedGlobal || falloff != appliedFalloff;
			appliedStrength = strength;
			appliedMask = maskMode;
			appliedMethod = applyMethod;
			appliedGlobal = global;
			appliedFalloff = falloff;
			return changed;
		}

		bool LatticesChanged() {
			int count = lattices == null ? 0 : lattices.Length;
			bool changed = false;
			if (applied.Length != count) {
				applied = new AppliedLattice[count];
				changed = true;
			}

			Matrix4x4 localToWorld = transform.localToWorldMatrix;
			for (int i = 0; i < count; i++) {
				Lattice lattice = lattices[i];
				bool active = lattice != null && lattice.isActiveAndEnabled;
				int version = active ? lattice.Version : 0;
				Matrix4x4 toLattice = active ? lattice.transform.worldToLocalMatrix * localToWorld : Matrix4x4.identity;
				ref AppliedLattice state = ref applied[i];
				if (state.active == active && ReferenceEquals(state.lattice, lattice) && state.version == version && state.toLattice == toLattice)
					continue;

				state.lattice = lattice;
				state.active = active;
				state.version = version;
				state.toLattice = toLattice;
				changed = true;
			}
			return changed;
		}

		static bool IsSourceMesh(Mesh mesh) {
#if UNITY_EDITOR
			if (!EditorUtility.IsPersistent(mesh))
				return false;
#endif
			return (mesh.hideFlags & HideFlags.DontSave) == 0;
		}

		static void Dispose<T>(ref NativeArray<T> array) where T : struct {
			if (array.IsCreated)
				array.Dispose();
		}
	}
}
