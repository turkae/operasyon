using System.Collections.Generic;
using Joak.Player;
using Joak.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Sağ üstteki yuvarlak radar: tim yeşil, düşman kırmızı, araçlar simge.</summary>
    public sealed class TacticalRadarUI : MonoBehaviour
    {
        private const float Radius = 118f;
        private const float Range = 80f;

        private RectTransform face;
        private readonly List<Image> dots = new List<Image>();
        private Image van, helicopter, objective;

        public void Build(RectTransform parent)
        {
            face = UIKit.Node("Radar", parent, Vector2.one, new Vector2(-24f, -124f), new Vector2(Radius * 2f, Radius * 2f));
            face.pivot = new Vector2(0.5f, 0.5f);
            face.anchoredPosition = new Vector2(-24f - Radius, -124f - Radius);
            UIKit.Image(face, Icon.Disc, UIKit.Glass);
            UIKit.Image(UIKit.Stretch("Outer", face), Icon.Ring, UIKit.Line);
            var faint = new Color(1f, 1f, 1f, 0.22f);
            UIKit.Picture(face, Icon.Ring, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Radius * 1.3f, faint);
            UIKit.Picture(face, Icon.Ring, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * Radius * 0.65f, faint);
            UIKit.Fill(UIKit.Node("H", face, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Radius * 2f, 2f)), faint);
            UIKit.Fill(UIKit.Node("V", face, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, Radius * 2f)), faint);
            // Görüş konisi
            for (int i = -1; i <= 1; i += 2)
            {
                RectTransform edge = UIKit.Node("Cone", face, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(3f, Radius * 0.8f));
                edge.pivot = new Vector2(0.5f, 0f);
                edge.localRotation = Quaternion.Euler(0f, 0f, i * 32f);
                UIKit.Fill(edge, new Color(0.3f, 0.86f, 0.42f, 0.6f));
            }

            UIKit.Picture(face, Icon.Up, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), Color.white);
            van = UIKit.Picture(face, Icon.Siren, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34f, 34f), new Color(0.35f, 0.6f, 1f));
            helicopter = UIKit.Picture(face, Icon.Crosshair, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f), Color.white);
            objective = UIKit.Picture(face, Icon.Marker, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f), UIKit.Amber);
        }

        private void Place(Image image, Vector3 offset, float heading, bool clamp)
        {
            Vector3 local = Quaternion.Euler(0f, -heading, 0f) * offset;
            var point = new Vector2(local.x, local.z) / Range * Radius;
            bool inside = point.magnitude <= Radius - 8f;
            image.enabled = inside || clamp;
            image.rectTransform.anchoredPosition = Vector2.ClampMagnitude(point, Radius - 8f);
        }

        public void Refresh(Vector3 center, float heading, Vector3? vanAt, Vector3? helicopterAt, Vector3? objectiveAt)
        {
            int used = 0;
            var all = HealthSystem.All;
            for (int i = 0; i < all.Count; i++)
            {
                HealthSystem other = all[i];
                if (!other.IsAlive || other.isCommander || other.IgnoredByAi) continue;
                Vector3 offset = other.transform.position - center;
                if (offset.sqrMagnitude > Range * Range) continue;

                if (used == dots.Count)
                    dots.Add(UIKit.Picture(face, Icon.Disc, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(13f, 13f), Color.white));
                Image dot = dots[used++];
                dot.color = other.team == Team.Hostile ? UIKit.Bad : other.team == Team.Jandarma ? UIKit.Good : Color.white;
                Place(dot, offset, heading, false);
            }

            for (int i = used; i < dots.Count; i++) dots[i].enabled = false;

            van.enabled = false;
            helicopter.enabled = false;
            objective.enabled = false;
            if (vanAt.HasValue) Place(van, vanAt.Value - center, heading, false);
            if (helicopterAt.HasValue) Place(helicopter, helicopterAt.Value - center, heading, true);
            if (objectiveAt.HasValue) Place(objective, objectiveAt.Value - center, heading, true);
        }
    }
}
