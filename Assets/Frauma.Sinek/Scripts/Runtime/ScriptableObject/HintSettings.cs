using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "Hint Settings", menuName = "Frauma/Sinek/Hint Settings")]
	public class HintSettings : ScriptableObject {
		public Color defaultColor = new(1f, 1f, 1f, 0.8f);
		public float fadeTime = 0.25f;
		public Color flashColor = new(0.568f, 0f, 0f, 1f);
		public float flashTime = 1f;
	}
}
