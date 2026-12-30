using Joak.AI;
using Joak.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Görev kartı, numaralı tim listesi ve emir çekmecesi.</summary>
    public sealed class SquadRosterUI : MonoBehaviour
    {
        private static readonly SquadGroup[] Groups = { SquadGroup.All, SquadGroup.Green, SquadGroup.Yellow, SquadGroup.Support };
        private static readonly string[] Names = { "Komutan (Tüm Tim)", "Yeşil Tim", "Sarı Tim", "Destek Aracı" };
        private static readonly Color[] Colors =
            { Color.white, new Color(0.3f, 0.86f, 0.42f), new Color(1f, 0.82f, 0.2f), new Color(0.4f, 0.65f, 1f) };

        private Text objective, strength;
        private readonly Text[] counts = new Text[4];
        private RectTransform drawer;
        private SquadGroup selected;

        public void Build(RectTransform card, RectTransform list)
        {
            RectTransform badge = UIKit.Node("Badge", card, new Vector2(0f, 1f), new Vector2(14f, -12f), new Vector2(118f, 36f));
            UIKit.Image(badge, Icon.Panel, UIKit.Amber);
            UIKit.Label(badge, "GÖREV", 24, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 36f),
                TextAnchor.MiddleCenter, new Color(0.1f, 0.08f, 0.02f));
            strength = UIKit.Label(card, string.Empty, 24, Vector2.one, new Vector2(-16f, -14f), new Vector2(200f, 32f),
                TextAnchor.MiddleRight);
            objective = UIKit.Label(card, string.Empty, 25, Vector2.zero, new Vector2(16f, 8f),
                new Vector2(card.sizeDelta.x - 32f, 62f), TextAnchor.MiddleLeft);

            for (int i = 0; i < 4; i++)
            {
                int row = i;
                HudButton button = UIKit.TextButton(list, string.Empty, new Vector2(0f, 1f), new Vector2(0f, -i * 54f),
                    new Vector2(330f, 50f), () => Toggle(row));
                RectTransform node = (RectTransform)button.transform;
                RectTransform number = UIKit.Node("Number", node, new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(36f, 36f));
                UIKit.Image(number, Icon.Disc, Colors[i]);
                UIKit.Label(number, (i + 1).ToString(), 22, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(36f, 36f),
                    TextAnchor.MiddleCenter, new Color(0.05f, 0.08f, 0.1f));
                UIKit.Label(node, Names[i], 23, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(230f, 40f), TextAnchor.MiddleLeft);
                counts[i] = UIKit.Label(node, string.Empty, 22, new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(60f, 40f),
                    TextAnchor.MiddleRight);
            }

            drawer = UIKit.Node("Orders", list, new Vector2(0f, 1f), new Vector2(344f, 0f), new Vector2(280f, 330f));
            var orders = (SquadOrder[])System.Enum.GetValues(typeof(SquadOrder));
            for (int i = 0; i < orders.Length; i++)
            {
                SquadOrder order = orders[i];
                UIKit.TextButton(drawer, SquadLabels.Of(order), new Vector2(0f, 1f), new Vector2(0f, -i * 56f),
                    new Vector2(280f, 52f), () => Issue(order), 24);
            }

            drawer.gameObject.SetActive(false);
        }

        private void Toggle(int row)
        {
            bool same = drawer.gameObject.activeSelf && selected == Groups[row];
            selected = Groups[row];
            drawer.gameObject.SetActive(!same);
        }

        private void Issue(SquadOrder order)
        {
            if (SquadCommanderAI.Instance != null) SquadCommanderAI.Instance.Issue(selected, order);
            drawer.gameObject.SetActive(false);
        }

        public void Refresh()
        {
            MissionDirector director = MissionDirector.Instance;
            if (director != null)
            {
                objective.text = director.Objective;
                strength.text = $"Ekip: {director.SquadStrength}/{MissionDirector.SquadSize}";
            }

            SquadCommanderAI squad = SquadCommanderAI.Instance;
            if (squad == null) return;
            counts[0].text = (squad.AliveIn(SquadGroup.All) + 1).ToString();
            for (int i = 1; i < 4; i++) counts[i].text = squad.AliveIn(Groups[i]).ToString();
        }
    }
}
