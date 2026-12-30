using Joak.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Joak.UI
{
    /// <summary>Sol alttaki hareket çubuğu; yüzen modda dokunulan yerde belirir.</summary>
    public sealed class DynamicJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const float Radius = 110f;

        private RectTransform area, ring, knob;
        private Vector2 home;

        public Vector2 Value { get; private set; }

        public void Build(RectTransform zone)
        {
            area = zone;
            home = new Vector2(250f, 230f);
            ring = UIKit.Node("Ring", area, Vector2.zero, home, new Vector2(Radius * 2f, Radius * 2f));
            ring.pivot = new Vector2(0.5f, 0.5f);
            UIKit.Image(ring, Icon.Disc, new Color(0.05f, 0.08f, 0.1f, 0.3f));
            UIKit.Image(UIKit.Stretch("Line", ring), Icon.Ring, UIKit.Line);
            knob = UIKit.Node("Knob", ring, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(90f, 90f));
            UIKit.Image(knob, Icon.Disc, new Color(1f, 1f, 1f, 0.55f));
        }

        private Vector2 Local(PointerEventData eventData)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position,
                eventData.pressEventCamera, out Vector2 point);
            return point - area.rect.min;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            bool floating = GameManager.Instance == null || GameManager.Instance.Settings.floatingJoystick;
            if (floating) ring.anchoredPosition = Local(eventData);
            OnDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            Vector2 offset = Vector2.ClampMagnitude(Local(eventData) - ring.anchoredPosition, Radius);
            knob.anchoredPosition = offset;
            Value = offset / Radius;
        }

        public void OnPointerUp(PointerEventData eventData) => Clear();

        private void OnDisable() => Clear();

        private void Clear()
        {
            Value = Vector2.zero;
            if (knob == null) return;
            knob.anchoredPosition = Vector2.zero;
            ring.anchoredPosition = home;
        }
    }
}
