using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Joak.UI
{
    /// <summary>HUD gruplarının yerini, boyutunu ve saydamlığını düzenler ve saklar.</summary>
    public sealed class HUDCustomizer : MonoBehaviour
    {
        private const string Key = "joak.hud.v1";

        [Serializable]
        private sealed class Entry
        {
            public string id;
            public Vector2 offset;
            public float scale = 1f;
            public float alpha = 1f;
        }

        [Serializable]
        private sealed class Layout
        {
            public List<Entry> entries = new List<Entry>();
        }

        private sealed class Item
        {
            public RectTransform rect;
            public CanvasGroup group;
            public Vector2 home;
            public Entry entry;
            public GameObject handle;
        }

        private sealed class Handle : MonoBehaviour, IPointerDownHandler, IDragHandler
        {
            public Action Selected;
            public Action<Vector2> Moved;
            public void OnPointerDown(PointerEventData eventData) => Selected?.Invoke();
            public void OnDrag(PointerEventData eventData) => Moved?.Invoke(eventData.delta);
        }

        private readonly List<Item> items = new List<Item>();
        private Layout layout = new Layout();
        private RectTransform toolbar;
        private Canvas canvas;
        private Item selected;
        private Action closed;

        public bool Editing { get; private set; }

        public void Build(Canvas owner, RectTransform root)
        {
            canvas = owner;
            string json = PlayerPrefs.GetString(Key, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try { layout = JsonUtility.FromJson<Layout>(json) ?? new Layout(); }
                catch (ArgumentException exception) { Debug.LogWarning($"[HUD] Düzen okunamadı: {exception.Message}"); }
            }

            toolbar = UIKit.Node("Toolbar", root, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(900f, 90f));
            string[] captions = { "Küçült", "Büyüt", "Soluk", "Belirgin", "Sıfırla", "Bitti" };
            Action[] actions = { () => Scale(-0.1f), () => Scale(0.1f), () => Fade(-0.15f), () => Fade(0.15f), ResetAll, Done };
            for (int i = 0; i < captions.Length; i++)
                UIKit.TextButton(toolbar, captions[i], new Vector2(0f, 0.5f), new Vector2(i * 152f, 0f), new Vector2(140f, 76f), actions[i], 26);
            toolbar.gameObject.SetActive(false);
        }

        public void Register(RectTransform rect, string id)
        {
            Entry entry = layout.entries.Find(e => e.id == id);
            if (entry == null) layout.entries.Add(entry = new Entry { id = id });
            var item = new Item
            {
                rect = rect,
                home = rect.anchoredPosition,
                entry = entry,
                group = rect.gameObject.AddComponent<CanvasGroup>()
            };
            items.Add(item);
            Apply(item);
        }

        private static void Apply(Item item)
        {
            item.rect.anchoredPosition = item.home + item.entry.offset;
            item.rect.localScale = Vector3.one * item.entry.scale;
            item.group.alpha = item.entry.alpha;
        }

        public void Open(Action onClosed)
        {
            Editing = true;
            closed = onClosed;
            toolbar.gameObject.SetActive(true);
            toolbar.SetAsLastSibling();
            foreach (Item item in items)
            {
                if (!item.rect.gameObject.activeInHierarchy) continue;
                RectTransform cover = UIKit.Stretch("Handle", item.rect);
                UIKit.Image(cover, Icon.Frame, UIKit.Amber);
                UIKit.Fill(UIKit.Stretch("Hit", cover), new Color(1f, 0.7f, 0.1f, 0.12f), true);
                var handle = cover.gameObject.AddComponent<Handle>();
                Item captured = item;
                handle.Selected = () => selected = captured;
                handle.Moved = delta =>
                {
                    captured.entry.offset += delta / canvas.scaleFactor;
                    Apply(captured);
                };
                item.handle = cover.gameObject;
            }
        }

        private void Scale(float step)
        {
            if (selected == null) return;
            selected.entry.scale = Mathf.Clamp(selected.entry.scale + step, 0.6f, 1.6f);
            Apply(selected);
        }

        private void Fade(float step)
        {
            if (selected == null) return;
            selected.entry.alpha = Mathf.Clamp(selected.entry.alpha + step, 0.25f, 1f);
            Apply(selected);
        }

        private void ResetAll()
        {
            foreach (Item item in items)
            {
                item.entry.offset = Vector2.zero;
                item.entry.scale = item.entry.alpha = 1f;
                Apply(item);
            }
        }

        private void Done()
        {
            Editing = false;
            toolbar.gameObject.SetActive(false);
            foreach (Item item in items)
                if (item.handle != null) Destroy(item.handle);
            selected = null;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(layout));
            PlayerPrefs.Save();
            closed?.Invoke();
        }
    }
}
