using UnityEngine;
using UnityEngine.UI;

namespace Chastota885
{
    // Дисплей на корпусе радиоприёмника.
    public sealed class ReceptionMeter : MonoBehaviour
    {
        private readonly Image[] bars = new Image[23];
        private void Start()
        {
            for (int i = 0; i < bars.Length; i++)
            {
                var bar = new GameObject("Level", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bar.transform.SetParent(transform, false);
                bar.raycastTarget = false;
                bar.rectTransform.anchoredPosition = new Vector2((i - 11) * 8, 0);
                bars[i] = bar;
            }
        }

        private void Update()
        {
            float level = RadioGameUI.Level;
            for (int i = 0; i < bars.Length; i++)
            {
                float height = 3 + 32 * level * Mathf.Abs(Mathf.Sin(i * 2.3f + Time.unscaledTime * 7));
                bars[i].rectTransform.sizeDelta = new Vector2(4, height);
                bars[i].color = Color.Lerp(new Color(.29f,.42f,.4f), new Color(1,.63f,.19f), level);
            }
        }
    }
}
