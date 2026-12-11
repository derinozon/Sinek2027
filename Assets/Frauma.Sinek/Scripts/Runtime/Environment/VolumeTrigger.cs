using UnityEngine;
using UnityEngine.Events;
using Frauma.Swarm;

namespace Frauma.Sinek {
    public class VolumeTrigger : MonoBehaviour {

        public UnityEvent OnEnter;
        public UnityEvent OnExit;

        void OnTriggerEnter(Collider other) {
            bool isPlayer = other.GetComponent<Fly>();
            if (isPlayer)
                OnEnter.Invoke();
        }

        void OnTriggerExit(Collider other) {
            bool isPlayer = other.GetComponent<Fly>();
            if (isPlayer)
                OnExit.Invoke();
        }
    }
}