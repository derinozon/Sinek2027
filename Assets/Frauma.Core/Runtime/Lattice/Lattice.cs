using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice"]/*'/>
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public class Lattice : MonoBehaviour {
		public enum InterpolationMode { LinearSharp, LinearSmooth, Cubic }

		public const int MinResolution = 2;
		public const int MaxResolution = 16;
		private const float MinSize = 0.0001f;

		private static readonly Color gridColor = new Color(1f, 0.55f, 0.1f);
		private static readonly Color restColor = new Color(1f, 1f, 1f, 0.25f);

		[SerializeField] private Vector3 size = Vector3.one;
		[SerializeField] private Vector3Int resolution = new Vector3Int(3, 3, 3);
		[SerializeField] private InterpolationMode interpolation = InterpolationMode.LinearSharp;
		[SerializeField, HideInInspector] private Vector3[] offsets = new Vector3[27];
		[SerializeField, HideInInspector] private Vector3Int offsetsResolution = new Vector3Int(3, 3, 3);

		private int version;
		private NativeArray<float3> nativeOffsets;
		private int nativeVersion;

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.Size"]/*'/>
		public Vector3 Size {
			get => size;
			set {
				size = Vector3.Max(value, Vector3.one * MinSize);
				version++;
			}
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.Interpolation"]/*'/>
		public InterpolationMode Interpolation {
			get => interpolation;
			set {
				interpolation = value;
				version++;
			}
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.Resolution"]/*'/>
		public Vector3Int Resolution => resolution;

		internal int Version => version;

		void OnValidate() {
			size = Vector3.Max(size, Vector3.one * MinSize);
			resolution = ClampResolution(resolution);
			if (offsets == null || offsets.Length != HandleCount(offsetsResolution)) {
				offsets = new Vector3[HandleCount(resolution)];
				offsetsResolution = resolution;
			}
			else if (offsetsResolution != resolution) {
				ResampleOffsets();
			}
			version++;
		}

		void OnDisable() {
			if (nativeOffsets.IsCreated)
				nativeOffsets.Dispose();
		}

		void OnDrawGizmos() {
			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = gridColor;
			Vector3 cells = resolution - Vector3Int.one;
			Vector3 cube = Vector3.one * (Mathf.Min(size.x / cells.x, Mathf.Min(size.y / cells.y, size.z / cells.z)) * 0.08f);
			for (int z = 0; z < resolution.z; z++) {
				for (int y = 0; y < resolution.y; y++) {
					for (int x = 0; x < resolution.x; x++) {
						Vector3 handle = HandlePosition(x, y, z);
						Gizmos.DrawCube(handle, cube);
						if (x + 1 < resolution.x)
							Gizmos.DrawLine(handle, HandlePosition(x + 1, y, z));
						if (y + 1 < resolution.y)
							Gizmos.DrawLine(handle, HandlePosition(x, y + 1, z));
						if (z + 1 < resolution.z)
							Gizmos.DrawLine(handle, HandlePosition(x, y, z + 1));
					}
				}
			}
		}

		void OnDrawGizmosSelected() {
			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.color = restColor;
			Gizmos.DrawWireCube(Vector3.zero, size);
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.GetHandleOffset"]/*'/>
		public Vector3 GetHandleOffset(Vector3Int coords) => offsets[IndexOf(coords)];

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.SetHandleOffset"]/*'/>
		public void SetHandleOffset(Vector3Int coords, Vector3 offset) {
			int index = IndexOf(coords);
			if (offsets[index].Equals(offset))
				return;

			offsets[index] = offset;
			version++;
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.GetRestPosition"]/*'/>
		public Vector3 GetRestPosition(Vector3Int coords) {
			Vector3 cells = resolution - Vector3Int.one;
			return Vector3.Scale(new Vector3(coords.x / cells.x - 0.5f, coords.y / cells.y - 0.5f, coords.z / cells.z - 0.5f), size);
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.GetHandlePosition"]/*'/>
		public Vector3 GetHandlePosition(Vector3Int coords) => GetRestPosition(coords) + GetHandleOffset(coords);

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.SetHandlePosition"]/*'/>
		public void SetHandlePosition(Vector3Int coords, Vector3 localPosition) => SetHandleOffset(coords, localPosition - GetRestPosition(coords));

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.GetHandleWorldPosition"]/*'/>
		public Vector3 GetHandleWorldPosition(Vector3Int coords) => transform.TransformPoint(GetHandlePosition(coords));

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.SetHandleWorldPosition"]/*'/>
		public void SetHandleWorldPosition(Vector3Int coords, Vector3 worldPosition) => SetHandlePosition(coords, transform.InverseTransformPoint(worldPosition));

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.ResetHandles"]/*'/>
		public void ResetHandles() {
			System.Array.Clear(offsets, 0, offsets.Length);
			version++;
		}

		/// <include file='Docs/docs.xml' path='docs/member[@name="Lattice.Resample"]/*'/>
		public void Resample(Vector3Int newResolution) {
			resolution = ClampResolution(newResolution);
			if (resolution != offsetsResolution)
				ResampleOffsets();
			version++;
		}

		internal NativeArray<float3> GetNativeOffsets() {
			if (!nativeOffsets.IsCreated || nativeOffsets.Length != offsets.Length) {
				if (nativeOffsets.IsCreated)
					nativeOffsets.Dispose();
				nativeOffsets = new NativeArray<float3>(offsets.Length, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
			}
			else if (nativeVersion == version) {
				return nativeOffsets;
			}

			nativeOffsets.Reinterpret<Vector3>().CopyFrom(offsets);
			nativeVersion = version;
			return nativeOffsets;
		}

		void ResampleOffsets() {
			Vector3[] resampled = new Vector3[HandleCount(resolution)];
			NativeArray<Vector3> source = new NativeArray<Vector3>(offsets, Allocator.Temp);
			NativeArray<float3> sourceOffsets = source.Reinterpret<float3>();
			int3 sourceResolution = new int3(offsetsResolution.x, offsetsResolution.y, offsetsResolution.z);
			Vector3 cells = resolution - Vector3Int.one;
			int index = 0;
			for (int z = 0; z < resolution.z; z++) {
				for (int y = 0; y < resolution.y; y++) {
					for (int x = 0; x < resolution.x; x++) {
						float3 point = new float3(x / cells.x, y / cells.y, z / cells.z) - 0.5f;
						LatticeSolver.Sample(sourceOffsets, sourceResolution, 1f, interpolation, true, 0f, point, out float3 offset, out _);
						resampled[index++] = offset;
					}
				}
			}
			source.Dispose();
			offsets = resampled;
			offsetsResolution = resolution;
		}

		Vector3 HandlePosition(int x, int y, int z) => GetRestPosition(new Vector3Int(x, y, z)) + offsets[x + (y + z * resolution.y) * resolution.x];

		int IndexOf(Vector3Int coords) {
			if (coords.x < 0 || coords.y < 0 || coords.z < 0 || coords.x >= resolution.x || coords.y >= resolution.y || coords.z >= resolution.z)
				throw new System.ArgumentOutOfRangeException(nameof(coords), coords, "Handle coordinates are outside the lattice resolution.");
			return coords.x + (coords.y + coords.z * resolution.y) * resolution.x;
		}

		static int HandleCount(Vector3Int r) => r.x * r.y * r.z;

		static Vector3Int ClampResolution(Vector3Int r) => Vector3Int.Max(Vector3Int.Min(r, Vector3Int.one * MaxResolution), Vector3Int.one * MinResolution);
	}
}
