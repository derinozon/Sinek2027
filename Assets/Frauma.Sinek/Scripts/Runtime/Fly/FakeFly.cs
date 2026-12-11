using UnityEngine;

public class FakeFly : MonoBehaviour {
    public Transform gfx;
    public float vibrationRadius = 0.05f;

    void Update() {
        gfx.position = transform.position + Random.onUnitSphere * vibrationRadius;
    }
}
