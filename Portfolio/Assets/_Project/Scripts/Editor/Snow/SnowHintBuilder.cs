using Portfolio.Editor.Showcase;
using Portfolio.Snow;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Portfolio.Editor.Snow
{
    internal static class SnowHintBuilder
    {
        public static SnowHints Create()
        {
            var root = new GameObject("Canvas - Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.matchWidthOrHeight = 0;
            var hints = root.AddComponent<SnowHints>();
            hints.accent = ProjectStyle.Accent;
            var bar = Panel(root.transform,"Controls",0,1192,56,new Color32(21,25,30,239));
            var rect = bar.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,1);
            rect.anchoredPosition = new Vector2(0,-46);
            var parent = bar.transform;
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Snow/SnowControls SDF.asset");
            float x = 18;

            Image Key(string name, float width = 29)
            {
                var cap = Panel(parent,name,x,width,30,new Color32(57,65,75,255));
                Label(cap.transform,font,name,0,width,true);
                x += width+4;
                return cap;
            }
            TextMeshProUGUI Caption(string text, float width)
            {
                var label = Label(parent,font,text,x+5,width,false);
                x += width+17;
                return label;
            }
            hints.movement = new[] { Key("W"), Key("A"), Key("S"), Key("D") };
            Caption("Шаги",40);
            hints.ball = Key("ЛКМ",51);
            Caption("Шар",33);
            Key("ПКМ",51);
            Caption("Камера",59);
            Key("Колесо",73);
            Caption("Зум",34);
            hints.demo = Key("Пробел",76);
            hints.demoLabel = Caption("Демо",43);
            Key("F");
            hints.viewLabel = Caption("Рельеф",71);
            hints.recovery = Key("R");
            hints.refillLabel = Caption("Восстановление",124);
            Key("C");
            Caption("Очистить",71);
            Key("H");
            Caption("Скрыть",56);
            rect.sizeDelta = new Vector2(x+4,56);
            return hints;
        }

        static RectTransform Box(Transform parent, string name, float x, float width, float height)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = new Vector2(0,.5f);
            rect.sizeDelta = new Vector2(width,height);
            rect.anchoredPosition = new Vector2(x+width*.5f,0);
            return rect;
        }

        static Image Panel(Transform parent,string name,float x,float width,float height,Color color)
        {
            var image = Box(parent,name,x,width,height).gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd");
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static TextMeshProUGUI Label(Transform parent,TMP_FontAsset font,string value,float x,float width,bool key)
        {
            var label = Box(parent,value+" label",x,width,32).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = key ? 15 : 16;
            label.fontStyle = key ? FontStyles.Bold : FontStyles.Normal;
            label.alignment = key ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.margin = Vector4.zero;
            label.raycastTarget = false;
            label.text = value;
            return label;
        }
    }
}
