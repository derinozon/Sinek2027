using UnityEngine;
using PrimeTween;
using System;

namespace Frauma.Sinek {
	public class SectorDoor : MonoBehaviour {
		public SplineMarker doorBlocker;
		public Animator openingAnim;
		public AudioSource openingSfx;

		void Awake() {
			openingAnim.enabled = false;
			openingSfx.playOnAwake = false;
		}

		public void OpenDoor() {
			doorBlocker.enabled = false;
			openingSfx?.Play();
			openingAnim.enabled = true;

			// var targetPos = transform.position + Vector3.up * 5f;
			// Tween.Position(transform, endValue: targetPos, duration: 3f, ease: Ease.InQuad);
		}
	}
}