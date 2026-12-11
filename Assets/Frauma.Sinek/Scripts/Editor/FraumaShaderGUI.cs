using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal.ShaderGUI;

namespace Frauma.Sinek.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="FraumaShaderGraphGUI"]/*'/>
	public abstract class FraumaShaderGraphGUI : BaseShaderGUI {
		readonly ShaderGUI urpGui;
		MaterialProperty[] properties;

		protected FraumaShaderGraphGUI(string urpGuiTypeName) {
			Type type = typeof(BaseShaderGUI).Assembly.GetType(urpGuiTypeName, true);
			urpGui = (ShaderGUI)Activator.CreateInstance(type, true);
		}

		public override void FindProperties(MaterialProperty[] properties) {
			this.properties = properties;
			base.FindProperties(properties);
		}

		public override void ValidateMaterial(Material material) {
			urpGui.ValidateMaterial(material);
		}

		public override void DrawAdvancedOptions(Material material) {
			DoEnumPopup<QueueControl>(Styles.queueControl, queueControlProp);
			if (material.HasProperty("_QueueControl") && material.GetFloat("_QueueControl") == (float)QueueControl.UserOverride) {
				materialEditor.RenderQueueField();
			}
			base.DrawAdvancedOptions(material);
			materialEditor.DoubleSidedGIField();
		}

		protected void Prop(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
			if (p != null) {
				materialEditor.ShaderProperty(p, p.displayName);
			}
		}

		protected void Tex(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
			if (p != null) {
				materialEditor.TexturePropertySingleLine(new GUIContent(p.displayName), p);
			}
		}

		protected void Remap(string minName, string maxName, string label) {
			MaterialProperty min = FindProperty(minName, properties, false);
			MaterialProperty max = FindProperty(maxName, properties, false);
			if (min != null && max != null) {
				materialEditor.MinMaxShaderProperty(min, max, 0f, 1f, EditorGUIUtility.TrTextContent(label));
			}
		}

		protected void Toggle(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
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

		protected void Vec2(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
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

		protected void Vec3(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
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

		protected bool IsOn(string name) {
			MaterialProperty p = FindProperty(name, properties, false);
			return p != null && p.floatValue > 0.5f;
		}
	}

	/// <include file='Docs/docs.xml' path='docs/member[@name="FraumaLitShaderGUI"]/*'/>
	public class FraumaLitShaderGUI : FraumaShaderGraphGUI {
		[Flags]
		enum Section {
			Emission = 1 << 4,
			DistanceCutout = 1 << 5,
			Displacement = 1 << 6
		}

		static readonly GUIContent EmissionHeader = EditorGUIUtility.TrTextContent("Emission Inputs");
		static readonly GUIContent DistanceCutoutHeader = EditorGUIUtility.TrTextContent("Distance Cutout");
		static readonly GUIContent DisplacementHeader = EditorGUIUtility.TrTextContent("Displacement");
		static readonly string[] WorkflowModeNames = Enum.GetNames(typeof(LitGUI.WorkflowMode));

		MaterialProperty workflowMode;

		public FraumaLitShaderGUI() : base("UnityEditor.ShaderGraphLitGUI") { }

		public override void FindProperties(MaterialProperty[] properties) {
			base.FindProperties(properties);
			workflowMode = FindProperty("_WorkflowMode", properties, false);
		}

		public override void DrawSurfaceOptions(Material material) {
			EditorGUIUtility.labelWidth = 0f;
			if (workflowMode != null) {
				DoPopup(LitGUI.Styles.workflowModeText, workflowMode, WorkflowModeNames);
			}
			base.DrawSurfaceOptions(material);
		}

		public override void DrawSurfaceInputs(Material material) {
			Prop("_Color");
			Tex("_MainTex");
			Prop("_Metallic");
			Prop("_Smoothness");
			Tex("_MaskMap");
			Remap("_Metallic_Min", "_Metallic_Max", "Metallic Remapping");
			Remap("_Smoothness_Min", "_Smoothness_Max", "Smoothness Remapping");
			Remap("_AO_Min", "_AO_Max", "Ambient Occlusion Remapping");
			Tex("_NormalMap");
		}

		public override void FillAdditionalFoldouts(MaterialHeaderScopeList materialScopesList) {
			materialScopesList.RegisterHeaderScope(EmissionHeader, Section.Emission, DrawEmission);
			materialScopesList.RegisterHeaderScope(DistanceCutoutHeader, Section.DistanceCutout, DrawDistanceCutout);
			materialScopesList.RegisterHeaderScope(DisplacementHeader, Section.Displacement, DrawDisplacement);
		}

		public override void DrawAdvancedOptions(Material material) {
			base.DrawAdvancedOptions(material);
			DrawEmissionFlags(material);
		}

		void DrawEmission(Material material) {
			Prop("_Emissive_Color");
			Tex("_Emissive_Map");
		}

		void DrawDistanceCutout(Material material) {
			Toggle("_ENABLE_CUTOUT");
			using (new EditorGUI.DisabledScope(!IsOn("_ENABLE_CUTOUT"))) {
				Toggle("_USE_MIN");
				Vec2("_CutoutPos");
				Prop("_CutoutSize");
				Prop("_FalloffSize");
			}
		}

		void DrawDisplacement(Material material) {
			Toggle("_ENABLE_DISPLACEMENT");
		}
	}

	/// <include file='Docs/docs.xml' path='docs/member[@name="FraumaUnlitShaderGUI"]/*'/>
	public class FraumaUnlitShaderGUI : FraumaShaderGraphGUI {
		[Flags]
		enum Section {
			Emission = 1 << 4,
			Fresnel = 1 << 5,
			Smear = 1 << 6
		}

		static readonly GUIContent EmissionHeader = EditorGUIUtility.TrTextContent("Emission Inputs");
		static readonly GUIContent FresnelHeader = EditorGUIUtility.TrTextContent("Fresnel");
		static readonly GUIContent SmearHeader = EditorGUIUtility.TrTextContent("Smear");

		public FraumaUnlitShaderGUI() : base("UnityEditor.ShaderGraphUnlitGUI") { }

		public override void FindProperties(MaterialProperty[] properties) {
			base.FindProperties(properties);
			alphaCutoffProp = null;
		}

		public override void DrawSurfaceInputs(Material material) {
			Prop("_Base_Tint");
			Tex("_MainTex");
			Prop("_Cutoff");
			Prop("_Cutoff2");
		}

		public override void FillAdditionalFoldouts(MaterialHeaderScopeList materialScopesList) {
			materialScopesList.RegisterHeaderScope(EmissionHeader, Section.Emission, DrawEmission);
			materialScopesList.RegisterHeaderScope(FresnelHeader, Section.Fresnel, DrawFresnel);
			materialScopesList.RegisterHeaderScope(SmearHeader, Section.Smear, DrawSmear);
		}

		void DrawEmission(Material material) {
			Prop("_Emissive_Color");
			Tex("_Emissive_Map");
		}

		void DrawFresnel(Material material) {
			Toggle("_Enable_Fresnel");
			using (new EditorGUI.DisabledScope(!IsOn("_Enable_Fresnel"))) {
				Prop("_Fresnel_Color");
				Prop("_Fresnel_Power");
			}
		}

		void DrawSmear(Material material) {
			Toggle("_Enable_Smear");
			using (new EditorGUI.DisabledScope(!IsOn("_Enable_Smear"))) {
				Prop("_MaxSmear");
				Vec3("_Position");
				Vec3("_Previous_Position");
			}
		}
	}
}
