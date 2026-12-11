using UnityEngine;

namespace Frauma.Sinek {
	public class BrokenObject : MonoBehaviour {

		public float explosionForce = 2;
		public float explosionUplift = 0.5f;
		public float explosionRadius = 20;

		private Rigidbody[] connectedBodies;
		private Collider[] shardColliders;

		public void Initialize(float impactForce) {
			shardColliders = GetComponentsInChildren<Collider>();
			connectedBodies = GetComponentsInChildren<Rigidbody>();

			foreach (var rb in connectedBodies) {
				rb.AddExplosionForce(explosionForce * impactForce, transform.position + Vector3.up, explosionRadius, explosionUplift, ForceMode.Impulse);
			}
			
			Invoke(nameof(CleanBodies), 2f);
		}

		private void CleanBodies() {
			foreach (var rb in connectedBodies) {
				Destroy(rb);
			}

			foreach (var col in shardColliders) {
				Destroy(col);
			}
		}
	}
}
