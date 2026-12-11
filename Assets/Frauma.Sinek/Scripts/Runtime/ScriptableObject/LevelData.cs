using UnityEngine;
using System;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Level Data", menuName = "Frauma/Sinek/Level Data")]
	public class LevelData : ScriptableObject {

		[Tooltip("The room layout for this level. Author it in the Room Graph window (double-click the asset).")]
		public RoomGraph graph;

		public float defaultLevelFloor = 0.06f;
		public float defaultLevelCeiling = 3.3f;

		[Header("Runtime (don't configure)")]
		public float levelFloor = 0.06f;
		public float levelCeiling = 3.3f;

		[Header("Editor")]
		public bool debug = false;

		public void Set(LevelData data) {
			SetFloor(data.defaultLevelFloor);
			SetCeiling(data.defaultLevelCeiling);
		}

		public void SetFloor(float f) => levelFloor = f;
		public void SetCeiling(float c) => levelCeiling = c;

		public void ResetFloor() => SetFloor(defaultLevelFloor);
		public void ResetCeiling() => SetCeiling(defaultLevelCeiling);

		public void Reset() {
			ResetFloor();
			ResetCeiling();
		}
	}
}