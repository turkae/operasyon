using Joak.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Görev sonu ekranı: onay işareti, istatistikler ve tekrar oynama.</summary>
    public sealed class MissionCompleteUI : MonoBehaviour
    {
        private RectTransform root;
        private Image badge, symbol;
        private Text title, subtitle, stats;

        public void Build(RectTransform parent)
        {
            root = UIKit.Stretch("Result", parent);
            UIKit.Fill(root, new Color(0.01f, 0.03f, 0.04f, 0.78f), true);
            badge = UIKit.Picture(root, Icon.Disc, new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(170f, 170f), UIKit.Good);
            symbol = UIKit.Picture(badge.transform, Icon.Check, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f), Color.white);
            title = UIKit.Label(root, string.Empty, 68, new Vector2(0.5f, 1f), new Vector2(0f, -280f), new Vector2(1200f, 84f));
            subtitle = UIKit.Label(root, string.Empty, 32, new Vector2(0.5f, 1f), new Vector2(0f, -368f), new Vector2(1200f, 44f));
            stats = UIKit.Label(root, string.Empty, 30, new Vector2(0.5f, 1f), new Vector2(0f, -440f), new Vector2(900f, 220f), TextAnchor.UpperCenter);
            UIKit.TextButton(root, "TEKRAR OYNA", new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(420f, 100f),
                () => GameManager.Instance.Restart(), 40).SetAccent(UIKit.Good);
            root.gameObject.SetActive(false);
        }

        public void Show(bool success)
        {
            if (root.gameObject.activeSelf) return;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();

            badge.color = success ? UIKit.Good : UIKit.Bad;
            symbol.sprite = UIKit.Sprite(success ? Icon.Check : Icon.Crosshair);
            title.text = success ? "GÖREV TAMAMLANDI" : "GÖREV BAŞARISIZ";
            subtitle.text = success ? "Operasyon başarıyla tamamlandı." : "Komutan vuruldu.";

            MissionDirector director = MissionDirector.Instance;
            if (director == null) return;
            MissionResult result = director.BuildResult();
            var time = System.TimeSpan.FromSeconds(result.durationSeconds);
            stats.text = $"Süre: {(int)time.TotalMinutes:00}:{time.Seconds:00}\n"
                         + $"Etkisiz hale getirilen: {result.enemiesNeutralized}\n"
                         + $"Kurtarılan personel: {result.personnelRescued}/{result.personnelTotal}\n"
                         + $"Tim kaybı: {result.squadCasualties}";
        }
    }
}
