using UnityEngine;
using UnityEditor;

namespace Frauma.Sinek {
    [CustomEditor(typeof(FlyTarget))]
    public class FlyTargetEditor : UnityEditor.Editor {
        
        public override void OnInspectorGUI() {
            // Draws the default fields (optional, but usually helpful)
            DrawDefaultInspector();

            if (GUILayout.Button("Move System To Start")) {
                ((FlyTarget)target).MoveSystemToStart();
            }
        }

        // This method runs whenever the Scene View repaints
        private void OnSceneGUI() {
            FlyTarget script = (FlyTarget)target;

            // Ensure the script has a reference or position to draw at
            // Assuming your FlyTarget has a variable named 'targetPosition'
            Vector3 pos = script.transform.position; 

            // Set the color for the handle
            Handles.color = Color.cyan;

            // 1. Draw a solid disc or sphere to represent the point
            float size = HandleUtility.GetHandleSize(pos) * 0.2f;
            Handles.SphereHandleCap(0, pos, Quaternion.identity, size, EventType.Repaint);

            // 2. Draw a label so you can identify it easily
            GUIStyle style = new GUIStyle();
            style.normal.textColor = Color.white;
            Handles.Label(pos + Vector3.up * size, "Fly Target", style);

            // 3. Optional: Add a dotted line from the object to the point (if the point moves)
            // Handles.DrawDottedLine(script.transform.position, pos, 4f);
        }
    }
}