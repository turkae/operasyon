using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    public enum Icon
    {
        Disc, Ring, Panel, Frame, Arc, Fire, Scope, Sprint, Crouch, Reload, Hand, Smoke, Radio, Siren, Pause,
        Left, Right, Up, Down, Handbrake, Exit, Swap, Check, Marker, Rifle, Pistol, Crosshair
    }

    /// <summary>HUD parçaları: kodla çizilen beyaz simgeler ve temel uGUI kurucuları.</summary>
    public static class UIKit
    {
        public static readonly Color Glass = new Color(0.05f, 0.08f, 0.1f, 0.52f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.78f);
        public static readonly Color Amber = new Color(1f, 0.69f, 0.12f, 1f);
        public static readonly Color Good = new Color(0.3f, 0.86f, 0.42f, 1f);
        public static readonly Color Bad = new Color(0.95f, 0.25f, 0.2f, 1f);

        private static readonly Dictionary<Icon, Sprite> sprites = new Dictionary<Icon, Sprite>();
        private static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        // ---------------------------------------------------------------- Simgeler

        private static bool Box(float x, float y, float cx, float cy, float hw, float hh) =>
            Mathf.Abs(x - cx) <= hw && Mathf.Abs(y - cy) <= hh;

        private static bool Circle(float x, float y, float cx, float cy, float r) =>
            (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;

        private static bool Annulus(float x, float y, float cx, float cy, float inner, float outer) =>
            Circle(x, y, cx, cy, outer) && !Circle(x, y, cx, cy, inner);

        private static bool Segment(float x, float y, float ax, float ay, float bx, float by, float width)
        {
            float dx = bx - ax, dy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy));
            return Circle(x, y, ax + dx * t, ay + dy * t, width);
        }

        private static bool Rounded(float x, float y, float radius) =>
            Circle(Mathf.Max(Mathf.Abs(x) - (1f - radius), 0f), Mathf.Max(Mathf.Abs(y) - (1f - radius), 0f), 0f, 0f, radius);

        private static bool Shape(Icon icon, float x, float y)
        {
            switch (icon)
            {
                case Icon.Disc: return Circle(x, y, 0f, 0f, 0.99f);
                case Icon.Ring: return Annulus(x, y, 0f, 0f, 0.92f, 0.99f);
                case Icon.Panel: return Rounded(x, y, 0.3f);
                case Icon.Frame: return Rounded(x, y, 0.3f) && !Rounded(x / 0.94f, y / 0.94f, 0.3f);
                case Icon.Arc: return Annulus(x, y, 0f, 0f, 0.86f, 0.99f) && y > -0.15f;
                case Icon.Fire:
                    return (Box(x, y, 0f, -0.15f, 0.17f, 0.32f) || (y > 0.15f && y < 0.62f && Mathf.Abs(x) < 0.17f * (1f - (y - 0.15f) / 0.5f)))
                           || Box(x, y, 0f, -0.55f, 0.21f, 0.05f);
                case Icon.Scope:
                    return Annulus(x, y, 0f, 0f, 0.4f, 0.5f) || Box(x, y, 0f, 0.55f, 0.04f, 0.18f) || Box(x, y, 0f, -0.55f, 0.04f, 0.18f)
                           || Box(x, y, 0.55f, 0f, 0.18f, 0.04f) || Box(x, y, -0.55f, 0f, 0.18f, 0.04f) || Circle(x, y, 0f, 0f, 0.07f);
                case Icon.Sprint:
                    return Segment(x, y, -0.45f, 0.4f, -0.05f, 0f, 0.08f) || Segment(x, y, -0.05f, 0f, -0.45f, -0.4f, 0.08f)
                           || Segment(x, y, 0.05f, 0.4f, 0.45f, 0f, 0.08f) || Segment(x, y, 0.45f, 0f, 0.05f, -0.4f, 0.08f);
                case Icon.Crouch:
                    return Circle(x, y, 0.05f, 0.42f, 0.15f) || Segment(x, y, 0f, 0.22f, -0.18f, -0.12f, 0.1f)
                           || Segment(x, y, -0.18f, -0.12f, 0.22f, -0.18f, 0.09f) || Segment(x, y, 0.22f, -0.18f, 0.12f, -0.52f, 0.08f)
                           || Segment(x, y, -0.18f, -0.12f, -0.35f, -0.52f, 0.08f);
                case Icon.Reload:
                    return (Annulus(x, y, 0f, 0f, 0.36f, 0.52f) && !(x > 0f && y > 0.05f))
                           || (x > 0.2f && x < 0.68f && y > 0.02f && y < 0.02f + 0.42f * (1f - Mathf.Abs(x - 0.44f) / 0.24f));
                case Icon.Hand:
                    return Box(x, y, 0f, -0.2f, 0.28f, 0.22f) || Segment(x, y, -0.21f, 0f, -0.21f, 0.34f, 0.07f)
                           || Segment(x, y, -0.04f, 0f, -0.04f, 0.45f, 0.07f) || Segment(x, y, 0.13f, 0f, 0.13f, 0.4f, 0.07f)
                           || Segment(x, y, 0.28f, -0.2f, 0.46f, 0.08f, 0.07f);
                case Icon.Smoke:
                    return Box(x, y, 0f, -0.3f, 0.17f, 0.28f) || Circle(x, y, -0.18f, 0.28f, 0.17f)
                           || Circle(x, y, 0.1f, 0.42f, 0.22f) || Circle(x, y, 0.3f, 0.2f, 0.14f);
                case Icon.Radio:
                    return (Box(x, y, -0.05f, -0.15f, 0.25f, 0.4f) && !Box(x, y, -0.05f, 0.02f, 0.16f, 0.1f))
                           || Segment(x, y, -0.2f, 0.25f, -0.2f, 0.62f, 0.05f)
                           || (Annulus(x, y, 0.2f, 0.28f, 0.22f, 0.29f) && x > 0.3f) || (Annulus(x, y, 0.2f, 0.28f, 0.4f, 0.47f) && x > 0.42f);
                case Icon.Siren:
                    return (Circle(x, y, 0f, -0.05f, 0.32f) && y > -0.05f) || Box(x, y, 0f, -0.18f, 0.32f, 0.13f) || Box(x, y, 0f, -0.42f, 0.45f, 0.07f)
                           || Segment(x, y, 0f, 0.42f, 0f, 0.62f, 0.05f) || Segment(x, y, 0.4f, 0.28f, 0.56f, 0.42f, 0.05f)
                           || Segment(x, y, -0.4f, 0.28f, -0.56f, 0.42f, 0.05f);
                case Icon.Pause: return Box(x, y, -0.2f, 0f, 0.1f, 0.42f) || Box(x, y, 0.2f, 0f, 0.1f, 0.42f);
                case Icon.Left: return Segment(x, y, 0.2f, 0.45f, -0.25f, 0f, 0.1f) || Segment(x, y, -0.25f, 0f, 0.2f, -0.45f, 0.1f);
                case Icon.Right: return Segment(x, y, -0.2f, 0.45f, 0.25f, 0f, 0.1f) || Segment(x, y, 0.25f, 0f, -0.2f, -0.45f, 0.1f);
                case Icon.Up: return Segment(x, y, -0.45f, -0.15f, 0f, 0.3f, 0.1f) || Segment(x, y, 0f, 0.3f, 0.45f, -0.15f, 0.1f);
                case Icon.Down: return Segment(x, y, -0.45f, 0.15f, 0f, -0.3f, 0.1f) || Segment(x, y, 0f, -0.3f, 0.45f, 0.15f, 0.1f);
                case Icon.Handbrake:
                    return Annulus(x, y, 0f, 0f, 0.38f, 0.48f) || Box(x, y, 0f, 0.08f, 0.05f, 0.2f) || Circle(x, y, 0f, -0.22f, 0.07f)
                           || (Annulus(x, y, 0f, 0f, 0.58f, 0.68f) && Mathf.Abs(x) > 0.45f);
                case Icon.Exit:
                    return Box(x, y, -0.35f, 0f, 0.05f, 0.48f) || Box(x, y, -0.15f, 0.45f, 0.22f, 0.05f) || Box(x, y, -0.15f, -0.45f, 0.22f, 0.05f)
                           || Segment(x, y, -0.05f, 0f, 0.48f, 0f, 0.07f) || Segment(x, y, 0.48f, 0f, 0.25f, 0.22f, 0.07f)
                           || Segment(x, y, 0.48f, 0f, 0.25f, -0.22f, 0.07f);
                case Icon.Swap:
                    return Segment(x, y, -0.45f, 0.2f, 0.45f, 0.2f, 0.07f) || Segment(x, y, 0.45f, 0.2f, 0.22f, 0.42f, 0.07f)
                           || Segment(x, y, 0.45f, -0.2f, -0.45f, -0.2f, 0.07f) || Segment(x, y, -0.45f, -0.2f, -0.22f, -0.42f, 0.07f);
                case Icon.Check: return Segment(x, y, -0.45f, 0.02f, -0.12f, -0.32f, 0.11f) || Segment(x, y, -0.12f, -0.32f, 0.48f, 0.35f, 0.11f);
                case Icon.Marker: return Mathf.Abs(x) + Mathf.Abs(y) < 0.9f && Mathf.Abs(x) + Mathf.Abs(y) > 0.55f;
                case Icon.Rifle:
                    return Box(x, y, 0.55f, 0.12f, 0.42f, 0.035f) || Box(x, y, 0.1f, 0.08f, 0.3f, 0.11f) || Box(x, y, -0.02f, 0.27f, 0.11f, 0.06f)
                           || Segment(x, y, 0.08f, -0.02f, 0.14f, -0.36f, 0.07f) || Segment(x, y, -0.17f, -0.02f, -0.27f, -0.26f, 0.06f)
                           || (x > -0.95f && x < -0.2f && y < 0.14f && y > -0.02f - (-0.2f - x) * 0.3f);
                case Icon.Pistol:
                    return Box(x, y, 0.08f, 0.2f, 0.52f, 0.13f) || Segment(x, y, -0.25f, 0.08f, -0.4f, -0.42f, 0.13f)
                           || Annulus(x, y, -0.04f, -0.02f, 0.11f, 0.17f);
                case Icon.Crosshair:
                    return Box(x, y, 0f, 0.62f, 0.05f, 0.3f) || Box(x, y, 0f, -0.62f, 0.05f, 0.3f)
                           || Box(x, y, 0.62f, 0f, 0.3f, 0.05f) || Box(x, y, -0.62f, 0f, 0.3f, 0.05f) || Circle(x, y, 0f, 0f, 0.07f);
                default: return false;
            }
        }

        public static Sprite Sprite(Icon icon)
        {
            if (sprites.TryGetValue(icon, out Sprite cached) && cached != null) return cached;

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, name = "HUD_" + icon };
            var pixels = new Color32[size * size];
            for (int py = 0; py < size; py++)
            for (int px = 0; px < size; px++)
            {
                int covered = 0;
                for (int sy = 0; sy < 2; sy++)
                for (int sx = 0; sx < 2; sx++)
                    if (Shape(icon, (px + 0.25f + sx * 0.5f) / size * 2f - 1f, (py + 0.25f + sy * 0.5f) / size * 2f - 1f))
                        covered++;
                pixels[py * size + px] = new Color32(255, 255, 255, (byte)(covered * 255 / 4));
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Vector4 border = icon == Icon.Panel || icon == Icon.Frame ? new Vector4(24, 24, 24, 24) : Vector4.zero;
            Sprite sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, border);
            sprites[icon] = sprite;
            return sprite;
        }

        // ---------------------------------------------------------------- Kurucular

        /// <summary>anchor hem çapa hem pivot olur; position o köşeden uzaklıktır.</summary>
        public static RectTransform Node(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = node.anchorMax = node.pivot = anchor;
            node.anchoredPosition = position;
            node.sizeDelta = size;
            return node;
        }

        public static RectTransform Stretch(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            node.SetParent(parent, false);
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.offsetMin = node.offsetMax = Vector2.zero;
            return node;
        }

        public static Image Image(RectTransform node, Icon icon, Color color, bool raycast = false)
        {
            var image = node.gameObject.AddComponent<Image>();
            image.sprite = Sprite(icon);
            image.color = color;
            image.raycastTarget = raycast;
            if (icon == Icon.Panel || icon == Icon.Frame) image.type = UnityEngine.UI.Image.Type.Sliced;
            return image;
        }

        public static Image Fill(RectTransform node, Color color, bool raycast = false)
        {
            var image = node.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Image Picture(Transform parent, Icon icon, Vector2 anchor, Vector2 position, Vector2 size, Color color) =>
            Image(Node(icon.ToString(), parent, anchor, position, size), icon, color);

        /// <summary>İnce beyaz çerçeveli koyu cam panel.</summary>
        public static RectTransform GlassPanel(Transform parent, Vector2 anchor, Vector2 position, Vector2 size,
            bool raycast = false)
        {
            RectTransform node = Node("Panel", parent, anchor, position, size);
            Image(node, Icon.Panel, Glass, raycast);
            Image(Stretch("Frame", node), Icon.Frame, new Color(1f, 1f, 1f, 0.35f));
            return node;
        }

        public static Text Label(Transform parent, string text, int size, Vector2 anchor, Vector2 position,
            Vector2 area, TextAnchor alignment = TextAnchor.MiddleCenter, Color? color = null)
        {
            RectTransform node = Node("Text", parent, anchor, position, area);
            var label = node.gameObject.AddComponent<Text>();
            label.font = Font;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = alignment;
            label.color = color ?? Color.white;
            label.text = text;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = node.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return label;
        }

        /// <summary>Yuvarlak cam düğme.</summary>
        public static HudButton RoundButton(Transform parent, Icon icon, Vector2 anchor, Vector2 position, float size,
            Action down = null, Action up = null)
        {
            RectTransform node = Node("Button_" + icon, parent, anchor, position, new Vector2(size, size));
            Image(node, Icon.Disc, Glass, true);
            Image ring = Image(Stretch("Ring", node), Icon.Ring, Line);
            RectTransform symbol = Node("Icon", node, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 0.68f);
            Image picture = Image(symbol, icon, Color.white);
            var button = node.gameObject.AddComponent<HudButton>();
            button.Setup(ring, picture);
            if (down != null) button.Pressed += down;
            if (up != null) button.Released += up;
            return button;
        }

        public static HudButton TextButton(Transform parent, string text, Vector2 anchor, Vector2 position, Vector2 size,
            Action click, int fontSize = 30)
        {
            RectTransform node = GlassPanel(parent, anchor, position, size, true);
            Text label = Label(node, text, fontSize, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            var button = node.gameObject.AddComponent<HudButton>();
            button.Setup(node.GetChild(0).GetComponent<Image>(), null);
            button.caption = label;
            if (click != null) button.Pressed += click;
            return button;
        }
    }
}
