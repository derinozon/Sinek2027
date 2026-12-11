using System.IO;
using UnityEditor;
using UnityEngine;

namespace Frauma.Sinek.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="BakeEmissiveController"]/*'/>
	[InitializeOnLoad]
	static class BakeEmissiveController {
		static BakeEmissiveController() {
			Lightmapping.bakeStarted += Show;
			Lightmapping.bakeCompleted += Hide;
		}

		static void Show() => SetVisible(true);
		static void Hide() => SetVisible(false);

		static void SetVisible(bool visible) {
			BakeEmissive[] emissives = Object.FindObjectsByType<BakeEmissive>(FindObjectsInactive.Include);
			foreach (BakeEmissive emissive in emissives) {
				if (emissive.TryGetComponent(out Renderer renderer))
					renderer.enabled = visible;
			}
		}
	}
}
