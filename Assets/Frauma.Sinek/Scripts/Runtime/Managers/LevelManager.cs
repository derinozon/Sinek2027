using UnityEngine;
using Frauma.Core;

namespace Frauma.Sinek {
	public class LevelManager : SingletonBase<LevelManager> {
		public LevelData levelData;
		[SerializeField] private RoomOcclusion roomOcclusion = new();

		public RoomOcclusion Rooms => roomOcclusion;

		void Awake() {
			SetupSingleton();
			levelData?.Reset();
		}

		void Start() {
			roomOcclusion.Initialize(levelData != null ? levelData.graph : null);
		}

		void OnDrawGizmos() {
			DrawYBounds();
		}

		private void DrawYBounds() {
			if (levelData == null) return;
			if (!levelData.debug) return;

			Gizmos.color = new(0.89f, 0.05f, 0.03f, 0.045f);
			Vector3 center = transform.position;
			Vector3 size = new(30f, 0.025f, 30f);
			Gizmos.DrawCube(new Vector3(center.x, levelData.levelFloor, center.z), size);
			Gizmos.DrawCube(new Vector3(center.x, levelData.levelCeiling, center.z), size);
		}
	}
}
