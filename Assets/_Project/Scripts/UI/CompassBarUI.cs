using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Üst ortadaki pusula şeridi ve hedef yönü.</summary>
    public sealed class CompassBarUI : MonoBehaviour
    {
        private const float Width = 620f;
        private const float Span = 140f;

        private Text[] marks;
        private Image target;

        public void Build(RectTransform parent)
        {
            RectTransform bar = UIKit.GlassPanel(parent, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(Width, 54f));
            string[] names = { "K", "15", "30", "KD", "60", "75", "D", "105", "120", "GD", "150", "165",
                               "G", "195", "210", "GB", "240", "255", "B", "285", "300", "KB", "330", "345" };
            marks = new Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                bool major = i % 3 == 0;
                marks[i] = UIKit.Label(bar, names[i], major ? 28 : 18, new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(70f, 40f));
                if (!major) marks[i].color = new Color(1f, 1f, 1f, 0.6f);
            }

            target = UIKit.Picture(bar, Icon.Marker, new Vector2(0.5f, 0.5f), new Vector2(0f, -36f), new Vector2(22f, 22f), UIKit.Amber);
            UIKit.Picture(bar, Icon.Down, new Vector2(0.5f, 1f), new Vector2(0f, 10f), new Vector2(22f, 22f), Color.white);
        }

        public void Refresh(float heading, float? bearing)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                float delta = Mathf.DeltaAngle(heading, i * 15f);
                bool visible = Mathf.Abs(delta) < Span * 0.5f;
                marks[i].enabled = visible;
                if (visible) marks[i].rectTransform.anchoredPosition = new Vector2(delta / Span * (Width - 40f), 0f);
            }

            target.enabled = bearing.HasValue;
            if (!bearing.HasValue) return;
            float offset = Mathf.Clamp(Mathf.DeltaAngle(heading, bearing.Value), -Span * 0.5f, Span * 0.5f);
            target.rectTransform.anchoredPosition = new Vector2(offset / Span * (Width - 40f), -36f);
        }
    }
}
