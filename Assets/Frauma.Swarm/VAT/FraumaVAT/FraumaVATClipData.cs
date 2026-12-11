using UnityEngine;

namespace Frauma.Swarm
{
    [CreateAssetMenu(menuName = "Frauma/Swarm/VAT Clip Data", fileName = "VATClipData")]
    public class FraumaVATClipData : ScriptableObject
    {
        [System.Serializable]
        public struct ClipStrip
        {
            public string name;
            public int startFrame;
            public int frameCount;
            public float fps;
            public bool loop;
        }

        // Width = vertexCount, height = totalFrames on both textures below.
        public Texture2D positionTexture;
        public Texture2D normalTexture; // null if normals weren't baked
        public int vertexCount;
        public int totalFrames;
        public ClipStrip[] clips;

        public bool TryGetClip(string clipName, out ClipStrip strip)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].name == clipName)
                {
                    strip = clips[i];
                    return true;
                }
            }

            strip = default;
            return false;
        }
    }
}
