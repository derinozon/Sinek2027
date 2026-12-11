# Runtime Code Report

Scope: every runtime `.cs` file under `Assets/Frauma.Core`, `Assets/Frauma.Swarm` and `Assets/Frauma.Sinek`. That covers everything outside `Editor/` folders, including `Shaders/`, `PostProcessing/`, `VAT/` and the benchmark tools (~9,000 lines). `Frauma.UI/UIEventBus.cs` was read too, because Sinek depends on it. Date: 2026-09-22.

Method: I read the code statically and traced call paths by hand. For the claims that depend on scene data, I checked the scene and prefab YAML where possible (build scene order, swarm backend, the Rewind button wiring). Nothing was run. Anything that depends on inspector values I couldn't see is marked **(verify)**.

## How findings are ranked

- **Criticality**: **Critical** means the game becomes unplayable or stuck on a normal player path. **High** means a gameplay bug or exception on a plausible path. **Medium** means wrong behaviour on edge paths, a noticeable perf cost, or a dev-workflow breakage. **Low** means cosmetic issues, latent bugs, style, or hygiene.
- **Ease**: **Trivial** is a 1–3 line fix. **Easy** is a small local change. **Moderate** touches several files or needs retuning. **Hard** is an architectural change.

Findings are sorted by criticality first, then by ease, so the top of each tier is the best return on effort.

## Summary

| ID | Criticality | Ease | File | Issue |
|---|---|---|---|---|
| C1 | Critical | Trivial | UIManager.cs | Pause-menu Rewind leaves `Time.timeScale = 0`, so the reloaded game is frozen |
| H1 | High | Trivial | Turret.cs | Overlap check passes a layer index as a layer mask |
| H2 | High | Trivial | InteractiveAffector.cs | `hintPoint` defaulted only in gizmo code, so builds throw an NRE every frame |
| H3 | High | Trivial | DraggableAffector.cs | Simple mode snaps the fly target to world origin on release |
| H4 | High | Trivial | DraggableDoor.cs | `eulerAngles.y > -15f` is always true, so camMarker is re-enabled every frame |
| H5 | High | Easy | UIManager.cs / UIEventBus | Event-bus subscriptions leak across play sessions and scene loads |
| H6 | High | Easy | FlyGroup.cs | Uninitialized group flies throw NREs every frame and on trigger |
| H7 | High | Easy | ShapeshiftAffector.cs | Anchors sized at Start: IndexOutOfRange once flies are added; bad restore path |
| H8 | High | Moderate | AffectorManager.cs / FlyManager.cs | Changing affector mid-focus (or flies dying) leaves the old affector active |
| H9 | High | Moderate | Boid/Fly/backends | Flock accumulators grow without bound; affectors read a garbage "centre" |
| M1 | Medium | Trivial | Fly.cs | Buzz-hit sound checks the fly's own layer instead of the other collider's |
| M2 | Medium | Trivial | GameManager.cs | `OnLevelLoaded` fires before the scene has loaded |
| M3 | Medium | Trivial | SurfaceSampler.cs | Empty sample result leads to an NRE in Draggable/Food affectors |
| M4 | Medium | Trivial | Rat.cs | Null check bypassed; `SetActive(true)` every frame |
| M5 | Medium | Trivial | Fly.cs | `[AutoStaticsCleanup]` on `modifiers` may reset `targetMultiplier` to 0 **(verify)** |
| M6 | Medium | Easy | GameManager.cs | Unpause (and gameplay start) calls `Play()` on every VideoPlayer |
| M7 | Medium | Easy | GameManager / GameSettings / Upscaler | Settings/upscaler init can throw, leaving `gameSettings` null and OnGUI throwing every frame |
| M8 | Medium | Easy | VentAffector.cs | Pitch drops 0.15 per changed frame; progress reset is cosmetic |
| M9 | Medium | Easy | GpuSwarmBackend.cs | Radii hard-coded to 0, so the GPU backend never flocks |
| M10 | Medium | Easy | InputSystemManager.cs | Lambdas on the InputActionAsset are never removed |
| M11 | Medium | Easy | FlyController.cs | Focus pressed during the 0.15 s cooldown is dropped |
| M12 | Medium | Easy | LevelManager / AffectorManager | Room culling can hide affectors before they are registered (start-order race) |
| M13 | Medium | Easy | FlyBlobManager.cs | All decals are destroyed and re-instantiated on every fly death |
| M14 | Medium | Easy | Extensions.cs | MeshCollider sampling allocates whole mesh arrays per attempt; sphere double-scaled |
| M15 | Medium | Easy | PressurePlate.cs | Uses `GetComponent<Rigidbody>` instead of `attachedRigidbody`; multi-object release |
| M16 | Medium | Easy | CutoutManager.cs | Mutates shared material assets; integer-division aspect |
| M17 | Medium | Moderate | SwarmManager.cs | Frame skipping skips simulation instead of scaling it |
| M18 | Medium | Hard | Fly.cs / FlyController.cs | Rigidbody writes from `Update` (known issue) |
| L1–L22 | Low | — | various | See the Low section |

---

## Critical

### C1. Rewind from the pause menu leaves the game frozen
**Where:** `Frauma.Sinek/Scripts/Runtime/UI/UIManager.cs:81-97`, `:128-139`, `:77`. The trigger is `Frauma.UI/Prefabs/SinekUI/PauseMenu.prefab`, which calls `UIEventBus.RaiseRewind`.
**Ease:** Trivial

`PauseState` sets `Time.timeScale = 0` through the `OnPause` lambda. `Rewind()` reloads build index 0 (SceneLoader), which goes on to DEMO, but nothing ever sets `timeScale` back to 1, and `timeScale` survives scene loads. In the new scene:
- If `isMainMenu` is true, `Play()` starts `FadeOutMenu`, which advances with `Time.deltaTime` (always 0), so the menu never finishes and `isMainMenu` never becomes false. The player is stuck on the menu.
- If `isMainMenu` is false, `SetupStateMachine()` (line 77) enters `GameplayState`, which invokes `OnPause(false)`. But the lambda that resets `timeScale` is only subscribed afterwards (line 81), so it misses that call. Physics and the flies stay frozen.

**Fix:** set `Time.timeScale = 1f` in `Rewind()` before loading. Also move the `gm.OnPause += ...` subscription above `SetupStateMachine()`.
**Test:** in DEMO, pause, then press Restart on the pause menu. The game should be playable after the reload.

---

## High

### H1. Turret overlap check uses a layer index as a mask
**Where:** `Frauma.Sinek/Scripts/Runtime/Environment/Turret.cs:87`
**Ease:** Trivial

`~LayerMask.NameToLayer("Affector")` flips the bits of the *layer number* (for example 8), not of the Affector bit. The result is "every layer except layer 3". The overlap box therefore collides with nearly everything, including the turret's own colliders and the floor. `ActivateTurret` then likely always takes the "overlap" branch and turns off and opens the door without firing, or behaves unpredictably. The box centre also ignores rotation and scale (`transform.position + bounds.center`, unscaled `bounds.size`).
**Fix:** use `~LayerMask.GetMask("Affector")` (or better, a serialized `LayerMask`), and use `bounds.WorldCenter` with the scaled size.
**Test:** trigger the turret with nothing in its box. It should shoot, not open the door immediately.

### H2. Affector hint point is only defaulted inside gizmo code
**Where:** `Frauma.Sinek/Scripts/Runtime/Affectors/Interactive/InteractiveAffector.cs:24`, `:46-50`. The path runs `AffectorManager.cs:32-34` → `UIHint.cs:22` → `HintPosition`.
**Ease:** Trivial

`HintPosition` dereferences `hintSettings.hintPoint`. The only place it falls back to `transform` is `DrawHintGizmos`, which runs from `OnDrawGizmosSelected`. That runs only in the Editor, and only when the object is selected. So in a build, any interactive affector with no `hintPoint` assigned throws a `NullReferenceException` every frame after it connects. In the Editor it appears or disappears depending on whether you ever selected that object. Assignment status lives in prefabs I couldn't inspect **(verify)**.
**Fix:** default `hintPoint` to `transform` in `Awake`, and stop mutating serialized data from gizmo code.

### H3. Simple-mode draggables snap the target to the world origin on release
**Where:** `Frauma.Sinek/Scripts/Runtime/Affectors/Interactive/DraggableAffector.cs:32-39`, `:50-52`, `:85`
**Ease:** Trivial

`oldFlyTargetPos` is only assigned in the `SampleBased` branch. With `dragMode == Simple` and `repositionTarget == true` (the default), deactivation calls `MoveFlyTarget(Vector3.zero)`. The fly target jumps to the spline point nearest the world origin.
**Fix:** capture `oldFlyTargetPos` for both modes.

### H4. DraggableDoor re-enables its camera marker every frame
**Where:** `Frauma.Sinek/Scripts/Runtime/Affectors/Interactive/DraggableDoor.cs:30-32`
**Ease:** Trivial

`Transform.eulerAngles` is always in [0, 360), so `eulerAngles.y > -15f` is always true. The deactivate listener that disables `camMarker` (line 23) is undone on the next frame.
**Fix:** use `Mathf.DeltaAngle(0, y)` or compare against the intended open angle.

### H5. UIEventBus subscriptions leak across play sessions and scene loads
**Where:** `Frauma.Sinek/Scripts/Runtime/UI/UIManager.cs:202-224`, `Frauma.UI/Scripts/Runtime/UIEventBus.cs`
**Ease:** Easy

`UIEventBus` is a ScriptableObject asset, so it outlives scenes and, with domain reload off, play sessions. `UIManager` subscribes in `Awake`, several times with lambdas, and never unsubscribes. The only cleanup is `ClearActions()` inside `Rewind()`. The consequences:
- In the second Editor play session, hover and click handlers from the destroyed `UIManager` run, and `uiAudio.PlayOneShot` throws `MissingReferenceException`.
- The profiler and VSync toggles are `!current` flips. Two live subscribers flip twice, so the toggle appears dead or erratic.
- Any scene change that does not go through `Rewind()` stacks another set of subscribers.

**Fix:** subscribe in `OnEnable` and unsubscribe in `OnDisable` using named methods instead of lambdas. Alternatively, call `eventBus.ClearActions()` in `OnDestroy`.
**Test:** enter play mode twice without recompiling, then hover a pause-menu button. The console should stay clean, and the profiler toggle should flip exactly once.

### H6. FlyGroup flies are never initialized
**Where:** `Frauma.Sinek/Scripts/Runtime/Fly/FlyGroup.cs:17-19`, `:22-35`. The group is activated by `Rat.cs:60`.
**Ease:** Easy

`FlyGroup` is a `FlyManager` whose flies are serialized, but nothing calls `InitFlies()` on it. `FlyController` only initializes the main manager, and `Init()` has no code callers. While `addFliesToMainOnTrigger` is true, `Update → GetData → Fly.UpdateData` dereferences `Settings` (null) and `manager` (null), which throws `NullReferenceException` every frame. The group's flies just sit still. `OnTriggerEnter` also treats the group's own uninitialized flies as foreign (`ConnectedManager` is null, and null != this), and then calls `fly.ConnectedManager.AddFlies`, another NRE. That call fires when the group is activated with its flies already overlapping the trigger. Whether this hits depends on prefab wiring **(verify: watch the console after the rat is eaten)**.
**Fix:** call `InitFlies()` in `Start`, or skip `GetData` until the group merges. In the trigger, ignore flies whose `ConnectedManager` is null or is this group.

### H7. Shapeshift anchors are sized once; the restore path can null every target
**Where:** `Frauma.Sinek/Scripts/Runtime/Affectors/ShapeshiftAffector.cs:26-33`, `:39-44`, `Misc/SwarmSurfaceGenerator.cs:15-17`, `:36-84`
**Ease:** Easy

`SwarmSurfaceGenerator` builds one anchor per fly in `Start`. `StartShapeshift` indexes `anchors[i]` for every current fly. After any `AddFlies` (a FlyGroup merge), that throws `IndexOutOfRangeException`. Separately, `EndShapeshift` runs even when `StartShapeshift` bailed out (`flies.Count == 0`). In that case it assigns `oldFlyTarget` (null) to every fly and restores `oldModifiers`, which is `default`, meaning `targetMultiplier = 0`. The swarm then loses its target.
**Fix:** clamp to `Mathf.Min(anchors.Count, flies.Count)`, or regenerate anchors when the fly count changes. Guard `EndShapeshift` with a flag that `StartShapeshift` sets.

### H8. An active affector can be orphaned mid-focus
**Where:** `Frauma.Sinek/Scripts/Runtime/Affectors/AffectorManager.cs:53-67`, `Frauma.Swarm/Scripts/Runtime/Fly/FlyManager.cs:83-103`
**Ease:** Moderate

`connectedAffector` is reassigned every frame from bounds tests, even while the player holds focus. It can happen in three ways:
- While affector A is active, the flies enter B's bounds with `importance >= A`. `connectedAffector` becomes B, and releasing focus deactivates B, not A.
- While A is active, the flies leave A's bounds. `connectedAffector` becomes null, and releasing focus deactivates nothing.
- While A is active, flies die (the turret) and `FlyCount` drops below `flyCountRequired`. `ExitFocusMode`'s count check then skips the deactivation.

In all three cases A's deactivate listeners never run:
- `DraggableAffector` keeps pulling in `FixedUpdate` because `flyManager` is still set.
- `FoodAffector` leaves the flies on the instantiated settings and temp targets.
- `DoorAffector` leaves `flyManager.Target` on the door.
- `ShapeshiftAffector` leaves the flies on their anchors.

**Fix:** track the activated affector separately in `FlyManager` (set in `EnterFocusMode`) and always deactivate that one in `ExitFocusMode`, with no fly-count condition. Alternatively, freeze `connectedAffector` while `isFocused`.
**Test:** hold focus on a draggable object and steer the swarm out of its bounds, then release. The object should stop being pulled.

### H9. Flock accumulators grow without bound; affectors read a corrupted "centre"
**Where:** `Frauma.Swarm/Scripts/Runtime/Boid/Boid.cs:46-60`, `Swarm/Backends/BurstSwarmBackend.cs:30-35` (DEMO uses Burst: `backend: 2`), `CpuSwarmBackend.cs:10-12`, `Fly/Fly.cs:142-146`. Consumers: `AffectorManager.cs:47`, `DoorAffector.cs:51`.
**Ease:** Moderate. It changes the flocking feel, so expect retuning.

The CPU and Burst backends `+=` into `avgFlockHeading` and `centreOfFlockmates` every frame and never reset them.
- `avgFlockHeading` is never divided or cleared. It becomes a running sum over the whole session, so alignment steers toward the long-term average heading, not the current one. It also loses float precision over long sessions.
- `centreOfFlockmates` is divided by `n` in `ComputeAccelerationFromRules`. With that division every frame, the value converges to the mean of the other flies. That works by accident. When a fly is Landed and `disableColliderOnDrag` is on, `Fly.UpdateData` skips `ComputeAccelerationFromRules`, so the value grows by the sum of all positions every frame.
- `AffectorManager` gates each affector on `flyWatchlist[0].centreOfFlockmates`, and `DoorAffector` opens on `flies[0].centreOfFlockmates`. If fly 0 lands, both checks read a point far off in space. The affector evaluation `continue`s: no connect or disconnect, and `SetFlies` never runs. The door-handle distance check can also never pass.
- `avgAvoidanceHeading` is never written by the CPU or Burst backends, so it stays zero. `SteerTowards(Vector3.zero)` returns `-velocity` clamped, so "separation" acts as a drag force scaled by `seperateWeight`.

**Fix:** have the backends *assign* per-frame averages (as the GPU backend does). Have `FlyManager` compute one swarm centroid per frame for the affectors to use. Decide explicitly whether the drag-like separation term is wanted.

---

## Medium

### M1. Buzz-hit sound checks the wrong collider
**Where:** `Frauma.Swarm/Scripts/Runtime/Fly/Fly.cs:173`. **Ease:** Trivial.
`col.gameObject.layer != flyLayer` uses the fly's own `SphereCollider` field, not the `Collision`. Because the fly is on the Fly layer, the hit sound never plays. It only plays while the fly is Landed (layer FlyInteraction), and then also for fly-to-fly hits. This is muted in DEMO because `SwarmAudio` strips per-fly sources, so it only shows when `SwarmAudio` is absent.
**Fix:** pass `other` into `BuzzOnCollision` and test `other.gameObject.layer`.

### M2. `OnLevelLoaded` fires before the scene loads
**Where:** `Frauma.Sinek/Scripts/Runtime/Managers/GameManager.cs:57-63`. **Ease:** Trivial.
`SceneManager.LoadScene` is deferred to the end of the frame, so listeners run against the old scene. `GameManager` is also not `DontDestroyOnLoad`, so the invoking instance is about to be destroyed. Use `SceneManager.sceneLoaded` instead.

### M3. Empty surface sample leads to an NRE
**Where:** `Misc/SurfaceSampler.cs:65-69`, `DraggableAffector.cs:37-38`, `FoodAffector.cs:88-89`. **Ease:** Trivial.
`RandomSurface` with no `sampleZone` returns an empty array. `SpawnFlyTargets` then returns null, and `tempPoints.parent = transform` throws. `RandomSurface` without a zone probably should sample unrestricted (the `BoundingShape` overload already accepts null).

### M4. Rat: bypassed null check, work every frame
**Where:** `Entities/Rat.cs:59-61`. **Ease:** Trivial.
`foodAffector.progress` is read outside the null guard. `flyGroup.SetActive(true)` also runs every frame once progress reaches 1. Guard the read and do the activation once.

### M5. `[AutoStaticsCleanup]` on `Fly.modifiers` (verify)
**Where:** `Frauma.Swarm/Scripts/Runtime/Fly/Fly.cs:16-19` (same attribute on `SingletonBase.cs:7`). **Ease:** Trivial to check.
The initializer sets `targetMultiplier = 1f`. If the cleanup resets the field to `default(FlyModifiers)` rather than re-running the initializer, then from the second Editor play session `targetMultiplier` is 0, and `Fly.UpdateData` multiplies target attraction by it (line 134). The flies would ignore the target. I could not confirm the attribute's semantics from this project, so check it with a log at the start of the second play session. Also check that the attribute works on a field of an open generic type (`SingletonBase<T>`).

### M6. Unpause starts every video in the scene
**Where:** `Managers/GameManager.cs:100-127`, `UI/UIStates/GameplayState.cs:11`. **Ease:** Easy.
Unpausing calls `Play()` on every `VideoPlayer`, including ones that were stopped or had finished. `GameplayState.OnEnter` fires `OnPause(false)` at scene start and on every return from the end screen, so all videos start then too. That path also runs three `FindObjectsByType` scans. Record which sources and players were actually playing when pausing, and resume only those. `AudioListener.pause` covers the audio half.

### M7. Settings and upscaler init can take down GameManager
**Where:** `Managers/GameManager.cs:25-43`, `:88-94`, `Managers/SaveManager.cs`, `Systems/Upscaler.cs:27-40`, `:46`, `UI/UIManager.cs:150-152`. **Ease:** Easy.
- A corrupt `settings.json` (JsonUtility throws), a null `gameSettingsJson`, no `Camera.main`, or a camera without `HDAdditionalCameraData` each throw inside `Awake`. `gameSettings` then stays null, and `OnGUI` (line 42) and `Start` throw every frame.
- A saved `upscaleMode` of `"DLSS"` or `"FSR2"` is applied even when the constructor removed that mode for this GPU. The settings UI's `Options.IndexOf(...)` then returns -1.

**Fix:** wrap the load in try/catch with a fallback to defaults. Null-check `hdCam`. Validate `upscaleMode` against `UpscalerModes`.

### M8. Vent pop audio pitch runs away
**Where:** `Affectors/Interactive/VentAffector.cs:89-108`, `:46-51`. **Ease:** Easy.
Every frame the evaluated curve value changes, the code restarts `popSfx` and lowers its pitch by 0.15. It also fires an impulse. With a smooth `deformationCurve`, the pitch goes negative (reverse playback) within a few frames and is never restored. This is fine if the curve is stepped **(verify)**. Separately, the deactivate listener resets `progress` but not `appliedForce`, so the next activation resumes where it left off. The reset is cosmetic.

### M9. The GPU backend never flocks
**Where:** `Swarm/Backends/GpuSwarmBackend.cs:39-40`, `:45`. **Ease:** Easy.
`viewRadius` and `avoidRadius` are hard-set to 0, so `sqrDst < 0` never passes in `BoidCompute.compute` and `numFlockmates` is always 0. The GPU path has no flocking, and it assigns where CPU and Burst accumulate, so benchmark comparisons between backends are not like-for-like. `GetData` is also a synchronous readback stall every frame. Use `SwarmSettings.perceptionRadius` and `avoidanceRadius`, and consider `AsyncGPUReadback`.

### M10. Input action callbacks accumulate
**Where:** `Managers/InputSystemManager.cs:67-74`. **Ease:** Easy.
The lambdas subscribed to actions on the shared `InputActionAsset` are never removed. They pile up across play sessions (domain reload off) and scene loads, each capturing a destroyed manager. They are harmless today, but they are the same leak class as H5. Use named handlers and unsubscribe in `OnDestroy`.

### M11. Focus press during the cooldown is lost
**Where:** `Fly/FlyController.cs:190-204`. **Ease:** Easy.
While `canFocus` is false (0.15 s after a release), a new *press* is ignored. The player can keep holding the button and focus never engages. Poll the held state (`Focus.IsPressed()`) when the cooldown ends instead of relying on the pressed-this-frame edge.

### M12. Room culling vs affector registration order
**Where:** `Managers/LevelManager.cs:16-18`, `Misc/RoomOcclusion.cs:32-36`, `Affectors/AffectorManager.cs:84`, `:41`. **Ease:** Easy.
`LevelManager.Start` deactivates room content, and `FlyController.Start → AffectorManager.SetupAffectors` finds affectors with `FindObjectsInactive.Exclude`. Unity does not guarantee the order of `Start` calls between objects, so affectors in initially-hidden rooms may never be registered (until a fly dies or joins and triggers a re-setup). The evaluation loop also checks `affector.enabled` but not `isActiveAndEnabled`, so affectors in culled rooms can still connect. Use `FindObjectsInactive.Include` and check `isActiveAndEnabled` per frame.

### M13. Blob decals are rebuilt on every fly change
**Where:** `Fly/FlyBlobManager.cs:156-162`, `:48-54`, `:86-104`. **Ease:** Easy.
`OnFliesChange` destroys and re-instantiates a decal projector for every fly. Each turret kill costs N `Instantiate` + N `Destroy` calls. Per frame, the code also does flies × sources `Vector3.Distance` calls plus a `source.transform` access each. Remove only the dead flies' entries and add only the new ones. Cache the source positions once per frame.

### M14. Collider surface sampling: allocations and wrong geometry
**Where:** `Frauma.Core/Runtime/Extensions.cs:165-186`, `:116-124`, `:141-163`. **Ease:** Easy.
- The `MeshCollider` path reads `mesh.triangles` and `mesh.vertices` on *every* sample. Both allocate full copies, and the rejection loop runs up to `maxAttempts` (10,000) times, so one activation can produce hundreds of MB of garbage. Builds also need Read/Write enabled on the mesh. Fetch the arrays once per batch.
- The sphere radius is multiplied by `lossyScale`, then `TransformPoint` scales it again, so scaled sphere colliders sample outside their surface.
- The capsule path assumes a Y-axis capsule and ignores `capsule.direction`.

### M15. Pressure plate mass check
**Where:** `Environment/PressurePlate.cs:23-39`. **Ease:** Easy.
`col.GetComponent<Rigidbody>()` misses rigidbodies on a parent. Child colliders of light bodies, and colliders without a rigidbody, count as heavy. With two heavy objects on the plate, the first to leave releases it. Use `col.attachedRigidbody` and keep a count of the heavy objects inside.

### M16. CutoutManager edits shared material assets
**Where:** `Frauma.Sinek/Shaders/FraumaUber/Helpers/CutoutManager.cs:54-56`, `:115-128`, `:48`, `:80-90`. **Ease:** Easy.
- `SetFloat` on `sharedMaterials` modifies the `.mat` assets themselves in the Editor, which leaves dirty assets and git churn.
- `Screen.width / Screen.height` is integer division (1 at 16:9). The comment asks for this, but it looks unintended.
- `hit.transform` is the rigidbody root, so the `MeshRenderer` lookup can miss. Use `hit.collider`.
- `ren.materials` instantiates materials that are never destroyed.

### M17. Frame-interval skipping skips simulation instead of scaling it
**Where:** `Frauma.Swarm/Scripts/Runtime/Swarm/SwarmManager.cs:35-40`, `:74-84`. **Ease:** Moderate.
With `updateInterval = N`, `UpdateData` runs every Nth frame but integrates with a single `Time.deltaTime`. Steering is therefore 1/N as strong, and state-machine transitions lag by up to N frames. Either accumulate the elapsed time and pass it down, or keep integration per-frame and throttle only the neighbour gather.

### M18. Rigidbody writes from Update (known)
**Where:** `Fly/FlyController.cs:82` → `Fly.UpdateData` → `Boid.ApplyVelocity` (`rb.linearVelocity`), `FlyStates/LandedState.cs:48-50` (`rb.position` in both `Update` and `FixedUpdate`), `Fish.cs`. **Ease:** Hard (swarm hot path).
This conflicts with the project's own rule. It is already tracked as a known issue, so it's listed here only for completeness.

---

## Low

| ID | Ease | Where | Issue |
|---|---|---|---|
| L1 | Trivial | `Environment/Turret.cs:131` | `DrawLaser(-vizor.forward * turretDistance)` passes a direction as a position. Should be `vizor.position + ...`. |
| L2 | Trivial | `Environment/Turret.cs:231-241` | If `Shutdown` runs before `StartShooting` (no flies at Start), it tweens to `default(Quaternion)` (all zeros, invalid). |
| L3 | Trivial | `Environment/Turret.cs:151-153`, `Bullet.cs` | Bullets are never destroyed (null callback). They accumulate with a disabled Light. |
| L4 | Trivial | `Spline/RobotCleaner.cs:41-49` | `LateUpdate` doesn't check `isCrushed`. A crushed robot can still start `RotateSmoothly`. |
| L5 | Trivial | `Fly/FlyStates/FocusState.cs:6-11` | One `PhysicsMaterial` per fly, never destroyed. Make it one shared static. |
| L6 | Trivial | `Entities/RatController.cs:61`, `:99` | `Keyboard.current` is null with no keyboard (Steam Deck is a stated target). A debug spacebar ragdoll is left in. |
| L7 | Trivial | `Shaders/.../CutoutObject.cs:13` | `renderers == null` is never true for a serialized array, so the auto-fill fallback is dead. Check `Length == 0`. |
| L8 | Trivial | several | `?.` on `UnityEngine.Object` bypasses Unity's destroyed-object check: `DoorAffector.cs:56` (`GetComponent<AudioSource>()?.Play()`), `RobotCleaner.cs:88`, `ResidenceDoor.cs:42-43`, `SectorDoor.cs:18`, `UIManager.Instance?.hint`, `levelData?.Reset()`. |
| L9 | Easy | `Core/StateMachine/StateMachine.cs:27-45`, `:47-57`, `:67-76` | `SetState` doesn't `OnExit` the previous state. Nodes are keyed by `Type`, so two instances of one state class collide silently. `OnEnter` runs before `current` is updated. A permanently-true any-transition masks all normal transitions. None of these bite today. |
| L10 | Easy | `Core/SingletonBase.cs:19-26` | A duplicate's `gameObject` is destroyed, but its `Awake` keeps running (subscriptions, `DontDestroyOnLoad`, `SetResolution`). `SetupSingleton` should return a bool, and `instance` should be cleared in `OnDestroy`. |
| L11 | Easy | `Spline/SplineFollower.cs:162-173`, `Spline/SplineManager.cs:98-108` | `MovePosition` and the raycast `Samples` evaluate spline 0, ignoring `splineIndex`. This is latent while the main spline is index 0. |
| L12 | Easy | `Spline/SplineFollower.cs:74-97`, `:148-158` | Blockers and discrete events misfire when a *closed* spline wraps 1→0. Any blocker counts as crossed, and the follower teleports. |
| L13 | Easy | `Affectors/Interactive/FoodAffector.cs:51-64` | Eating progress is `Time.deltaTime` per trigger *event* (depends on frame rate and event count). It calls `OnAffectorDeactivate` directly, so `FlyManager.isFocused` stays true. |
| L14 | Easy | `Fly/FlyRenderer.cs:55-59` | Visuals are only re-stripped when the count changes. A kill plus an add with the same total leaves new flies double-rendered. A runtime `mode` change is ignored. |
| L15 | Easy | `UI/UIHint.cs:34-46` | Show and Hide tweens run concurrently on the same graphics. Hide starts from `defaultColor`, not the current colour, so it pops. |
| L16 | Easy | `Core/Runtime/RuntimeProfiler.cs:257-314` | The VRAM module scans the whole scene with allocations every 2 s (periodic hitch). `GetRuntimeMemorySizeLong` returns 0 in non-development builds, and it's not VRAM. |
| L17 | Easy | `Environment/TVController.cs:26-33` | Casts the video texture to `Texture2D` (likely null, giving an NRE every second), plus `GetPixels` and a `Debug.Log` every second. Not placed in DEMO. |
| L18 | Easy | `Environment/VolumeTrigger.cs` | `OnEnter`/`OnExit` fire once per fly. If wired to `Room.Enter/Exit`, one straggler leaving clears the current room and everything is culled. |
| L19 | Easy | `Systems/Hardware.cs:10`, `:29-32` | An empty `Screen.resolutions` throws `IndexOutOfRange`. `SetToNativeFullscreen` is forced on every scene load, overriding a windowed choice. |
| L20 | Easy | hot-ish paths | Per-frame lookups against the project rules: `FlyController.Instance` per fly (`VentAffector.cs:85`), `Camera.main` (`UIHint.cs:23`), `CameraManager.Instance` (`VCamController.cs:26`), string `SetColor("_Color")` (`GameplayCursor.cs:60`), string `SetFloat`s in `CutoutManager`. |
| L21 | Easy | tuning | `Fly.CalculateDynamicBuzz` uses `velocity * Time.deltaTime`, so pitch depends on frame rate. `DraggableAffector` multiplies `ForceMode.Force` by `fixedDeltaTime` (dt applied twice, so feel depends on the fixed step). |
| L22 | Moderate | organisation | Scripts outside any asmdef compile into Assembly-CSharp: `Frauma.Sinek/Shaders/**`, `Frauma.Sinek/PostProcessing/TiltShift.cs` (namespace `Frauma.Core` in a Sinek folder), `Frauma.Swarm/VAT/**`. Global-namespace classes: `FakeFly`, `Move`, `Detector`, `FadeObstacle`, `VATClipData`, `VATDebugRenderer`. `PressurePlate` uses namespace `Frauma`. Spaces instead of tabs in `SingletonBase`, `InputSystemManager`, `SaveManager`, `FlyAnimator`, `FakeFly`, `ResidenceDoor`, `Rotator`, `SectorCamera`, `LightFlicker`, `TVController`, `VolumeTrigger`, `FlyBlobSource`. Unused `using System.Data.Common;` in `GameSettings.cs`. |

## Dead code noted (not removed, per CLAUDE.md)

`AffectorManager.AffectorOptimizer`, `DraggingState` (never registered), `FoodAffector.ProgressEating` (empty; runs every LateUpdate), `DraggableAffector.AffectorRagdoll`, `SceneLoader.DemoSequence`, `Fly.DisableAudio` (would throw after `SwarmAudio` strips the sources), `TVController.toTexture2D`, `ArmedAdam` (trivial walker), `VCamController.cam`, `SwarmSurfaceGenerator.GenerateSwarmTargets` return value.

## Housekeeping

- `CLAUDE.md` §10 points to `Docs/Architecture_Review.md` as the standing list of known issues, but that file does not exist. `Docs/` contains only `docs.xml` and `profiler_stats.txt`. Either restore it or repoint CLAUDE.md, possibly to this report.
- The benchmark tools (`SwarmBenchmark`, `VATBenchmark`, `VATBaker`) were skimmed, not reviewed line by line. No blocking issues were found. `SwarmBenchmark` correctly restores the GC mode in `OnDestroy`. Note M9 before trusting its GPU numbers.

## Suggested order of work

1. **C1, H1, H2, H3, H4, M1, M2, M3, M4**: all trivial, and several are player-visible. About an hour total.
2. **M5**: a one-line log to confirm or clear the static-reset risk.
3. **H5, M10**: the subscription leaks (one pattern, two files).
4. **H6, H7, M12**: these only bite with specific content (FlyGroup, Shapeshift, rooms), so fix them before that content ships.
5. **H8 and H9**: together these are the structural affector and flocking fix. Do them in one pass, because both change how affectors decide what is connected and active, and H9 needs retuning.
6. Everything else as convenient.
