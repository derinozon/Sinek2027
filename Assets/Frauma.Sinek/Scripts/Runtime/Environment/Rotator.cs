using UnityEngine;

namespace Frauma.Sinek {
    public class Rotator : MonoBehaviour {

        public Vector3 rotationSpeed = Vector3.forward * 10;

        void Update() {
            transform.Rotate(rotationSpeed * Time.deltaTime);
        }
    }
}
