using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.HighDefinition;

namespace Frauma.Sinek.Editor {
	// Custom material inspectors for the FRAUMA/FraumaLit and FRAUMA/FraumaUnlit shader graphs.
	// They reuse HDRP's native Surface Options / Transparency / Tessellation / Advanced Options
	// blocks so those keep working exactly like a stock HDRP shader, and replace the flat
	// "Exposed Properties" dump with HDRP-styled foldout sections (Surface Inputs, Emission, ...).
	//
	// Wired up through the shader graph's "m_CustomEditorGUI" field, which HDTarget adds before the
	// subtarget default, so these win over LitShaderGraphGUI / HDUnlitGUI.
	//
	// New exposed properties added to a graph won't appear until they are listed in the matching
	// section below; a missing property is simply skipped (FindProperty is non-mandatory).

	public class FraumaLitShaderGUI : LightingShaderGraphGUI {
		MaterialUIBlockList blocks = new MaterialUIBlockList {
			new SurfaceOptionUIBlock(MaterialUIBlock.ExpandableBit.Base,
				features: SurfaceOptionUIBlock.Features.Lit | SurfaceOptionUIBlock.Features.ShowDepthOffsetOnly),
			new TransparencyUIBlock(MaterialUIBlock.ExpandableBit.Transparency, TransparencyUIBlock.Features.Refraction),
			new TessellationOptionsUIBlock(MaterialUIBlock.ExpandableBit.Tessellation),

			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Input, "Surface Inputs", b => {
				b.Prop("_Color");
				b.Tex("_MainTex");
				b.Tex("_MaskMap");
				b.Remap("_Metallic_Min", "_Metallic_Max", "Metallic Remapping");
				b.Remap("_Smoothness_Min", "_Smoothness_Max", "Smoothness Remapping");
				b.Remap("_AO_Min", "_AO_Max", "Ambient Occlusion Remapping");
				b.Tex("_NormalMap");
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Emissive, "Emission Inputs", b => {
				b.Prop("_Emissive_Color");
				b.Tex("_Emissive_Map");
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Detail, "Distance Cutout", b => {
				b.Toggle("_ENABLE_CUTOUT");
				using (new EditorGUI.DisabledScope(!b.IsOn("_ENABLE_CUTOUT"))) {
					b.Toggle("_USE_MIN");
					b.Vec2("_CutoutPos");
					b.Prop("_CutoutSize");
					b.Prop("_FalloffSize");
				}
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.ShaderGraph, "Displacement", b => {
				b.Toggle("_ENABLE_DISPLACEMENT");
			}),

			new AdvancedOptionsUIBlock(MaterialUIBlock.ExpandableBit.Advance, ~AdvancedOptionsUIBlock.Features.SpecularOcclusion)
		};

		protected override void OnMaterialGUI(MaterialEditor materialEditor, MaterialProperty[] props) {
			blocks.OnGUI(materialEditor, props);
		}
	}

	public class FraumaUnlitShaderGUI : UnlitShaderGraphGUI {
		MaterialUIBlockList blocks = new MaterialUIBlockList {
			new SurfaceOptionUIBlock(MaterialUIBlock.ExpandableBit.Base, features: SurfaceOptionUIBlock.Features.Unlit),
			new TessellationOptionsUIBlock(MaterialUIBlock.ExpandableBit.Tessellation),

			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Input, "Surface Inputs", b => {
				b.Prop("_Base_Tint");
				b.Tex("_MainTex");
				b.Prop("_Cutoff");
				b.Prop("_Cutoff2");
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Emissive, "Emission Inputs", b => {
				b.Prop("_Emissive_Color");
				b.Tex("_Emissive_Map");
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.Detail, "Fresnel", b => {
				b.Toggle("_Enable_Fresnel");
				using (new EditorGUI.DisabledScope(!b.IsOn("_Enable_Fresnel"))) {
					b.Prop("_Fresnel_Color");
					b.Prop("_Fresnel_Power");
				}
			}),
			new FraumaExposedSection(MaterialUIBlock.ExpandableBit.ShaderGraph, "Smear", b => {
				b.Toggle("_Enable_Smear");
				using (new EditorGUI.DisabledScope(!b.IsOn("_Enable_Smear"))) {
					b.Prop("_MaxSmear");
					b.Vec3("_Position");
					b.Vec3("_Previous_Position");
				}
			}),

			new AdvancedOptionsUIBlock(MaterialUIBlock.ExpandableBit.Advance, ~AdvancedOptionsUIBlock.Features.SpecularOcclusion)
		};

		protected override void OnMaterialGUI(MaterialEditor materialEditor, MaterialProperty[] props) {
			blocks.OnGUI(materialEditor, props);
		}
	}

	// A collapsible section rendered with HDRP's MaterialHeaderScope so it matches the native blocks.
	// The body lambda draws the exposed properties belonging to this section.
	public class FraumaExposedSection : MaterialUIBlock {
		readonly GUIContent header;
		readonly uint bit;
		readonly Action<FraumaExposedSection> body;

		public FraumaExposedSection(ExpandableBit expandableBit, string title, Action<FraumaExposedSection> body) {
			header = EditorGUIUtility.TrTextContent(title);
			bit = (uint)expandableBit;
			this.body = body;
		}

		public override void LoadMaterialProperties() { }

		public override void OnGUI() {
			using var scope = new MaterialHeaderScope(header, bit, materialEditor);
			if (scope.expanded) {
				body(this);
			}
		}

		public void Prop(string name) {
			MaterialProperty p = FindProperty(name, false);
			if (p != null) {
				materialEditor.ShaderProperty(p, p.displayName);
			}
		}

		public void Tex(string name) {
			MaterialProperty p = FindProperty(name, false);
			if (p != null) {
				materialEditor.TexturePropertySingleLine(new GUIContent(p.displayName), p);
			}
		}

		// Double-handle 0..1 slider that remaps a [min, max] pair, matching HDRP/Lit's remapping fields.
		public void Remap(string minName, string maxName, string label) {
			MaterialProperty min = FindProperty(minName, false);
			MaterialProperty max = FindProperty(maxName, false);
			if (min != null && max != null) {
				materialEditor.MinMaxShaderProperty(min, max, 0f, 1f, EditorGUIUtility.TrTextContent(label));
			}
		}

		public void Toggle(string name) {
			MaterialProperty p = FindProperty(name, false);
			if (p == null) {
				return;
			}
			EditorGUI.showMixedValue = p.hasMixedValue;
			EditorGUI.BeginChangeCheck();
			bool value = EditorGUILayout.Toggle(p.displayName, p.floatValue > 0.5f);
			if (EditorGUI.EndChangeCheck()) {
				p.floatValue = value ? 1f : 0f;
			}
			EditorGUI.showMixedValue = false;
		}

		public void Vec2(string name) {
			MaterialProperty p = FindProperty(name, false);
			if (p == null) {
				return;
			}
			EditorGUI.showMixedValue = p.hasMixedValue;
			EditorGUI.BeginChangeCheck();
			Vector2 value = EditorGUILayout.Vector2Field(p.displayName, new Vector2(p.vectorValue.x, p.vectorValue.y));
			if (EditorGUI.EndChangeCheck()) {
				p.vectorValue = new Vector4(value.x, value.y, p.vectorValue.z, p.vectorValue.w);
			}
			EditorGUI.showMixedValue = false;
		}

		public void Vec3(string name) {
			MaterialProperty p = FindProperty(name, false);
			if (p == null) {
				return;
			}
			EditorGUI.showMixedValue = p.hasMixedValue;
			EditorGUI.BeginChangeCheck();
			Vector3 value = EditorGUILayout.Vector3Field(p.displayName, new Vector3(p.vectorValue.x, p.vectorValue.y, p.vectorValue.z));
			if (EditorGUI.EndChangeCheck()) {
				p.vectorValue = new Vector4(value.x, value.y, value.z, p.vectorValue.w);
			}
			EditorGUI.showMixedValue = false;
		}

		public bool IsOn(string name) {
			MaterialProperty p = FindProperty(name, false);
			return p != null && p.floatValue > 0.5f;
		}
	}
}
