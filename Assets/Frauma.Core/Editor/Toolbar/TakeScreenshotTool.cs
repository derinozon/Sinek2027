using UnityEditor;
using UnityEngine;
using System.IO;
using System;

namespace Frauma {

	public static class TakeScreenshotTool {
		[MenuItem("Frauma/Core/Take Screenshot")]
		private static void TakeScreenshot() {
			// Ensure the Game View has focus
			EditorApplication.ExecuteMenuItem("Window/General/Game");

			// Build file name
			string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
			string fileName = $"Screenshot_{timestamp}.png";

			// Project root (one level above Assets)
			string projectRoot = Directory.GetParent(Application.dataPath).FullName;
			string fullPath = Path.Combine(projectRoot, fileName);

			// Take screenshot
			ScreenCapture.CaptureScreenshot(fullPath);

			Debug.Log($"Screenshot saved to: {fullPath}");
		}
	}
}
