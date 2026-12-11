using System.Collections.Generic;
using UnityEngine;

namespace Frauma.Sinek {
	[CreateAssetMenu(fileName = "ColorData", menuName = "Frauma/Sinek/Color Data")]
	[PreferBinarySerialization]
	public class ColorData : ScriptableObject {
		public List<Color32> colors = new List<Color32>();

		public static ColorData Create(List<Color32> colorData) {
			var asset = CreateInstance<ColorData>();
			asset.colors = colorData;
			return asset;
		}
	}
}
