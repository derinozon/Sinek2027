using UnityEngine;
using Frauma.Swarm;

namespace Frauma.Sinek {
	public class FlyTarget : MonoBehaviour {
		public void MoveSystemToStart() {
			var targetPos = FindAnyObjectByType<FlyCart>().transform.position;
			FindAnyObjectByType<FlyManager>().transform.position = targetPos;
			transform.position = targetPos;
			Debug.Log("Moving system to start");
		}
	}
}