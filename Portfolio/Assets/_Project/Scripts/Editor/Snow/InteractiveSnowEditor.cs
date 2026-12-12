using Portfolio.Snow;
using UnityEditor;
using UnityEngine;

namespace Portfolio.Editor.Snow
{
    [CustomEditor(typeof(InteractiveSnow))]
    public sealed class InteractiveSnowEditor : UnityEditor.Editor
    {
        static readonly Color Blue = new Color(.13f,.64f,1);
        static readonly Color Gold = new Color(1,.62f,.16f);
        readonly Vector3[] outline = new Vector3[4*17+1];

        public override void OnInspectorGUI()
        {
            var snow = (InteractiveSnow)target;
            serializedObject.Update();
            var prop = serializedObject.GetIterator();
            bool children = true;
            while (prop.NextVisible(children))
            {
                children = false;
                if (prop.name == "m_Script") continue;
                if (prop.name == "cornerRadius" || prop.name == "edgeSoftness")
                {
                    bool radius = prop.name == "cornerRadius";
                    float limit = Mathf.Min(serializedObject.FindProperty("width").floatValue,
                        serializedObject.FindProperty("length").floatValue) * (radius ? .5f : .2f);
                    EditorGUILayout.Slider(prop,radius ? 0 : .08f,Mathf.Min(radius ? 8 : 1.5f,limit));
                }
                else EditorGUILayout.PropertyField(prop,true);
                if (prop.name == "meshResolution")
                {
                    var cells = snow.Cells;
                    var size = snow.MapSize;
                    EditorGUILayout.HelpBox($"Карта высот   {size.x} × {size.y}   /   {size.x*size.y/262144f:0.00} МиБ\n" +
                        $"Сетка   {cells.x} × {cells.y}   /   {2*cells.x*cells.y:N0} треугольников",MessageType.None);
                }
            }
            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
            if (snow.transform.lossyScale != Vector3.one || Vector3.Dot(snow.transform.up,Vector3.up)<.9999f)
                EditorGUILayout.HelpBox("Для точного совмещения используйте Scale (1, 1, 1) и вращение только по Y.",MessageType.Warning);
            EditorGUILayout.HelpBox("Голубой контур обозначает зону снега, оранжевый - границы движения. Тяните голубые ручки, чтобы менять размер от центра.",MessageType.Info);
        }

        void OnSceneGUI()
        {
            var snow = (InteractiveSnow)target;
            var t = snow.transform;
            using (new Handles.DrawingScope(Blue,t.localToWorldMatrix))
            {
                float y = snow.snowThickness+.12f;
                DrawOutline(new Vector2(snow.width,snow.length)*.5f,snow.Radius,y);
                Drag(snow,Vector3.left,y);
                Drag(snow,Vector3.right,y);
                Drag(snow,Vector3.forward,y);
                Drag(snow,Vector3.back,y);
                Handles.color = Gold;
                DrawOutline(snow.Extent,Mathf.Max(0,snow.Radius-snow.Margin),y);
            }
        }

        void DrawOutline(Vector2 half,float radius,float y)
        {
            int i = 0;
            for (int corner = 0; corner < 4; ++corner)
            {
                float x = (corner == 0 || corner == 3 ? 1 : -1)*(half.x-radius);
                float z = (corner < 2 ? 1 : -1)*(half.y-radius);
                for (int j=0; j<=16; ++j)
                {
                    float angle = (corner+j/16f)*Mathf.PI*.5f;
                    outline[i++] = new Vector3(x+radius*Mathf.Cos(angle),y,z+radius*Mathf.Sin(angle));
                }
            }
            outline[i] = outline[0];
            Handles.DrawAAPolyLine(2.5f,outline);
        }

        void Drag(InteractiveSnow snow, Vector3 axis, float y)
        {
            bool alongX = axis.x != 0;
            Vector3 p = Vector3.up*y + axis*((alongX ? snow.width : snow.length)*.5f);
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider(p,axis,HandleUtility.GetHandleSize(p)*.115f,Handles.CubeHandleCap,.05f);
            if (!EditorGUI.EndChangeCheck()) return;
            serializedObject.Update();
            serializedObject.FindProperty(alongX ? "width" : "length").floatValue =
                Mathf.Clamp(2*Vector3.Dot(moved,axis),2.4f,16);
            serializedObject.ApplyModifiedProperties();
        }
    }
}
