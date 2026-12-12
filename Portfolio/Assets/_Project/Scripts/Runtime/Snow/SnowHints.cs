using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Portfolio.Snow
{
    public sealed class SnowHints : MonoBehaviour
    {
        public Image[] movement;
        public Image ball, demo, recovery;
        public TextMeshProUGUI viewLabel, refillLabel, demoLabel;
        public Color accent;
        static readonly Color Idle = new Color32(57,65,75,255);

        public void ShowInput(Vector2 axes, bool rolling, bool automatic, bool refill, int mode)
        {
            movement[0].color = axes.y > 0 ? accent : Idle;
            movement[1].color = axes.x < 0 ? accent : Idle;
            movement[2].color = axes.y < 0 ? accent : Idle;
            movement[3].color = axes.x > 0 ? accent : Idle;
            ball.color = rolling ? accent : Idle;
            demo.color = automatic ? accent : Idle;
            recovery.color = refill ? accent : Idle;
            viewLabel.text = mode == 0 ? "Рельеф" : mode == 1 ? "Высота" : "Нормали";
            refillLabel.text = refill ? "Восстановление" : "Пауза";
            demoLabel.text = automatic ? "Стоп" : "Демо";
        }
    }
}
