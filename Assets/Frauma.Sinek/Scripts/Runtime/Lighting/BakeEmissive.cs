using UnityEngine;

namespace Frauma.Sinek {
	[RequireComponent(typeof(Renderer))]
	public class BakeEmissive : MonoBehaviour {

		[SerializeField] private bool destroyOnPlay = true;

		void Awake() {
			if (destroyOnPlay)
				Destroy(gameObject);			
		}
	}
}
