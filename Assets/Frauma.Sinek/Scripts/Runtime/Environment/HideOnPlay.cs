using UnityEngine;

namespace Frauma.Sinek {
	[RequireComponent(typeof(Renderer))]
	public class HideOnPlay : MonoBehaviour {
        void Start() => GetComponent<Renderer>().enabled = false;
    }
}
