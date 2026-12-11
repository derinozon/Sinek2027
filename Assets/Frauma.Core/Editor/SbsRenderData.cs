using UnityEngine;

[CreateAssetMenu(fileName = "Sbs Render Data", menuName = "Frauma/Core/Sbs Render Data", order = 0)]
public class SbsRenderData : ScriptableObject {
	public bool takeBackup;
	public string exePath, shaderPath, inputGraph, inputNodeId, outputFormat;
}