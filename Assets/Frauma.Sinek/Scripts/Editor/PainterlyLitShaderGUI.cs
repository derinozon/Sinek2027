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
			Strokes = 1 << 4,
			Edge = 1 << 5,
			Sketch = 1 << 6
		}

		static readonly GUIContent StrokesHeader = EditorGUIUtility.TrTextContent("Brush Strokes");
		static readonly GUIContent EdgeHeader = EditorGUIUtility.TrTextContent("Edge Breakup");
		static readonly GUIContent SketchHeader = EditorGUIUtility.TrTextContent("Sketch Lines");
		static readonly string[] StrokeProperties = { "_StrokeSize", "_StrokeRelief", "_StrokeTint", "_StrokeRedrawRate" };
		static readonly string[] EdgeProperties = { "_EdgeErosion", "_EdgeOverhang", "_EdgeFlecks", "_EdgeTint", "_ShadowErosion" };
		static readonly string[] SketchProperties = { "_SketchAmount", "_SketchOffset", "_SketchWidth", "_SketchColor" };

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
			materialScopesList.RegisterHeaderScope(EdgeHeader, Section.Edge, _ => DrawProperties(EdgeProperties));
			materialScopesList.RegisterHeaderScope(SketchHeader, Section.Sketch, _ => DrawProperties(SketchProperties));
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
			MaterialProperty strokeMap = FindProperty("_StrokeMap", properties);
			materialEditor.TexturePropertySingleLine(new GUIContent(strokeMap.displayName), strokeMap);
			DrawProperties(StrokeProperties);
		}

		void DrawProperties(string[] names) {
			foreach (string name in names) {
				MaterialProperty property = FindProperty(name, properties);
				materialEditor.ShaderProperty(property, property.displayName);
			}
		}
	}
}
