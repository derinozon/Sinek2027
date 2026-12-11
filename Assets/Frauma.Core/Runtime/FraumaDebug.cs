using UnityEngine;

namespace Frauma.Core {
	public static class FraumaDebug {
		public static void DrawPlane(Plane plane, Vector3 pos, float size = 5f) {
			Vector3 center = -plane.normal * plane.distance;
			Gizmos.color = Color.cyan;
			Gizmos.DrawRay(pos + center, plane.normal * 0.5f);


			Vector3 tangent = Vector3.Cross(plane.normal, Vector3.up);
			if (tangent.sqrMagnitude < 0.001f)
				tangent = Vector3.Cross(plane.normal, Vector3.right);
			tangent.Normalize();

			Vector3 bitangent = Vector3.Cross(plane.normal, tangent);

			// Draw 4 lines forming a square
			Vector3 p1 = pos + center + (tangent + bitangent) * size * 0.5f;
			Vector3 p2 = pos + center + (tangent - bitangent) * size * 0.5f;
			Vector3 p3 = pos + center + (-tangent - bitangent) * size * 0.5f;
			Vector3 p4 = pos + center + (-tangent + bitangent) * size * 0.5f;

			Gizmos.DrawLine(p1, p2);
			Gizmos.DrawLine(p2, p3);
			Gizmos.DrawLine(p3, p4);
			Gizmos.DrawLine(p4, p1);
		}

		public static void DrawCube(Vector3 position, Quaternion rotation, Vector3 scale) {
			Matrix4x4 prev = Gizmos.matrix;
			Gizmos.matrix = Matrix4x4.TRS(position, rotation, scale);
			Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
			Gizmos.matrix = prev;
		}

		public static void DrawCube(Transform cube) => DrawCube(cube.position, cube.rotation, cube.lossyScale);
	}
}