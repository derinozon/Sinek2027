using UnityEngine;
using PrimeTween;
using System;

namespace Frauma.Sinek {
    public class SectorCamera : MonoBehaviour {

        public Transform cameraT;
        public TweenSettings<Vector3> cameraRotateSettings;
        public Color detectColor;
        public float lightFadeDuration = 0.3f;

        private Light camLight;
        private Color originalColor;
        private Tween rotTween;

        void Awake() {
            camLight = GetComponentInChildren<Light>();
            originalColor = camLight.color;
            rotTween = Tween.Rotation(cameraT, cameraRotateSettings);
        }

        public void Detect() {
            Tween.LightColor(camLight, detectColor, lightFadeDuration);
            rotTween.isPaused = true;
        }

        public void Normalize() {
            Tween.LightColor(camLight, originalColor, lightFadeDuration);
            rotTween.isPaused = false;
        }

        public void TurnOff() {
            rotTween.Stop();
            Tween.LightColor(camLight, Color.black, lightFadeDuration);
        }
    }
}