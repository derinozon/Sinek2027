# HDRP to URP migration

The project renders with URP 17.7 since 2026-12-11. Only the DEMO scene (`Assets/Frauma.Sinek/Scenes/DEMO.unity`) and the assets it uses have been converted. This file records what changed, how values were converted, what does not match HDRP, and what is left.

A copy of the project from before the switch is at `../Sinek2027_HDRP_Backup_2026-12-11` (Assets, Packages, ProjectSettings, Docs, CLAUDE.md).

## State of the project

- **Active pipeline:** URP. `Assets/Frauma.Sinek/Settings/GraphicsSettings/URP/` holds one pipeline asset per quality level (`SinekLow`, `SinekMedium`, `SinekHigh`, `SinekExhibit`), the Graphics default (`SinekDefault`), and the shared renderer `SinekRenderer`. URP's global settings and default volume profile are in the same folder.
- **HDRP is removed** (2026-12-16), after every scene was converted. Its leftovers were cleaned up:
  - Deleted: the HDRP pipeline assets, volume profiles and `HDRPDefaultResources` in `Settings/GraphicsSettings/`, `FakeIndirect`, `DustParticleDiffusion`, `ProjectSettings/HDRPProjectSettings.asset`, and the 30 materials still on HDRP shaders. Prefabs and models that used them (Aquarium, FishManager, DustParticleSystem, AdamAffector, RatAffector, the KitchenShelf2, Painting, somonican and fish1 imports) now have empty material slots; no scene uses them.
  - Stripped HDRP's `AssetVersion` and `MaterialExternalReferences` sub-assets from every material.
  - Given a URP target: BlurShader, RimShader, ShapeshiftShader, SeeThrough v1 and v2, BrushStroke and FraumaVAT (AI). `BrushStroke.shader` was rewritten for URP and now applies URP's distance fog itself, as HDRP fogged opaques in a full-screen pass.
  - Not converted: `UIBlur.shadergraph`. It blurred by sampling HDRP's colour pyramid at a lower mip, which URP doesn't have; `UIBlurPass` replaced it. `FrostedGlass.shadergraph` (Frauma.Lux) still has only an HDRP target.
  - Graphs that have both targets still hold their inactive HDRP target data. Disabled collider-proxy MeshRenderers in DEMO and `RoboCleaner.prefab` still point at HDRP's `DefaultHDMaterial`, which no longer exists.
- **`com.unity.pipeline` was added** so the Unity CLI could drive the Editor during the conversion. Remove it in the Package Manager if it is not wanted.

### Renderer and pipeline assets

- Forward+, depth texture on, opaque texture on, copy depth **after opaques**. FakeVolumetric and FakeFog read `_CameraDepthTexture` in the transparent pass, which needs this copy-depth setting.
- HDR at 64-bit, MSAA off (the main camera uses TAA), HDR colour grading.
- Adaptive Probe Volumes, SH L1, GPU streaming on, as on the HDRP assets.
- Additional-light shadows on, 4096 atlas, tiers 512 / 1024 / 2048 (HDRP's punctual tiers), soft shadows, shadow distance 15 m (HDRP's max shadow distance).
- Reflection probe blending and box projection on.
- Renderer features: **Decal** (automatic technique) and **TiltShift**.

## Light conversion

HDRP lights are physical. In this project `Light.intensity` held HDRP's native unit: candela for spot and point lights, nits for area lights. On screen HDRP multiplied everything by the camera exposure. URP has no exposure by default, so the exposure is folded into the values.

**Exposure factor.** DEMO's global volume used *Use Physical Camera* exposure with +12 compensation. The Main Camera is at f/16, 1/200 s, ISO 200, which is EV100 14.64. The factor is `K = 1 / (1.2 * 2^(14.64 - 12)) = 0.1333`, computed with `ColorUtils.ComputeEV100` and `ColorUtils.ConvertEV100ToExposure`.

| HDRP | URP |
|---|---|
| Spot / point, candela `I` | `I * K / pi` |
| Rectangle / disc area, nits `I` | `I * K` |
| Light dimmer `d` on a realtime or mixed light | intensity also `* d` (HDRP ignored the dimmer for fully baked lights) |

The `/ pi` comes from URP's light model. URP's realtime punctual lights skip Lambert's `1/pi`, and URP's lightmapper delegate multiplies punctual lights by pi before baking, so the realtime and baked results stay consistent. Area lights reach the lightmapper without that factor in both pipelines.

**Lights HDRP used for one job only.** The room spots are `Spot Light.prefab`: a baked main light, a realtime *Fog Light* child (affects diffuse and specular off, lights only the volumetric fog), and a *Specular Light* child (affects diffuse off). URP has no per-light diffuse or specular switch, so:

- Fog-only lights (affect diffuse and specular off, or a light dimmer of 0) have their Light component **disabled** and carry a FakeVolumetric.
- Specular-only lights are **disabled**. Baked lights give no specular highlight in URP either, so those highlights are gone. To get them back, make the parent light Mixed (Baked Indirect mode gives realtime direct light plus baked bounce).
- The one realtime area light (FloorLamp `Area Light (2)`) is **Baked**. URP cannot render realtime area lights.

**Shadow resolution.** HDRP shadow levels 0, 1 and 2+ (or override sizes 512, 1024 and larger) map to the URP tiers Low, Medium and High.

## Fog

- **Global fog.** HDRP's fog (mean free path 30 m in every quality level's volume) is RenderSettings fog: Exponential, density `1/30`, colour black. HDRP's fog colour came from the sky, which had a multiplier of 0, so the fog only darkened toward black.
- **Volumetric fog.** Every enabled realtime or mixed spot or point light with *Affects Volumetric* on and a volumetric dimmer above 0 got a `FakeVolumetric`. Its density is `0.0311 * volumetric dimmer`, where 0.0311 is the fog albedo (0.934 average) divided by the mean free path (30 m). Spots with shadows get FakeVolumetric shadows and 16 samples; the rest get 8 samples. Fully baked lights got none, because HDRP never rendered them at runtime and they never lit the fog. The FakeVolumetric that was already on Corridor `Spot Light (2)/Fog Light` kept its own settings.
- **LightFlicker** used to dip HDRP's volumetric dimmer by `dimmingAmount`. It now dips the target's FakeVolumetric density, and the stored values were multiplied by 0.0311, so the dip is the same size as before.
- **Ground fog.** `LIGHTING/Volumes/Fog Volumes/BunkerFog` (a Local Volumetric Fog, 50 x 1 x 35.1 m, mean free path 1.7 m) is now a `FakeFog`. The object's scale is the old fog size and the density is `1/1.7`. FakeFog is unlit, while HDRP's fog was lit by the lights, so its colour is an estimate: fog albedo times the mean of the old lightmaps times K, which is (0.100, 0.085, 0.094) linear. Tune it by eye.

## Environment and baking

- The StaticLightingSky (FakeIndirect, a flat grey gradient sky of 0.561 x 1.144) is now flat ambient at `0.642 * K = 0.0856` linear. The skybox is removed and reflections use a custom, empty (black) cubemap, as HDRP's visual sky had a multiplier of 0.
- The cameras clear to black.
- Lightmaps, APV data and reflection probes were **rebaked under URP** with the existing `HighBake` lighting settings. The HDRP bakes were in unexposed units, about 7.5 times too bright for URP. As a check, the new lightmaps average 0.131 to 0.134 times the old ones, which matches K. The reflection probes were HDRP *Custom* probes and are now *Baked* with box projection and the HDRP blend distance. They were baked with the BakeEmissive spheres shown, as Generate Lighting does.
- HDRP registers its own reflection-probe baker when the Editor loads with HDRP active, and that registration survives a pipeline switch until the next script reload. Until then any probe bake fails ("HDBakedReflectionSystem only works with HDRP") and Generate Lighting deletes the old probe textures without writing new ones. Reload scripts after switching before baking.

## Cameras

- Main Camera: TAA High (from HDRP TAA High), post-processing on, volume mask Default. `HDDynamicResolution` is removed.
- FakeCamera: no AA, post-processing on.

## Volume profiles

The six DEMO profiles were converted in place: the HDRP overrides were replaced with URP ones and same-named parameters copied.

- **Tonemapping:** HDRP External with the "AgX - Medium High Contrast" LUT became URP's built-in **AgX** with default contrast (1.193) and mid grey (0.18). Compare it against the old look and adjust `agxContrast` if needed.
- **Bloom:** threshold 1.16 (gamma in both pipelines), intensity 0.124, scatter 0.7, half resolution, high-quality filtering.
- **Motion blur:** HDRP intensity 2 is clamped to URP's maximum of 1. Mode is Camera and Objects, quality Medium.
- **Depth of field (manual):** URP's Gaussian mode only blurs the far range, so the HDRP near-blur ranges are lost. Far start and end and high-quality sampling are copied, and max radius is HDRP far max blur / 8. DoF is inactive in the global profile and all the local FX volumes are inactive in DEMO.
- **Unchanged effects:** Vignette, chromatic aberration, lens distortion, film grain, shadows/midtones/highlights, lift/gamma/gain, Panini projection and screen-space lens flare copy over directly. TiltShift stays; it is now a URP override drawn by `TiltShiftFeature`.
- **Removed:** visual environment, gradient sky, exposure, HDRP shadow settings, diffusion profile list and fog have no URP volume equivalent. They are handled above or dropped.

## Materials

The materials DEMO depends on were converted in place: 191 HDRP/Lit, 4 HDRP/Unlit, 9 HDRP/Decal and 26 shader-graph materials.

- **HDRP/Lit to URP/Lit.**
  - Base colour, map and tiling, normal map and scale, surface type, blend mode, alpha clip and cutoff, double-sided and sort priority carry over.
  - The mask map becomes both the metallic/smoothness map (R and A) and the occlusion map (G). Occlusion Strength is `1 - AO remap min`. Smoothness is the smoothness remap max.
  - URP Lit cannot remap the metallic channel. Where the metallic remap was not 0..1 or the smoothness remap did not start at 0, a remapped copy of the mask map was baked next to the material as `<Material>_URPMask.png`. That affected 8 materials: SectorDoorFrameMat, SectorDoorMat, ColumnBase_MAT, Pipes_Red_MAT, TVGlass_MAT, Vent_MAT, Vent1_MAT and Vent2_MAT.
  - Emission is `HDRP emissive colour * lerp(1, K, exposure weight)`. Materials HDRP flagged *EmissiveIsBlack* for GI got the GI flag *None*; otherwise URP would switch their emission off.
- **HDRP/Unlit to URP/Unlit.** The emissive colour is added into the base colour; URP Unlit has no emission. On Bullet and Lazer the emission was about ten times the base colour, so their faint particle base map was cleared to keep them as evenly bright as they were in HDRP.
- **HDRP/Decal to `FRAUMA/FraumaDecal`** (`Assets/Frauma.Sinek/Shaders/FraumaDecal.shadergraph`). This is URP's decal graph plus a `_BaseColor` tint and `_DecalBlend` opacity, using HDRP's property names, so the values carried over unchanged. GPU instancing is on, which URP decals need. Decals only affect albedo: HDRP's smoothness effect (wet-looking blood) is gone.
- **Shader graphs.** A URP target was added next to the HDRP target in FraumaLit, FraumaUnlit, DissolveShader, BulbShader, GameplayCursor (with *Allow Material Override*, so each material keeps its own surface settings), BlobShadowShader (decal), and Arrows, RoundedCorners and HintCircle (canvas). Their graph-material values were converted too: `_Emissive_Color` (FraumaLit and FraumaUnlit) and `_Emissive_Power` (BulbShader) were multiplied by K, because HDRP pre-exposed shader-graph emission; base colours were not, because HDRP did not expose unlit colour. The FraumaLit and FraumaUnlit custom inspector (`FraumaShaderGUI`) is HDRP-only, so under URP those materials show URP's default shader-graph inspector.
- **UI blur.** HDRP's full-screen custom pass in `UI.prefab` is now the `UIBlurPass` component with `Hidden/Frauma/UIBlurPass`. `UIBlur.shadergraph` and `UIBlur.mat` are no longer used.

## Code changes

- `FakeVolumetric.shader`, `FakeVolumetricShadowCaster.shader` and `FakeFog.shader`: URP includes, depth texture, samplers and pass tag. FakeVolumetric also gets the pi factor and the TAA frame index from `FakeVolumetric.cs`.
- `TiltShift.cs`: a plain URP `VolumeComponent` now. The new `TiltShiftFeature.cs` renders it, and the shader blits with URP's `Blit.hlsl`.
- `LightFlicker.cs`: dips FakeVolumetric density instead of HDRP's volumetric dimmer.
- `FlyBlobManager.cs`: uses URP's `DecalProjector`, which has the same API.
- `Upscaler.cs`: modes Off and STP via the URP asset's render scale. URP 17.7 has no public runtime upscaler selection, so DLSS and FSR were dropped. `GameSettings.UpscaleMode` falls back to Off for saved modes that no longer exist.
- New `UIBlurPass.cs` and `UIBlurPass.shader`.
- `Frauma.Core.Runtime` and `Frauma.Sinek.Runtime` reference `Unity.RenderPipelines.Universal.Runtime`.

## Known differences from HDRP

- The seven HDRP materials that refracted (FlyTrapGlass, LighGlass, LightBulpGlass, MicrowaveCleanerGlass, TurretGlass_BaseMap, TVGlass, WashingMachineGlass) use `Frauma/Refractive Glass` (`Assets/Frauma.Sinek/Shaders/RefractiveGlass.shader`). It is URP Lit lighting plus HDRP's Planar and Sphere refraction models, absorption and Fresnel weighting, sampled from the opaque texture, and it reads HDRP's property names (`_RefractionModel`, `_Ior`, `_Thickness`, `_TransmittanceColor`, `_ATDistance`). Compared with HDRP: rough glass is not blurred (no colour pyramid; the opaque texture is half resolution, which softens it slightly), the refracted ray is a single depth-based estimate rather than a probe-proxy raycast, and only opaques show through, so transparents behind the glass (FakeVolumetric, FakeFog, particles) are hidden. The shader is not SRP Batcher compatible, and the default inspector does not set `_NORMALMAP`, `_METALLICSPECGLOSSMAP` or `_OCCLUSIONMAP` when a texture is assigned. No subsurface scattering.
- Specular-only lights are off (see above).
- GameplayCursor rendered after post-processing in HDRP. In URP it is an ordinary transparent, so TAA, motion blur and DoF apply to it.
- Near-range depth of field is gone, and the motion blur strength is capped at 1.
- DLSS and FSR are no longer settings options.
- The ground fog is unlit and its colour is estimated.
- HDRP's fog was height-based (base height 0, maximum height 50 m). URP's fog is uniform exponential distance fog.

## Frauma.Research

The Research scenes (Benchmark, SwarmFeel, VAT, RopeDemo), RatGame and SceneLoader were converted by a one-off menu tool, deleted after use. It used K = `1 / (1.2 * 2^14)` (HDRP's default automatic exposure) for all of them, not DEMO's, so the 100 000 and 130 000 lux suns became about 1.62 and 2.10. Benchmark, SwarmFeel, VAT and RatGame really used `OutdoorsSceneProfile` (exposure capped at EV100 13.5, Physically Based Sky, 200 m fog); that was ignored on purpose, so they come out about 1.4 times darker and without fog.

- Ambient is flat, (0.009, 0.014, 0.024) linear: HDRP's default HDRI sky times K. Cameras that cleared to the sky clear to that colour.
- `OutdoorsSceneProfile` got ACES tonemapping, bloom 0.2 and motion blur 0.5, which HDRP's default profile used to add. `Outdoors RayTracing Profile` is empty.
- SceneLoader only lost its HDRP camera data; its RenderSettings are unchanged.

Code and shaders changed alongside it:

- `SwarmBenchmark` reads render time from URP's `Inl_UniversalRenderTotal` marker instead of `HDRenderPipelineRenderCamera`. Its `renderMs` is not comparable with the HDRP runs in `Benchmarks~`.
- `FraumaVAT_Unlit.shader` is a URP shader now (URP includes, `UniversalPipeline` tag, `UniversalForwardOnly` pass). It no longer renders under HDRP.
- `VATShader.shadergraph` has a URP Lit target next to its HDRP target.

Not carried over from HDRP's default profile: SSR, ambient occlusion (0.5), contact shadows, fog (mean free path 400 m), and the 150 m shadow distance (URP's pipeline assets use 15 m).

## Converting another scene

The same steps apply. These are the traps hit on DEMO:

1. **Read every HDRP value before changing anything.** Converting a prefab removes the HDRP component from all of its instances, and instance overrides (intensity, volumetric dimmer) go with it.
2. **Do not leave a scene with HDRP components while HDRP is the active pipeline.** HDRP re-adds `HDAdditionalLightData` and `HDAdditionalReflectionData` to any light or probe it renders that lacks one, and in doing so rewrites `Light.intensity` and resets probes to Custom mode. URP is active now, so this only matters if HDRP is ever switched back on.
3. Use the exposure of the scene being converted. K above is DEMO's.
4. Lights shared through prefabs were converted with DEMO's K. If another scene used a different exposure, its overrides need their own factor.
5. URP's `additionalLightsShadowResolutionTier` setter throws outside Play mode. Set `m_AdditionalLightsShadowResolutionTier` through a `SerializedObject`.
6. After switching a shader-graph material's surface options, set `_QueueControl` to 0 (Auto) before validating it, or the render queue stays at the graph default.
7. Rebake lighting afterwards.

HDRP is no longer installed and the conversion scripts are deleted, so HDRP data can only be read from the backup copy.
