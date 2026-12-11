using System;
using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	public class CutoutObject : MonoBehaviour {

		public MeshRenderer[] renderers;

		private List<Material> targetMats = new();

		void Awake() {
			if (renderers == null) {
				renderers = GetComponentsInChildren<MeshRenderer>();
			}

			foreach (var rend in renderers) {
				targetMats.AddRange(rend.materials);
			}
		}

		public void Apply(Vector2 pos, Action<Material, Vector2> action) {
			foreach (var mat in targetMats) {
				action.Invoke(mat, pos);	
			}
		}
	}
}