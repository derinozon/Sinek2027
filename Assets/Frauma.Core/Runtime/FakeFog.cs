using UnityEngine;
using UnityEngine.Rendering;

namespace Frauma.Core {
	/// <include file='Docs/docs.xml' path='docs/member[@name="FakeFog"]/*'/>
	[ExecuteAlways]
	[DisallowMultipleComponent]
	public class FakeFog : MonoBehaviour {
		private static readonly int ColorId = Shader.PropertyToID("_FakeFogColor");
		private static readonly int DensityId = Shader.PropertyToID("_FakeFogDensity");
		private static readonly int ProbeBlendId = Shader.PropertyToID("_FakeFogProbeBlend");

		private static readonly Vector3[] Corners = {
			new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f),
			new Vector3(-0.5f, 0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f),
			new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f),
			new Vector3(-0.5f, 0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f)
		};
		private static readonly int[] Faces = {
			0, 3, 1, 3, 0, 2,
			4, 5, 7, 4, 7, 6,
			0, 4, 6, 0, 6, 2,
			1, 3, 7, 1, 7, 5,
			0, 1, 5, 0, 5, 4,
			2, 6, 7, 2, 7, 3
		};

		public Color color = new Color(0.6f, 0.6f, 0.65f);
		[Range(0f, 1f)] public float density = 0.2f;
		[Range(0f, 1f)] public float probeBlend;

		private Material material;
		private Mesh mesh;
		private MaterialPropertyBlock properties;

		void OnEnable() {
			material = new Material(Shader.Find("Frauma/Core/FakeFog")) { hideFlags = HideFlags.DontSave };
			mesh = new Mesh { name = "Fake Fog", hideFlags = HideFlags.DontSave };
			mesh.SetVertices(Corners);
			mesh.SetTriangles(Faces, 0);
			mesh.RecalculateBounds();
			properties = new MaterialPropertyBlock();
			RenderPipelineManager.beginCameraRendering += Draw;
		}

		void OnDisable() {
			RenderPipelineManager.beginCameraRendering -= Draw;
			if (Application.isPlaying) {
				Destroy(material);
				Destroy(mesh);
			}
			else {
				DestroyImmediate(material);
				DestroyImmediate(mesh);
			}
			material = null;
			mesh = null;
		}

		void Draw(ScriptableRenderContext context, Camera camera) {
			if (camera.cameraType == CameraType.Preview)
				return;

			Matrix4x4 matrix = transform.localToWorldMatrix;
			Vector3 extents = new Vector3(
				Mathf.Abs(matrix.m00) + Mathf.Abs(matrix.m01) + Mathf.Abs(matrix.m02),
				Mathf.Abs(matrix.m10) + Mathf.Abs(matrix.m11) + Mathf.Abs(matrix.m12),
				Mathf.Abs(matrix.m20) + Mathf.Abs(matrix.m21) + Mathf.Abs(matrix.m22)
			) * 0.5f;

			properties.SetVector(ColorId, color.linear);
			properties.SetFloat(DensityId, density);
			properties.SetFloat(ProbeBlendId, probeBlend);
			RenderParams renderParams = new RenderParams(material) {
				camera = camera,
				layer = gameObject.layer,
				worldBounds = new Bounds(matrix.GetColumn(3), extents * 2f),
				matProps = properties,
				shadowCastingMode = ShadowCastingMode.Off,
				receiveShadows = false,
				motionVectorMode = MotionVectorGenerationMode.ForceNoMotion,
				lightProbeUsage = LightProbeUsage.BlendProbes,
				reflectionProbeUsage = ReflectionProbeUsage.Off,
				renderingLayerMask = 0xFFFFFFFF,
#if UNITY_EDITOR
				overrideSceneCullingMask = true,
				sceneCullingMask = gameObject.sceneCullingMask,
#endif
			};
			Graphics.RenderMesh(renderParams, mesh, 0, matrix);
		}

		void OnDrawGizmosSelected() {
			Gizmos.color = color;
			Gizmos.matrix = transform.localToWorldMatrix;
			Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
		}
	}
}
