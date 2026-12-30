using System;
using Joak.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Basma, bırakma ve sürükleme bildiren, basılınca büyüyüp parlayan düğme.</summary>
    public sealed class HudButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
    {
        public event Action Pressed;
        public event Action Released;
        public event Action<Vector2> Dragged;

        public Text caption;
        private Image ring, symbol;
        private Color ringColor;
        private bool held;

        public bool Held => held;

        public void Setup(Image frame, Image icon)
        {
            ring = frame;
            symbol = icon;
            if (ring != null) ringColor = ring.color;
        }

        public void SetIcon(Icon icon)
        {
            if (symbol != null) symbol.sprite = UIKit.Sprite(icon);
        }

        public void SetAccent(Color color)
        {
            ringColor = color;
            if (ring != null && !held) ring.color = color;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            held = true;
            transform.localScale = Vector3.one * 1.08f;
            if (ring != null) ring.color = UIKit.Amber;
            if (HapticsManager.Instance != null) HapticsManager.Instance.UiTap();
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => Release();

        public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);

        private void OnDisable()
        {
            if (held) Release();
        }

        private void Release()
        {
            held = false;
            transform.localScale = Vector3.one;
            if (ring != null) ring.color = ringColor;
            Released?.Invoke();
        }
    }

    /// <summary>Parmak sürükleme alanı: kamera bakışı.</summary>
    public sealed class LookArea : MonoBehaviour, IDragHandler, IPointerDownHandler
    {
        public event Action<Vector2> Dragged;
        public void OnPointerDown(PointerEventData eventData) { }
        public void OnDrag(PointerEventData eventData) => Dragged?.Invoke(eventData.delta);
    }
}
