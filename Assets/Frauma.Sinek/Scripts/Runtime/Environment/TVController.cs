using UnityEngine;
using UnityEngine.Video;

namespace Frauma.Sinek {
    public class TVController : MonoBehaviour {

        [SerializeField] private float repeatWaitTime = 1;

        [SerializeField] private RenderTexture tvTarget;
        [SerializeField] private VideoPlayer videoPlayer;

        void Awake() {
            InvokeRepeating(nameof(ReadTextureData), 0, repeatWaitTime);
        }

        float GetAveragePixels(Texture2D tex) {
            Color[] pixels = tex.GetPixels();
            float avgBrightness = 0f;
            foreach (Color pixel in pixels) {
                avgBrightness += pixel.grayscale;  // Use grayscale to get brightness
            }
            avgBrightness /= pixels.Length;
            return avgBrightness;
        }

        void ReadTextureData() {
            var targetMat = videoPlayer.targetMaterialRenderer.sharedMaterial;
            var targetProp = videoPlayer.targetMaterialProperty;
            var tex = targetMat.GetTexture(targetProp) as Texture2D;
            // var tex2D = toTexture2D(tex);
            var avgPixels = GetAveragePixels(tex);
            Debug.Log(avgPixels);
            // tvLight.intensity = avgBrightness * 2f;
        }

        Texture2D toTexture2D(RenderTexture rTex) {
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            // ReadPixels looks at the active RenderTexture.
            RenderTexture.active = rTex;
            tex.ReadPixels(new Rect(0, 0, rTex.width, rTex.height), 0, 0);
            tex.Apply();
            return tex;
        }
    }
}