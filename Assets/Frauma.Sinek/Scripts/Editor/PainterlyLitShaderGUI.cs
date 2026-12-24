using System;
using UnityEngine;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.Rendering.Universal.ShaderGUI;

namespace Frauma.Sinek.Editor {
	/// <include file='Docs/docs.xml' path='docs/member[@name="PainterlyLitShaderGUI"]/*'/>
	public class PainterlyLitShaderGUI : BaseShaderGUI {
		[Flags]
		enum Section {
			Strokes = 1 << 4
		}

		static readonly GUIContent StrokesHeader = EditorGUIUtility.TrTextContent("Edge Strokes");
		static readonly string[] StrokeProperties = {
			"_StrokeLength", "_StrokeWidth", "_StrokeOverhang", "_StrokeCutoff",
			"_StrokeTint", "_StrokeDepthBias", "_StrokeRedrawAngle"
		};

		MaterialProperty[] properties;
		LitGUI.LitProperties litProperties;

		public override void FindProperties(MaterialProperty[] properties) {
			base.FindProperties(properties);
			this.properties = properties;
			litProperties = new LitGUI.LitProperties(properties);
		}

		public override void ValidateMaterial(Material material) {
			SetMaterialKeywords(material, LitGUI.SetMaterialKeywords);
		}

		public override void FillAdditionalFoldouts(MaterialHeaderScopeList materialScopesList) {
			materialScopesList.RegisterHeaderScope(StrokesHeader, Section.Strokes, DrawStrokes);
		}

		public override void DrawSurfaceInputs(Material material) {
			base.DrawSurfaceInputs(material);
			LitGUI.Inputs(litProperties, materialEditor, material);
			DrawEmissionProperties(material, true);
			DrawTileOffset(materialEditor, baseMapProp);
		}

		public override void DrawAdvancedOptions(Material material) {
			materialEditor.ShaderProperty(litProperties.highlights, LitGUI.Styles.highlightsText);
			materialEditor.ShaderProperty(litProperties.reflections, LitGUI.Styles.reflectionsText);
			base.DrawAdvancedOptions(material);
		}

		void DrawStrokes(Material material) {
			MaterialProperty atlas = FindProperty("_StrokeAtlas", properties);
			materialEditor.TexturePropertySingleLine(new GUIContent(atlas.displayName), atlas);
			foreach (string name in StrokeProperties) {
				MaterialProperty property = FindProperty(name, properties);
				materialEditor.ShaderProperty(property, property.displayName);
			}
		}
	}
}
