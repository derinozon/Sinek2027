using UnityEngine;
using System.Collections;
using Frauma.Core;

namespace Frauma.Sinek {
    public class LightFlicker : MonoBehaviour {

        public Light lightTarget;
        public float dimmingAmount = 0.01f;

        FakeVolumetric fog;
        float baseDensity;

        void Start() {
            if (lightTarget != null && lightTarget.TryGetComponent(out fog)) {
                baseDensity = fog.density;
                StartCoroutine(FlickerRoutine());
            }
        }

        public float flickerMoment = 0.1f;
        public float minFlickerDelay = 5f;
        public float maxFlickerDelay = 9f;

        private IEnumerator FlickerRoutine() {
            while (true) {
                if (fog != null) {
                    fog.density = Mathf.Max(0f, baseDensity - dimmingAmount);
                    yield return new WaitForSeconds(flickerMoment);
                    fog.density = baseDensity;
                }
                float delay = Random.Range(minFlickerDelay, maxFlickerDelay);
                yield return new WaitForSeconds(delay);
            }
        }
    }
}
