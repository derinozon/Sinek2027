# Architecture Issues and Recommendations

This is a companion to `CodeReport.md`, where the bug IDs (C1, H5, M12…) are defined. That report lists individual defects. This document explains the structural causes behind them and recommends an approach for each system. Each recommendation is sized for this project: a small team and a single game. It deliberately avoids DI containers, ECS rewrites and generic frameworks.

Each section follows the same layout: **Current shape** → **Problems** → **Recommended approach** → **Migration**. The migration steps are ordered so that each one leaves the game working.

---

## 0. Cross-cutting principles

Most bugs in `CodeReport.md` come from breaking one of these five rules. Apply them everywhere before any per-system work.

1. **Runtime state never lives on assets.** ScriptableObjects and `InputActionAsset`s outlive scenes. With domain reload off, they also outlive play sessions. Today, runtime state is stored on assets in three places:
   - `LevelData.levelCeiling`
   - `UIEventBus` subscribers
   - input action callbacks

   Assets should hold configuration only. Runtime state belongs in plain C# objects owned by a scene object, or in a runtime copy (`Instantiate(asset)`) made at load time.
2. **Whoever changes something is responsible for undoing it.** Affectors overwrite `fly.target`, `fly.Settings` and the static `Fly.modifiers`. Each one keeps its own "old value" to restore later, and that restore fails whenever the deactivate path doesn't run (H7, H8). Replace direct overwrites with overrides that are pushed and popped through the owner (see §4).
3. **Subscribe in `OnEnable`, unsubscribe in `OnDisable`, using named methods.** Anonymous lambdas cannot be unsubscribed. They are the root cause of H5 and M10.
4. **Initialization order is explicit, never implied.** `Start` order between objects is undefined. Any time one manager's `Start` depends on another manager's `Start`, it is a latent bug (M12). Use one scene entry point (§1).
5. **Compute once, read many.** Swarm-level facts such as centroid, bounds, average speed and fly count are recomputed separately (or approximated wrongly) by `AffectorManager`, `SwarmAudio`, `FlyBlobManager`, `DoorAffector` and `CameraManager`. The owner should compute them once per simulation step and expose them read-only.

---

## 1. Bootstrapping, singletons and scene flow

### Current shape
- About 10 managers derive from `SingletonBase<T>`. Each one pulls the others through `X.Instance` in `Start`.
- `GameManager` is recreated per scene. It builds the settings, which reach for `Camera.main` inside its `Awake`.
- `SceneLoader` (build index 0) immediately loads DEMO. `Rewind()` goes back to index 0.
- Pause, time scale, cursor state and audio pausing are split between `GameManager.TogglePause` and a lambda inside `UIManager.Start`.

### Problems
- Init order depends on luck:
  - Room culling runs before or after affector registration (M12).
  - The pause lambda misses the first `OnPause` call (C1).
- Global engine state (`Time.timeScale`, `Cursor`, `AudioListener`) has no single owner, so nothing resets it (C1).
- `SetupSingleton` destroys a duplicate, but the duplicate's `Awake` keeps running (L10).
- `OnLevelLoaded` fires before the new scene exists (M2).

### Recommended approach
**A persistent services layer plus one entry point per level scene.**

- **Services (live in `SceneLoader.unity`, `DontDestroyOnLoad`):**
  - `GameManager`, which becomes a thin `GameFlow`
  - `SettingsService` (§10)
  - `InputSystemManager`
  - `RuntimeProfiler`

  These hold anything that must survive a reload. `GameFlow` alone owns `Time.timeScale`, pause, cursor lock and scene loading. It exposes `Pause()`, `Resume()`, `RestartLevel()` and `LoadLevel(i)`, and always resets pause and time scale before loading. The existing `SceneLoader` scene already sits at index 0, so it becomes the bootstrap scene.
- **Level scene entry point:** one `LevelBootstrap` MonoBehaviour per level scene. Its `Start` calls `Initialize()` on the level managers in a fixed order:
  1. `LevelManager` (rooms)
  2. `FlyController` (flies)
  3. `AffectorManager`
  4. `CameraManager`
  5. `UIManager`

  Managers keep `SetupSingleton()` in `Awake` for lookup, but do no cross-manager work there or in their own `Start`.
- **`SingletonBase`:** `SetupSingleton()` returns `bool` so a duplicate can `return` out of `Awake`. Clear `instance` in `OnDestroy` when it equals `this`. Keep the warn-on-null getter.
- Use `SceneManager.sceneLoaded` for level-loaded notifications.

Don't introduce a service locator or a DI framework. With five managers, one explicit `Initialize()` call chain is easier to read and debug.

### Migration
1. Make `SetupSingleton` return bool and add the `OnDestroy` clear. This is behaviour-neutral.
2. Move `timeScale`, cursor and audio pause into `GameManager`, with a reset in the restart path. This fixes C1 structurally.
3. Add `LevelBootstrap` and move the cross-manager `Start` bodies into `Initialize()` methods one manager at a time. This touches scene wiring, so do it with the user in the Editor.
4. Make the services `DontDestroyOnLoad` in the bootstrap scene, and remove their duplicates from DEMO.

---

## 2. Core library (`Frauma.Core`)

### Current shape
`StateMachine`, `SingletonBase`, `BoundingShape`, `Extensions` (collider sampling), `FraumaDebug` and `RuntimeProfiler`.

### Recommendations
- **StateMachine.** The design suits both per-fly and UI use; fix the semantics rather than replacing it (L9):
  - `SetState` should `OnExit` the current state.
  - `ChangeState` should set `current` *before* calling `OnEnter`.
  - Evaluate the from-state's transitions first, then the any-transitions whose target differs from the current state. That stops a permanently-true any-transition from masking everything.
  - Key nodes by instance, not by `Type`.
- **Surface sampling.** Replace the per-call static extension methods with a small `SurfaceSampler`-style cache object. Build it once per collider: area-weighted triangle table, world-space transform, correct handling of capsule direction and sphere scale. Sampling then becomes allocation-free, which fixes the M14 garbage. `Frauma.Sinek.SurfaceSampler` already exists as a serialized wrapper; let it own the cache.
- **BoundingShape.** The per-frame refresh is fine. Stop `Room` from inheriting `BoundingShape`, and compose them instead (§9). That keeps Core free of game concepts.
- **RuntimeProfiler.** Keep it as a debug tool. Move the VRAM scan to an on-demand button or a much longer interval, and label it "Tracked asset memory" (L16).
- Core should remain dependency-free apart from Unity packages. It already is; keep it that way.

---

## 3. Swarm simulation (`Frauma.Swarm`)

### Current shape
- `Boid` is a MonoBehaviour with public scratch fields (`avgFlockHeading`, `centreOfFlockmates`…).
- The backends (`CPU`, `Burst`, `GPU`) *write into* those fields, then call `boid.UpdateData()` from inside their own loop.
- `Fly.UpdateData` runs the per-fly state machine, computes steering, integrates velocity, and writes `rb.linearVelocity`. It is driven from `FlyController.Update`.
- The backends disagree on semantics: CPU and Burst accumulate forever, while GPU assigns with a radius of 0 (H9, M9).
- Frame skipping skips the whole simulation (M17).

### Problems
- There is no separation between **gather** (neighbour aggregates), **steer** (forces) and **integrate** (physics). That forces the backends to call back into MonoBehaviours, and makes Burst and GPU only partial accelerations.
- Physics writes happen in `Update` (M18).
- The flock "centre" is per-fly scratch data that other systems read as if it were a swarm centroid (H9).
- Game concepts leak into the library: layer name strings (`"Affector"`, `"FlyInteraction"`), buzz audio on `Fly`, and `LandedState` depending on `connectedAffector`. This blocks the planned library extraction. The extraction plan `Docs/Swarm_Library_Extraction_Plan.md` is referenced in CLAUDE.md but is not in `Docs/`.

### Recommended approach
**A data-oriented simulation owned by the manager, with MonoBehaviours as views.**

```
FlyManager.FixedUpdate():
  1. Snapshot   : positions/velocities -> NativeArray<BoidState>      (from Rigidbody)
  2. Gather     : backend fills NativeArray<BoidNeighbourhood>        (assign, never accumulate)
  3. SwarmStats : centroid, bounds, avg speed, count                   (one reduction)
  4. Steer      : per-boid acceleration from neighbourhood + target    (Burst job)
  5. Apply      : rb.linearVelocity = v                                (main thread, FixedUpdate)
```

- **Backend contract:** `void Gather(NativeArray<BoidState> input, NativeArray<BoidNeighbourhood> output, in SwarmSettings s)`. Backends never touch MonoBehaviours or call `UpdateData`. The CPU backend stays as the readable reference. Burst becomes the default. GPU is optional, uses the real perception radii and reads back asynchronously.
- **Neighbour search:** the current design is "everyone sees everyone" (`ignorePerception`). Keep that as a mode, since it is O(n) with a reduction. When real perception radii are wanted, add a uniform spatial hash in the Burst gather. Don't build an octree.
- **SwarmStats:** a read-only struct on `FlyManager` (`Centroid`, `Bounds`, `AverageSpeed`, `Count`), computed in step 3. `AffectorManager`, `SwarmAudio`, `FlyBlobManager`, `CameraManager` and `DoorAffector` read it and stop recomputing it. This removes the "fly[0].centreOfFlockmates" dependency entirely.
- **Target, focus and modifiers are per-manager inputs, not statics.** Replace `Fly.modifiers` (static) with a field on `FlyManager` that the steer step reads. The per-fly target becomes an index into a manager-owned target array (§4 explains the override stack).
- **Frame budget:** throttle only the Gather step (reuse last frame's neighbourhood). Steer and apply always run with the correct dt.
- **Library boundary:** layer masks and names come from `SwarmSettings` or `FlySettings` as serialized `LayerMask`/`int` fields. Buzz audio moves to Sinek (or stays with `SwarmAudio`, which is already aggregate). The Swarm assembly should not know that "affectors" exist. `FlyAffector` is the one exception; it can stay, as the generic "interaction zone" concept.

### Fly state machine
Most per-fly transitions are really **swarm-level** conditions (`manager.isFocused`, `connectedAffector != null`). Every fly evaluates the same closures every frame. Recommended split:
- **Swarm mode** (Flying / Focus / Seeking) lives on `FlyManager` as one small state machine, and broadcasts the mode to the flies by setting a field.
- **Per-fly state** is reduced to the part that really is individual: Free vs Landed (plus Dead). Landing is decided from contact or distance per fly.

This removes N×3 predicate evaluations per frame, and makes the "landed" rules (layer swap, freeze, teleport) one explicit per-fly transition.

### Migration
1. Make the backends assign normalized averages instead of accumulating (fixes H9). Retune weights in the Editor.
2. Add `SwarmStats` to `FlyManager` and switch the affector, door, audio and blob consumers to it.
3. Move integration and `rb` writes into `FlyManager.FixedUpdate`. Leave `Fly.UpdateData` computing acceleration only (fixes M18). This is hot-path work, so profile before and after with `SwarmBenchmark`.
4. Introduce the NativeArray snapshot and the Burst steer job. At that point `Boid`'s public scratch fields can be deleted. That is a serialization change, but they are `[HideInInspector]`, so no data is lost.
5. Collapse the per-fly state machine to Free/Landed/Dead with a swarm-level mode.

---

## 4. Fly membership, targets and overrides

### Current shape
- `FlyManager.flies` is an array. It gets reallocated on every add or kill.
- `OnFliesChange` tells listeners to rebuild everything:
  - `AffectorManager` re-scans the scene.
  - `FlyBlobManager` destroys and recreates every decal (M13).
  - `SwarmAudio` re-strips audio sources.
- Affectors write `fly.target`, `fly.Settings` and the static `Fly.modifiers` directly. Each one keeps its own restore values (`oldFlyTarget`, `originalSettings`, `oldModifiers`) and creates temporary `GameObject`s as targets.
- `FlyGroup` *is a* `FlyManager` whose flies are never initialized (H6).

### Recommended approach
- **Delta events:** `OnFlyAdded(Fly)` and `OnFlyRemoved(Fly)`, alongside or replacing `OnFliesChange`. Listeners update incrementally. Keep a `List<Fly>`, removing with swap-back and reusing capacity.
- **Watchlists reference the manager, not copied arrays.** An affector asks `FlyManager` for its flies when it needs them, instead of holding a snapshot handed out by `SetupAffectors`.
- **Override stack for targets, settings and modifiers.** `FlyManager` owns:
  - a default target (the fly-target transform)
  - a stack of `SwarmOverride` entries: `{ owner, Vector3[] or Transform[] perFlyTargets, FlySettings settings, FlyModifiers modifiers }`

  An affector calls `Push(this, override)` on activate and `Pop(this)` on deactivate. The effective values are always "top of the stack, else default". Restoration is automatic and order-independent. If an owner is destroyed or disabled, `FlyManager` pops it. This removes every `oldFlyTarget`/`originalSettings` field and the H7/H8 restore bugs.
- **Per-fly targets as positions, not GameObjects.** `SurfaceSampler.SpawnFlyTargets` creates `GameObject`s just to hold positions. Store `Vector3` offsets local to the affector's transform instead, which works for moving objects. Only use `Transform` targets when the target is a real bone or anchor (Shapeshift).
- **FlyGroup becomes a spawner/container, not a manager.** It holds dormant flies, which run no simulation or keep a trivial idle hover. On trigger it calls `mainManager.Absorb(flies)`, which initializes and adds them in one call.

---

## 5. Affector (interaction) system

### Current shape
- `AffectorManager` polls every affector's bounds against every fly each frame and assigns `flyManager.connectedAffector` by importance.
- `FlyManager.EnterFocusMode`/`ExitFocusMode` invoke that affector's `UnityEvent`s.
- Behaviour is wired in each subclass's `Awake` by chaining `AddListener` lambdas onto its own events. `VentAffector` even rewires its listeners at runtime.
- Affectors call `UIManager.Instance.hint` directly.
- Registration happens through `FindObjectsByType(Exclude inactive)`, re-run whenever the flies change.

### Problems
- Selection and activation are not separated. `connectedAffector` can change under an active interaction (H8).
- Lifecycle logic hides inside listener lambdas, which makes order-dependent chains hard to follow: `DoorAffector` has two deactivate listeners, and `DraggableDoor` adds another on top of its base class's.
- Registration is racy with room culling (M12) and ignores later-spawned affectors.
- Each affector re-implements target and settings swapping (see §4).

### Recommended approach
Three explicit layers:

1. **Registry.** Affectors register in `OnEnable` and unregister in `OnDisable` with `AffectorManager` (a static list or the singleton). There are no scene scans, and room culling is handled for free because disabled affectors unregister.
2. **Selection (`AffectorManager`).** Once per step, using `SwarmStats`:
   - Candidates are the registered affectors within `activationDistance` of the swarm centroid.
   - Score them by importance, then distance, with a small hysteresis margin so the selection doesn't flicker at boundaries.
   - Selection is **frozen while an interaction is active**.

   It raises `CandidateChanged(old, new)`. The hint UI listens to this, so affectors no longer talk to `UIManager`.
3. **Interaction session (`FlyManager`).**
   - `BeginInteraction()` takes the current candidate. If the fly count is too low it raises `InsufficientFlies`; otherwise it calls `affector.Activate(session)`.
   - `EndInteraction()` always calls `Deactivate` on **the same affector** that was activated. It also runs when that affector is disabled or destroyed, or when the swarm drops to zero flies.

   The session object gives the affector access to the override stack and to the flies.

Inside affectors:
- Replace `AddListener` chains with `protected virtual void OnActivate()`, `OnDeactivate()`, `OnFliesEnter()` and `OnFliesExit()`. Subclasses call `base`. The `UnityEvent`s stay public and are invoked by the base class **for designer hooks only**, such as sounds and markers set in the inspector.
- Shared behaviours become small components or strategies rather than subclass depth. The current depth is `FlyAffector → InteractiveAffector → DraggableAffector → DraggableDoor/VentAffector`. For example, the "pull the rigidbody" logic (`DraggableAffector.FixedUpdate`) could be a `DragBehaviour` that Vent and DraggableDoor also use, and "open when N flies landed" a `LandedThreshold` condition. Aim for at most two levels of inheritance.
- Puzzle side effects (disable a spline blocker, change camera, play audio) should be wired as `UnityEvent`s in the inspector where possible. Serialized `SplineMarker` fields on affectors ("Temp solution" in `DoorAffector`) are the thing to phase out.

### Migration
1. Add self-registration (`OnEnable`/`OnDisable`) and delete the scene scans (fixes M12).
2. Add "active affector" tracking in `FlyManager` so the deactivate call is guaranteed (fixes H8 with a small diff).
3. Introduce the override stack (§4) and port the affectors one at a time: Door → Draggable → Food → Vent → Shapeshift.
4. Convert the listener chains to virtual methods during the same port.
5. Move the hint UI to `CandidateChanged`.

---

## 6. Input

### Current shape
- `InputSystemManager` wraps an `InputActionAsset`. It turns `started`/`canceled`/`performed` callbacks into "this frame" booleans, which it clears in `LateUpdate`.
- `FlyController` picks a `FlyInputDriver` (gamepad or mouse, with auto-switching). The driver design is good.
- `RatController` reads `Keyboard.current` directly (L6).

### Recommendations
- Drop the callback-driven edge flags. `InputAction.WasPressedThisFrame()`, `WasReleasedThisFrame()` and `IsPressed()` already exist and are frame-correct for any reader in `Update`. That removes the lambdas (M10), the `LateUpdate` clearing race, and the dropped press during the focus cooldown (use `IsPressed()` when the cooldown ends, M11).
- Keep `InputSystemManager` as the single owner of the asset. Enable and disable action **maps** per game state (Player vs UI) from the UI state machine, instead of leaving both enabled all the time.
- Gameplay code should never touch device classes (`Keyboard.current`, `Mouse.current`). Add actions to the asset instead. `ReadPointerDelta` should become a `Look`/`Point` action read.
- Keep the `FlyInputDriver` abstraction as it is. It is the cleanest part of the codebase.

---

## 7. Camera

### Current shape
- `CameraManager` computes tilt, pan and zoom from steering, and writes Cinemachine Recomposer and PositionComposer values every frame.
- `CameraAnimation` (a ScriptableObject) writes the manager's public `anim*` fields from spline events.
- `ChangeCamera` deactivates every `CinemachineCamera` in the scene and activates one.
- `VCamController` reads `CameraManager.Instance` every frame.

### Recommendations
- **Switch cameras with Cinemachine priority, not `SetActive`.** Keep a serialized list of cameras, and raise the priority of the requested one, or use `Prioritize()`. Blends then work as authored, and there is no scene scan.
- **Additive contributions instead of shared public fields.** `CameraManager` keeps a base composition plus a small list of contributors: steering tilt and pan, `CameraAnimation` from spline progress, affector-specific offsets. It sums them once per frame. Contributors call `SetContribution(this, values)` and `Clear(this)`. This replaces `animTilt`/`animPan` being overwritten by whichever script ran last.
- Store the tween handles from `ChangeFOV`/`ChangeDistance` and stop the previous one before starting a new tween.
- `CameraAnimation` is currently configuration mixed with behaviour. Keep the asset as data (curves), and let `CameraManager` evaluate it.

---

## 8. UI

### Current shape
- `UIManager` is a god object. It holds the state machine, bus subscriptions, pause-side effects, settings binding, UI SFX, menu fade, end screen, hint and fader.
- States change through `should*` booleans set by events and polled by `FuncPredicate`s.
- Subscriptions to `UIEventBus` (a ScriptableObject) leak (H5).

### Recommendations
- **Split `UIManager` along responsibilities:**
  - `UIManager` keeps the state machine and screen visibility only.
  - `SettingsPresenter` binds the settings widgets to `SettingsService`, both ways.
  - `UIAudio` plays hover and click sounds.
  - `HintPresenter` shows the affector hint and listens to `CandidateChanged` (§5).
- **Requests, not flags.** Keep the state machine, but have bus handlers call `RequestPause(bool)`, `RequestSettings(bool)` and so on. Those set the flags in one place. A request no longer has to be a flag toggled in several places, and the end screen stops acting as a global any-transition with a sticky flag.
- **Pause belongs to `GameFlow`** (§1). `PauseState.OnEnter` calls `GameFlow.Pause()`, and UI code no longer touches `Time.timeScale` or `Cursor`.
- **Event bus hygiene:** subscribe in `OnEnable` and unsubscribe in `OnDisable` with named methods. Also call `ClearActions()` from a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` hook so an Editor play session always starts clean. That is the standard fix when domain reload is off.
- Menu fades: replace the `FadeOutMenu` coroutine with PrimeTween and `useUnscaledTime`. That matches project conventions and cannot hang when `timeScale` is 0.

---

## 9. Level, rooms and occlusion

### Current shape
- `LevelData` (a ScriptableObject) holds the floor and ceiling defaults *and* the runtime values. `FlyController.SetCeilingHeight` writes into the asset, and `Reset()` papers over it.
- `RoomOcclusion` activates and deactivates each room's object lists, with room changes driven by `Room.Enter/Exit` calls. Those calls come from triggers, and `VolumeTrigger` fires once per fly (L18).
- `Room` inherits `BoundingShape`.

### Recommendations
- **Split `LevelData` into config and state.** The asset keeps the defaults and the graph. A plain `LevelState` object on `LevelManager` holds the current floor and ceiling, initialized from the asset at load. Nothing writes to the asset at runtime.
- **Drive room changes from the swarm centroid.** Each Room already *is* a bounding shape. `LevelManager` tests `SwarmStats.Centroid` against the room shapes, which is a cheap test even every few frames, and calls `EnterRoom` on change. Per-fly triggers become unnecessary, and the "one straggler culls everything" flicker disappears.
- Compose `Room` with a `BoundingShape` instead of inheriting from it, so Core stays generic.
- Culling by `SetActive` also disables gameplay objects, so the affector registry must be enable-driven (§5). Consider culling renderers or lights only (a per-room `Renderer[]`/`Light[]` toggle) to keep puzzle logic alive in adjacent rooms.

---

## 10. Settings, save and platform

### Current shape
- `GameSettings`' constructor and property setters apply side effects immediately: quality level, vsync, `AudioListener.volume`, upscaler.
- The constructor also sets `targetFrameRate = 900`, and builds an `Upscaler` that writes the active URP pipeline asset's render scale (a project asset, so Editor play sessions change it on disk).
- `GameManager` recreates all of this per scene. The file is saved only on quit or rewind.
- `Hardware` forces native fullscreen on every scene load.

### Recommendations
- **Separate data, application and validation:**
  - `GameSettingsData` is plain serializable data with a `version` field.
  - `SettingsService` (persistent, §1) does `Load()` with try/catch and a fallback to defaults, then `Validate()`, which clamps quality indices and replaces unsupported upscaler modes. It exposes `Apply()`, which is idempotent, and `Save()`.
  - Applying camera-dependent settings is done by a small **per-camera component** (`CameraUpscaler` on the camera) that reads the settings in `OnEnable` and on a `SettingsChanged` event. `Camera.main` is never touched at construction time.
- Save when a value changes (debounced) or when a settings screen closes, not only on quit and rewind. A crash currently loses changes.
- Platform policy (fullscreen mode, frame cap) is applied once by the persistent bootstrap and stored as settings. It is not re-forced per scene.
- Keep the debug overlay (`DebugSettings`) inside `RuntimeProfiler` rather than in `GameManager.OnGUI`.

---

## 11. Splines and followers

### Current shape
- `SplineManager` wraps a `SplineContainer` plus an index.
- `SplineFollower` moves along it and evaluates blocker and event markers every frame.
- `FlyCart` blends onto a secondary loop.
- `RobotCleaner` reuses the follower through an overridden `Update`.

### Recommendations
- **All evaluation goes through `SplineManager` using `splineIndex`.** `SplineFollower.MovePosition` and the raycast sampling use `splineManager.spline` directly and evaluate spline 0 (L11). Make `spline` private and expose only indexed methods.
- **One spline-position type that knows about wrapping.** The blocker and event crossing tests assume an open spline (L12). Centralize "did we cross t between prev and next" in `SplineManager.Crossed(prev, next, t)`, which handles the closed-loop wrap, and use it for blockers, discrete events and continuous zones.
- **Markers register with their spline.** Today followers collect markers with `GetComponentsInChildren` once in `Awake`, so markers added or enabled later are only honoured if they already existed. Have markers register on `OnEnable`, sorted by `splinePosition`. That turns the per-frame scan into a range check.
- `FlyCart`'s blend logic is sound. Keep it, but move the tuning constants into a small settings asset if more loops appear.

---

## 12. Puzzle and environment scripts

### Current shape
These are many small MonoBehaviours (Turret, RobotCleaner, doors, pressure plate, sleeping human, TV, lights). They share some patterns:
- **Identity by string:** `col.gameObject.name == "Door"`, `hit.collider.name == "UnlitFloor"`, `LayerMask.NameToLayer(...)` inline.
- **Implicit scene coupling:** `FindAnyObjectByType<SectorDoor>()` in `Turret`, `FlyController.Instance` / `UIManager.Instance` reached from deep inside entity code.
- **Game-over triggered by a turret:** `Turret.KillFly` fades the UI and calls `UIManager.Rewind` itself.
- **Coroutine-based tweening** mixed with PrimeTween.

### Recommendations
- **Serialized references and `LayerMask` fields** instead of names and scene searches. Identity checks use components (`TryGetComponent<ResidenceDoor>`), not names.
- **Gameplay outcomes go through the owner.** Killing a fly is `FlyManager.Kill(fly)`. "All flies dead" is an event on `FlyManager` that `GameFlow` answers (fade → restart). Entities never call UI or scene flow directly.
- **Puzzle wiring through `UnityEvent`s** on the puzzle object (`OnSolved`, `OnFailed`), so designers connect doors, cameras and markers in the inspector. Scripts stop reaching across the scene.
- **Use PrimeTween for timed visuals.** Most coroutines here (`RotateSmoothly`, `LerpPitch`, `GoTowards`, `MuzzleFlash`, `FadeOutMenu`) are tweens, and converting them makes them stoppable and `timeScale`-aware.
- **Pool short-lived objects** (bullets, temp targets), or at least destroy them on completion.
- Debug or prototype scripts (`TVController`, `RatController` input, `ArmedAdam`, `Legacy/*`) move to a `Debug`/`Prototype` folder with its own asmdef that is excluded from builds, or get deleted.

---

## 13. Rendering helpers

### Current shape
- `FlyRenderer` draws instanced strokes and bodies, and disables the GameObject visuals it replaces at runtime.
- `CutoutManager` toggles shader floats on shared materials (so on the assets) and instanced materials.
- `DisplacementObject` and `SmearController` use global or instanced properties correctly.
- `FlyBlobManager` has one URP decal projector per fly.

### Recommendations
- **CutoutManager: global properties plus a per-renderer MaterialPropertyBlock.** Set `_CutoutPos`, `_CutoutSize` and `_FalloffSize` with `Shader.SetGlobal*` once per frame, as `DisplacementObject` already does. Mark occluders per renderer with `MaterialPropertyBlock` (`_ENABLE_CUTOUT = 1`), or with a rendering layer mask the shader tests. Material assets are never modified, and there is no material instancing (M16). If `_ENABLE_CUTOUT` is a shader *keyword*, use a float branch instead so an MPB can drive it.
- **FlyRenderer: pick one path per build.** If instancing is the target, the fly prefab should not ship with the stroke and body renderers, and `StripFlyVisuals` goes away (fixes L14). Feed the matrices from the §3 snapshot arrays to avoid per-fly `transform` access.
- **Blob decals:** hundreds of decal projectors is costly (true in URP as in HDRP). Once the swarm has a snapshot array, consider a single instanced shadow-blob mesh projected in the shader, or cap the number of decals to the N nearest flies to each light source.

---

## 14. Audio

- `SwarmAudio` (aggregate bed plus nearest-fly accents) is the right model. Make it the only swarm audio path: remove `buzzSource`/`buzzhitSource` from the fly prefab and from `Fly`, rather than destroying them at runtime. Collision hits become aggregate too: `FlyManager` counts impacts per step, and `SwarmAudio` plays a hit layer scaled by that count.
- Pausing audio should use `AudioListener.pause` (with UI sources set to `ignoreListenerPause`) instead of scanning every `AudioSource` (M6).
- Consider routing through an AudioMixer (SFX / UI / ambience groups). The settings volume then maps to mixer parameters instead of `AudioListener.volume`.

---

## 15. Assemblies and project layout

- Put every runtime script in an asmdef:
  - `Frauma.Sinek/Shaders/**/*.cs` and `Frauma.Sinek/PostProcessing` go into `Frauma.Sinek.Runtime` (or a `Frauma.Sinek.Rendering` asmdef). `TiltShift` moves to namespace `Frauma.Sinek`.
  - `Frauma.Swarm/VAT/**` goes into `Frauma.Swarm.Runtime`, or a `Frauma.Swarm.VAT` asmdef with `VATBaker` in an Editor asmdef instead of `#if UNITY_EDITOR`.
  - `Legacy/**`: delete it, or give it an asmdef with no platforms so it doesn't ship.
- No global-namespace types, and namespaces match assemblies (`PressurePlate` → `Frauma.Sinek`).
- Keep the dependency direction `Core → Swarm → Sinek`. After §3, Swarm should depend only on Core, Burst, Collections and Mathematics. Sinek types (affector subclasses, UI, input) must never leak back.
- Restore `Docs/Architecture_Review.md` or point CLAUDE.md at this file. CLAUDE.md also references `Docs/Swarm_Library_Extraction_Plan.md`, which is not in `Docs/`.

---

## Roadmap

Order chosen so each phase unblocks the next. Behaviour changes stay small until phase 4.

| Phase | Work | Fixes (CodeReport) | Risk |
|---|---|---|---|
| 1. Hygiene | Subscribe/unsubscribe discipline; `SetupSingleton` bool; pause and timeScale owned by GameManager; InputAction `WasPressedThisFrame` | C1, H5, M10, M11, L10 | Low |
| 2. Ownership | Affector self-registration; guaranteed deactivate of the active affector; `LevelData` config/state split; settings load/validate | H8, M7, M12 | Low–Medium |
| 3. Swarm stats | Backends assign instead of accumulating; `SwarmStats` on FlyManager; consumers switch to it; delta fly events | H9, M13 | Medium (retune flocking) |
| 4. Overrides | Override stack for targets, settings and modifiers; port affectors one by one; FlyGroup as spawner | H6, H7, M5 | Medium |
| 5. Simulation | FixedUpdate integration; NativeArray snapshot; Burst steer; per-fly state reduced to Free/Landed | M17, M18 | High (hot path; benchmark before and after) |
| 6. Bootstrap | Persistent services scene + `LevelBootstrap`; UIManager split; CameraManager contributions | M2, M6 | Medium (scene wiring, do together in the Editor) |
| 7. Rendering/audio | Cutout via globals/MPB; single instanced fly path; aggregate-only audio | M16, L14 | Low–Medium |

Phases 1–2 can be done in small PRs without scene changes except where noted. Phases 3–5 change how the swarm feels, so each should land with a benchmark run and a playtest of every puzzle in DEMO.
