using UnityEngine;

public class Move : MonoBehaviour {
	public Vector3 vector = new(0f, 0f, 10f);
	void Update() {
		transform.Translate(vector * Time.deltaTime);
	}
}
