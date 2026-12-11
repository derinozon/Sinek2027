using UnityEngine;

namespace Frauma.Sinek {
	public class Hardware {
		public int cpu, cores, ram, vram;
		public Resolution maxResolution;

		public Hardware() {
			var resolutions = Screen.resolutions;
			maxResolution = resolutions[resolutions.Length - 1];

			vram = SystemInfo.graphicsMemorySize;
			cores = SystemInfo.processorCount;
			cpu = SystemInfo.processorFrequency;
			ram = SystemInfo.systemMemorySize;

			if (cpu == 0) cpu = 2800;
		}

		public void SetResolution(int index) {
			int mw = maxResolution.width;
			int mh = maxResolution.height;

			if (index == 0) Screen.SetResolution(mw, mh, true);
			if (index == 1) Screen.SetResolution(mw / 2, mh / 2, true);
			if (index == 2) Screen.SetResolution(mw / 4, mh / 4, true);
		}

		public void SetToNativeFullscreen() {
			var display = Display.main;
			Screen.SetResolution(display.systemWidth, display.systemHeight, FullScreenMode.FullScreenWindow);
		}
	}
}