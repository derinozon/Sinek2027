using UnityEngine;
using UnityEngine.Events;

namespace Frauma.Sinek {
	[RequireComponent(typeof(Rigidbody))]
	public class Breakable : MonoBehaviour {
		public UnityEvent OnBreak;

		public GameObject brokenObject;
		public float breakTolerance = 40f;

		void OnCollisionEnter(Collision col) {
			if (col.impulse.magnitude >= breakTolerance) {
				OnBreak.Invoke();

				Instantiate(brokenObject, transform.position, transform.rotation, transform.parent)
					.GetComponent<BrokenObject>()
					.Initialize(col.impulse.magnitude);

				// foreach (var comp in GetComponentsInChildren<MonoBehaviour>()) {
				// 	Destroy(comp);
				// }
				Destroy(gameObject);
			}
		}
	}
}
