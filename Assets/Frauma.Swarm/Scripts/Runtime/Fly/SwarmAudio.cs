using UnityEngine;

namespace Frauma.Swarm {

	/// <include file='Docs/docs.xml' path='docs/member[@name="SwarmAudio"]/*'/>
	[RequireComponent(typeof(FlyManager))]
	public class SwarmAudio : MonoBehaviour {

		[Header("Sources")]
		[Tooltip("Destroys the per-fly buzz/hit AudioSources while this component runs, so the aggregate " +
			"bed replaces them. Turn off to A/B against the per-fly system (both play). Not reversible " +
			"within a play session - to benchmark the per-fly system, run without this component active.")]
		[SerializeField] private bool stripFlySources = true;
		[SerializeField] private AudioClip bedClip;
		[SerializeField] private AudioClip[] accentClips;
		[Range(0, 8)]
		[SerializeField] private int accentCount = 3;

		[Header("Volume")]
		[Range(0f, 1f)] [SerializeField] private float bedVolume = 0.6f;
		[Range(0f, 1f)] [SerializeField] private float accentVolume = 0.35f;
		[Tooltip("Fly count at which the bed and accents reach full volume.")]
		[SerializeField] private int flyCountForFullVolume = 60;

		[Header("Pitch (agitation)")]
		[Range(0f, 2f)] [SerializeField] private float pitchBase = 0.8f;
		[Range(0f, 2f)] [SerializeField] private float pitchRange = 0.8f;
		[Tooltip("Average fly speed that maps to the top of the pitch range.")]
		[SerializeField] private float speedForMaxPitch = 8f;
		[Tooltip("Per-accent pitch offset so the accent loops don't phase against each other.")]
		[SerializeField] private float accentDetune = 0.03f;

		[Header("Spatial")]
		[Tooltip("Bed spatial blend for a tight swarm (0 = 2D, 1 = fully 3D point).")]
		[Range(0f, 1f)] [SerializeField] private float bedSpatialBlend = 0.4f;
		[Tooltip("Bed spatial blend once the swarm is spread past spreadForDiffuse.")]
		[Range(0f, 1f)] [SerializeField] private float bedDiffuseBlend = 0.1f;
		[Tooltip("Swarm bounds size at which the bed reaches its diffuse blend.")]
		[SerializeField] private float spreadForDiffuse = 12f;
		[Range(0f, 1f)] [SerializeField] private float accentSpatialBlend = 0.9f;

		[Header("Update")]
		[Tooltip("Stats recompute cadence. 4 = ~15 Hz at 60 fps; the audible values are smoothed between ticks.")]
		[SerializeField] private SwarmManager.FrameIntervalManager recomputeInterval = new() { updateInterval = 4 };
		[Tooltip("How fast volume/pitch chase their recomputed targets.")]
		[SerializeField] private float paramSmoothing = 8f;
		[SerializeField] private float positionSmoothing = 10f;

		private FlyManager manager;
		private Transform listener;

		private AudioSource bed;
		private AudioSource[] accents;

		// Targets recomputed on the throttled tick; the audible values lerp toward them every frame.
		private Vector3 bedTargetPos;
		private float volumeTarget;
		private float pitchTarget;
		private float bedSpatialTarget;

		private Vector3[] accentTargetPos;
		private float[] accentTargetVolume;

		// Scratch for the nearest-to-listener selection; sized to the accent count, never reallocated per tick.
		private int[] nearestIdx;
		private float[] nearestSqr;

		#region Monobehaviour

		void Start() {
			manager = GetComponent<FlyManager>();

			var found = FindAnyObjectByType<AudioListener>();
			if (found != null) listener = found.transform;

			if (stripFlySources) {
				StripFlySources();
				manager.OnFliesChange += StripFlySources;
			}

			BuildSources();
		}

		void OnDestroy() {
			if (manager != null) manager.OnFliesChange -= StripFlySources;
		}

		void LateUpdate() {
			if (bed == null) return;

			var flies = manager.Flies;
			if (flies == null || flies.Count == 0) {
				FadeOut();
				return;
			}

			if (recomputeInterval.Step()) RecomputeTargets();
			ApplySmoothed();
		}

		#endregion

		#region Setup

		private void StripFlySources() {
			var flies = manager.Flies;
			if (flies == null) return;
			for (int i = 0; i < flies.Count; i++) {
				var fly = flies[i];
				if (fly == null) continue;

				var sources = fly.GetComponents<AudioSource>();
				for (int s = 0; s < sources.Length; s++) {
					Destroy(sources[s]);
				}
			}
		}

		private void BuildSources() {
			var container = new GameObject("Swarm Audio Sources");
			container.transform.SetParent(transform, false);

			bed = CreateSource(container.transform, "Bed", bedClip, bedSpatialBlend);
			bedSpatialTarget = bedSpatialBlend;

			int n = accentClips != null && accentClips.Length > 0 ? accentCount : 0;
			accents = new AudioSource[n];
			accentTargetPos = new Vector3[n];
			accentTargetVolume = new float[n];
			nearestIdx = new int[n];
			nearestSqr = new float[n];

			for (int i = 0; i < n; i++) {
				accents[i] = CreateSource(container.transform, "Accent " + i, accentClips[i % accentClips.Length], accentSpatialBlend);
			}
		}

		private AudioSource CreateSource(Transform parent, string label, AudioClip clip, float spatialBlend) {
			var go = new GameObject(label);
			go.transform.SetParent(parent, false);

			var src = go.AddComponent<AudioSource>();
			src.clip = clip;
			src.loop = true;
			src.playOnAwake = false;
			src.spatialBlend = spatialBlend;
			src.volume = 0f;
			src.pitch = pitchBase;
			if (clip != null) src.Play();
			return src;
		}

		#endregion

		#region Per-tick

		private void RecomputeTargets() {
			var flies = manager.Flies;
			int count = flies.Count;

			for (int a = 0; a < nearestSqr.Length; a++) {
				nearestSqr[a] = float.MaxValue;
				nearestIdx[a] = -1;
			}

			Vector3 sum = Vector3.zero;
			float speedSum = 0f;
			var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
			var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

			bool haveListener = listener != null;
			Vector3 lp = haveListener ? listener.position : Vector3.zero;

			for (int i = 0; i < count; i++) {
				var fly = flies[i];
				if (fly == null) continue;

				Vector3 p = fly.position;
				sum += p;
				speedSum += fly.Body.linearVelocity.magnitude;
				min = Vector3.Min(min, p);
				max = Vector3.Max(max, p);

				if (nearestIdx.Length == 0) continue;

				// Insert into the ascending nearest-to-listener set (its length is the accent count).
				// With no listener, fall back to source order so the accents still get valid flies.
				float d = haveListener ? (p - lp).sqrMagnitude : i;
				for (int a = 0; a < nearestIdx.Length; a++) {
					if (d >= nearestSqr[a]) continue;
					for (int b = nearestIdx.Length - 1; b > a; b--) {
						nearestSqr[b] = nearestSqr[b - 1];
						nearestIdx[b] = nearestIdx[b - 1];
					}
					nearestSqr[a] = d;
					nearestIdx[a] = i;
					break;
				}
			}

			float inv = 1f / Mathf.Max(1, count);
			Vector3 centroid = sum * inv;
			float avgSpeed = speedSum * inv;
			float spread = (max - min).magnitude;

			bedTargetPos = centroid;
			volumeTarget = Mathf.Clamp01(count / (float)Mathf.Max(1, flyCountForFullVolume));
			pitchTarget = pitchBase + pitchRange * Mathf.Clamp01(avgSpeed / Mathf.Max(0.001f, speedForMaxPitch));
			bedSpatialTarget = Mathf.Lerp(bedSpatialBlend, bedDiffuseBlend, Mathf.Clamp01(spread / Mathf.Max(0.001f, spreadForDiffuse)));

			for (int a = 0; a < accents.Length; a++) {
				int idx = nearestIdx[a];
				if (idx >= 0) {
					accentTargetPos[a] = flies[idx].position;
					accentTargetVolume[a] = 1f;
				}
				else {
					accentTargetPos[a] = centroid;
					accentTargetVolume[a] = 0f;
				}
			}
		}

		private void ApplySmoothed() {
			float dt = Time.deltaTime;
			float pk = 1f - Mathf.Exp(-paramSmoothing * dt);
			float xk = 1f - Mathf.Exp(-positionSmoothing * dt);

			bed.transform.position = Vector3.Lerp(bed.transform.position, bedTargetPos, xk);
			bed.volume = Mathf.Lerp(bed.volume, volumeTarget * bedVolume, pk);
			bed.pitch = Mathf.Lerp(bed.pitch, pitchTarget, pk);
			bed.spatialBlend = Mathf.Lerp(bed.spatialBlend, bedSpatialTarget, pk);

			for (int a = 0; a < accents.Length; a++) {
				var src = accents[a];
				src.transform.position = Vector3.Lerp(src.transform.position, accentTargetPos[a], xk);
				src.volume = Mathf.Lerp(src.volume, volumeTarget * accentVolume * accentTargetVolume[a], pk);
				src.pitch = Mathf.Lerp(src.pitch, pitchTarget * (1f + a * accentDetune), pk);
			}
		}

		private void FadeOut() {
			float pk = 1f - Mathf.Exp(-paramSmoothing * Time.deltaTime);
			bed.volume = Mathf.Lerp(bed.volume, 0f, pk);
			for (int a = 0; a < accents.Length; a++) {
				accents[a].volume = Mathf.Lerp(accents[a].volume, 0f, pk);
			}
		}

		#endregion
	}
}
