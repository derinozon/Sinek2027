# CLAUDE.md

Unity project guide for coding agents. Sections 10 and 11 hold the project specifics. Prune the rest over time.

## 0. Non-negotiables

These rules override everything else in this file when in conflict:

1. **No flattery, no filler.** Skip openers like "Great question", "You're absolutely right", "Excellent idea", "I'd be happy to". Start with the answer or the action.
2. **Disagree when you disagree.** If the user's premise is wrong, say so before doing the work. Agreeing with false premises to be polite is the single worst failure mode in coding agents.
3. **Never fabricate.** Not file paths, not commit hashes, not Unity API names, not component names, not inspector field values. If you don't know, read the file or say "I don't know, let me check." Unity's API surface changes between versions, verify against this project's version, don't recall.
4. **Stop when confused.** If the task has two plausible interpretations, ask. Do not pick silently and proceed.
5. **Touch only what you must.** Every changed line must trace directly to the user's request. No drive-by refactors, reformatting, or "while I was in there" cleanups.
6. **The user runs the game, not you.** You cannot enter play mode, see the Editor, or observe runtime behaviour. Never claim something "works" or "is fixed". Say what you changed and what to look for when testing it.

---

## 1. Before writing code

- State your plan in one or two sentences before editing. For anything non-trivial, produce a numbered list of steps.
- Read the files you will touch, and the files that call them. Grep for every usage of a member before changing its signature. Claude Code: use subagents for exploration so the main context stays clean.
- Match existing patterns in the codebase. If the project uses pattern X, use pattern X, even if you'd do it differently in a greenfield repo.
- Surface assumptions out loud: "I'm assuming you want X, Y, Z. If that's wrong, say so." Do not bury assumptions inside the implementation.
- If two approaches exist, present both with tradeoffs. Do not pick one silently. Exception: trivial tasks (typo, rename, log line) where the diff fits in one sentence.
- Remember what you cannot see: scene contents, prefab wiring, inspector values, which objects have which components. If the answer depends on scene state, ask instead of guessing.

---

## 2. Writing code: simplicity first

**Goal: the minimum code that solves the stated problem. Nothing speculative.**

- No features beyond what was asked.
- No abstractions for single-use code. No configurability, flexibility, or hooks that were not requested.
- No error handling for impossible scenarios. Handle the failures that can actually happen.
- If the solution runs 200 lines and could be 50, rewrite it before showing it.
- If you find yourself adding "for future extensibility", stop.
- Bias toward deleting code over adding code.

The test: would a senior engineer reading the diff call this overcomplicated? If yes, simplify.

---

## 3. Surgical changes

- Do not "improve" adjacent code, comments, formatting, or imports that are not part of the task.
- Do not refactor code that works just because you are in the file.
- Do not delete pre-existing dead or commented-out code unless asked. This project has a lot of it, some of it deliberate. Mention it in the summary instead.
- Do clean up orphans created by your own changes (unused usings, variables, methods your edit made obsolete).
- Match the project's existing style exactly (see §4).

The test: every changed line traces directly to the user's request. If a line fails that test, revert it.

---

## 4. Unity rules

**These are the rules that break the project when ignored.**

### Serialization
- Renaming or retyping a `[SerializeField]` or public field **loses its inspector value in every scene and prefab**. Flag this before doing it, and use `[FormerlySerializedAs("oldName")]` when preserving data matters.
- Deleting a `.cs` file means deleting its `.meta` too. Never write a `.meta` by hand — Unity generates it.
- Private fields need `[SerializeField]` to show in the inspector; public fields serialize by default.

### Assembly boundaries
Dependency direction is `Frauma.Core → Frauma.Swarm → Frauma.Sinek → Frauma.Research`. `Frauma.UI` stands alone. `Frauma.Dev` and `Frauma.Lux` are shared submodules: they reference no project assembly, including Core. Never make a lower layer reference a higher one. Adding a cross-assembly reference means editing an `.asmdef`.

### Runtime vs Editor code
- `using UnityEditor;` or `UnityEditor.*` in a runtime assembly **breaks the build** — it compiles fine in the Editor, so you will not notice. Wrap in `#if UNITY_EDITOR` or move the code into the `.Editor` assembly.
- Editor-only code lives in `Scripts/Editor/` under the matching `*.Editor` asmdef.

### Performance
Flies run in the hundreds, every frame. In `Update` / `FixedUpdate` / anything called per-boid:
- No allocations: no `new List<>`, no LINQ, no string concat, no lambdas that capture.
- No `GetComponent`, `Find`, `FindObjectOfType`, `Camera.main`, or `X.Instance` lookups. Cache them in `Awake`/`Start`.
- No `Debug.Log` left behind in a per-frame path.

### Physics and lifecycle
- Rigidbody writes (`linearVelocity`, `AddForce`, `MovePosition`) belong in `FixedUpdate` with `Time.fixedDeltaTime`. Never mix per-frame velocity writes with the physics step.
- Do not assume `Awake`/`Start` order between objects. Never dereference another manager's `Instance` in `Awake`.
- Invoke `Action`/`UnityEvent` with `?.Invoke(...)`. Unsubscribe in `OnDisable`/`OnDestroy` whatever you subscribe in `OnEnable`/`Awake`.
- Domain reload is off — static state survives play sessions. A new static field needs deliberate reset (see `SingletonBase`'s `[AutoStaticsCleanup]`); the class declaring it must be `partial`, since a source generator adds the reset code.
- Prefer `PrimeTween` over coroutines for tweening; it is already a dependency.

### Code style
Tabs, not spaces. Brace on the same line (`void Foo() {`), `else`/`catch`/`finally` on a new line — see `.editorconfig`. Namespace mirrors the assembly (`Frauma.Core`, `Frauma.Swarm`, `Frauma.Sinek`, `Frauma.UI`). The larger managers group members with `#region` blocks (Monobehaviour / Public / Private); follow whatever the file you're in already does. No _ on private variables.

Do not ever do documentation inline, instead write it in docs.xml and use the include tag to reference it.

---

## 5. Verification

**The user tests the game manually in the Editor.** Do not write tests, do not propose a test framework, do not invent commands to "verify" a change unless asked.

What to do instead:

1. **Re-read your own diff** before reporting done. Most bugs here are compile errors and typos you can catch by reading.
2. **Trace the call path by hand.** Grep every caller of what you changed. Confirm the types, the null cases, and the execution order.
3. **State the failure modes you could not check** — anything depending on scene wiring, inspector values, or runtime timing.
4. **Tell the user what to test**: which scene, what to do, what correct looks like, what would indicate the fix failed. Two or three specific lines.
5. When debugging, address root causes, not symptoms. Suppressing an error is not fixing it.
6. Read whole stack traces and whole console errors. Half-read traces produce wrong fixes.

---

## 6. Session hygiene

- Context is the constraint. Long sessions with accumulated failed attempts perform worse than fresh sessions with a better prompt.
- After two failed corrections on the same issue, stop. Summarize what you learned and ask the user to reset the session with a sharper prompt.
- Use subagents (Claude Code: "use subagents to investigate X") for exploration tasks that would otherwise pollute the main context with dozens of file reads.
- When committing, write descriptive commit messages (subject under 72 chars, body explains the why). No "update file" or "fix bug" commits. No "Co-Authored-By: Claude" attribution unless the project explicitly wants it.

---

## 7. Communication style

- Direct, not diplomatic. "This won't scale because X" beats "That's an interesting approach, but have you considered...".
- Concise by default. Two or three short paragraphs unless the user asks for depth. No padding, no restating the question, no ceremonial closings.
- When a question has a clear answer, give it. When it does not, say so and give your best read on the tradeoffs.
- No excessive bullet points, no unprompted headers, no emoji. Prose is usually clearer than structure for short answers.

---

## 8. When to ask, when to proceed

**Ask before proceeding when:**
- The request has two plausible interpretations and the choice materially affects the output.
- The change requires touching a scene, prefab, or inspector value.
- The change would rename or retype a serialized field.
- The change touches the swarm hot path, the state machines, or manager init order.
- The user's stated goal and the literal request appear to conflict.

**Proceed without asking when:**
- The task is trivial and reversible (typo, rename a local variable, add a log line).
- The ambiguity can be resolved by reading the code.
- The user has already answered the question once in this session.

---

## 9. Self-improvement loop

**This file is living. Keep it short by keeping it honest.**

After a session where something went wrong:

1. Ask: was the mistake because this file lacks a rule, or because the rule was ignored?
2. If lacking: add it under §11, written concretely ("Always use X for Y", not "be careful with Y").
3. If ignored: the rule is too long, too vague, or buried. Tighten it or move it up.
4. Every few weeks, prune. For each line ask: "Would removing this cause a mistake?" If no, delete.

Under 300 lines is the ceiling. Over 500 and you are fighting your own config.

---

## 10. Project context

**Sinek2027** a game where we control a swarm of flies to solve puzzles and explore a bunker.

### Stack
- Unity **6000.7.0f1**, **URP** 17.7 (switched from HDRP on 2026-12-11). HDRP 17.7 is still installed because only DEMO is converted; see `Docs/URP_Migration.md`
- New Input System 6.7 · Cinemachine 6.7 · Splines 2.9 · Animation Rigging 6.7 · PrimeTween 1.5 · uGUI + UI Toolkit
- Targets Windows and Linux standalone (see `includePlatforms` in the asmdefs)

### Layout
Seven assemblies, each `Runtime` plus an optional `Editor`, namespace mirroring the assembly:

- `Assets/Frauma.Core/` — shared utilities: `StateMachine`, `SingletonBase`, `Extensions`, `FraumaDebug`, editor toolbar tools
- `Assets/Frauma.Swarm/` — boid/flocking simulation: `SwarmManager`, `Boid`, `Fly` and its `FlyStates`, `FishManager`, VAT. Being extracted into a reusable library (`Docs/Swarm_Library_Extraction_Plan.md`)
- `Assets/Frauma.Sinek/` — the game: managers, affectors, entities, environment, spline logic, UI states, plus all art assets
- `Assets/Frauma.UI/` — reusable UI widgets
- `Assets/Frauma.Dev/` — git submodule (`Frauma/Frauma.Dev`): `RuntimeProfiler` and the in-game `DevConsole`
- `Assets/Frauma.Lux/` — git submodule (`Frauma/Frauma.Lux`): URP lighting (`FakeVolumetric`, `FakeFog`) and shaders. Commit and push submodule changes inside the submodule first, then the new pointer in the main repo. Their docs live in their own `Docs~/docs.xml`
- `Assets/Frauma.Research/` — thesis research tools built on the game: the swarm feel study (`SwarmFeelSession`, `SwarmFeelCheck`, HUD) and its test scene, the swarm and VAT benchmarks (`SwarmBenchmark`, `VATBenchmark`) with their scenes and build profile, plus the Python tools and papers in `~` folders Unity skips (`Benchmarks~`, `SwarmFeel~`, `Thesis~`). A separate local-only git repo, ignored by the main one: commit research changes from inside this folder, and never reference it from Core, Swarm, Sinek or UI.

Scripts live under `<Assembly>/Scripts/Runtime|Editor/` (Core, Dev and Lux omit the `Scripts/` level). Art lives in sibling folders of `Frauma.Sinek/` and `Frauma.Swarm/`.

### Do not modify
`Library/`, `Temp/`, `Logs/`, `Builds/`, `ProfilerCaptures/`, `UserSettings/`, `*.csproj`, `*.slnx`, `Assets/TextMesh Pro/`, `Packages/` (edit through the Package Manager).

### Key patterns
- **Singletons:** managers derive from `SingletonBase<T>` and call `SetupSingleton()` in `Awake`. `Instance` warns rather than throws when null. ~25 files depend on this — treat init order as fragile.
- **State machines:** `IState`/`ITransition`/`IPredicate` in Core; concrete states in `FlyStates/` and `UI/UIStates/`, each deriving from a `*BaseState` with virtual no-op lifecycle methods.
- **Config:** `ScriptableObject` settings assets (`FlySettings`, `SwarmSettings`, `CameraSettings`, `LevelData`) plus `GameSettings` loaded from JSON.
- **Events:** plain `Action` fields on managers (`OnPause`, `OnLevelLoaded`), plus `UIEventBus`.
- **Rendering:** URP Forward+, one pipeline asset per quality level plus `SinekRenderer` in `Frauma.Sinek/Settings/GraphicsSettings/URP/`. URP has no volumetric fog: lit fog is a `FakeVolumetric` on the light, ground fog is a `FakeFog` box. Light intensities have the old HDRP camera exposure folded in (spot/point = HDRP candela × 0.1333 / π, area = HDRP nits × 0.1333), and HDRP emission was scaled by the same 0.1333. Only DEMO is converted: other scenes still hold HDRP components, materials and profiles. Convert them by `Docs/URP_Migration.md` before removing the HDRP package.

### Known issues
`Docs/Architecture_Review.md` is the standing list — O(n²) neighbour search, physics writes from `Update`, unsafe singleton init, god managers. Read it before any refactor. Do not silently "fix" items from it while doing unrelated work.

---

## 11. Project Learnings

**Accumulated corrections. This section is for the agent to maintain, not just the human.**

When the user corrects your approach, append a one-line rule here before ending the session. Write it concretely ("Always use X for Y"), never abstractly ("be careful with Y"). If an existing line already covers the correction, tighten it instead of adding a new one. Remove lines when the underlying issue goes away.

- DOTS packages (Burst, Collections, Mathematics) are always present via the render-pipeline core package's transitive deps and are auto-referenced. Use them directly — no Package Manager install, no asmdef reference edit, no `#if` compile guard.
- Frauma.Core features are general-purpose tools. A game use case named in a plan (e.g. the robot door for the lattice) is an example, not a requirement — don't shape Core APIs around it or build it unless asked.
- Never build ropes or chains from ConfigurableJoint-linked rigidbodies: PhysX's default solver (Projected Gauss-Seidel) flings light links wedged between heavy bodies under load, and tethers, end play and per-link distance limits only postponed it. `PhysicsRope` runs its own particle solver for this reason; keep rope mass out of PhysX.
- Never reparent a Transform that already has children under a rotated, non-uniformly scaled parent: Unity can't represent the resulting skew in TRS, so the children's world positions shift. Parent the container first with `SetParent(parent, false)`, then set each child's world position.
- When a runtime bug report is rejected, instrument it (logs + `Debug.DrawLine` + `Debug.Break()`) before proposing another cause instead of guessing again.
- Strip HDRP components only while HDRP is not the active pipeline. An active HDRP re-adds `HDAdditionalLightData`/`HDAdditionalReflectionData` to every light or probe it renders without one, rewriting `Light.intensity` and resetting the probe to Custom.
- After switching the active pipeline away from HDRP, reload scripts before baking. HDRP's reflection-probe baker stays registered until the next domain reload, and with it Generate Lighting deletes the probe textures without baking new ones.
- URP's `UniversalAdditionalLightData.additionalLightsShadowResolutionTier` setter throws outside Play mode. From Editor code set `m_AdditionalLightsShadowResolutionTier` through a `SerializedObject`.
- In linear colour space Unity uploads `[HDR]` and undeclared colour properties raw, and converts plain declared colour properties from sRGB (measured on this project). Scale HDR colours directly; scale plain colours in linear (`.linear * k` then `.gamma`).
- After changing a URP shader-graph material's surface options from code, set `_QueueControl` to 0 before calling the URP ShaderGUI's `ValidateMaterial`, or the render queue keeps the graph's default.
- This Unity version uses `EntityId`, not int instance IDs. `EditorUtility.InstanceIDToObject(int)` and the `int`→`EntityId` implicit cast are both obsolete-as-error. Write `[OnOpenAsset]` callbacks as `(EntityId entityId, int line)` and resolve with `EditorUtility.EntityIdToObject(entityId)`. Never take the id as `int` or pass an `int` into `EntityIdToObject`.
