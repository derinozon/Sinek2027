using Unity.Cinemachine;
using UnityEngine;

namespace Frauma.Sinek {
    public class ResidenceDoor : MonoBehaviour {
        private const float DOWN_DIST = 0.06f;

        public AudioSource downSfx;
        public CinemachineImpulseSource impulseSource;

        public Transform raycastSource;
        public bool isDown = true;
        public bool lastFrameDown = true;

        void Update() {
            RaycastTest();
        }

        private void RaycastTest() {
            var ray = new Ray(raycastSource.position, Vector3.down);

            if (Physics.Raycast(ray, out RaycastHit hit)) {
                if (hit.distance < DOWN_DIST) {
                    isDown = true;
                }
                else {
                    isDown = false;
                }
            }

            if (isDown && !lastFrameDown) {

                // Temp for exhibition
                if (hit.collider.name == "UnlitFloor")
                    Down();
            }

            lastFrameDown = isDown;
        }

        private void Down() {
            downSfx?.Play();
            impulseSource?.GenerateImpulse();
        }
    }
}