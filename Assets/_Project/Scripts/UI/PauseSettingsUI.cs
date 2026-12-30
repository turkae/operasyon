using System;
using Joak.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Joak.UI
{
    /// <summary>Duraklatma menüsü ve kalıcı ayarlar.</summary>
    public sealed class PauseSettingsUI : MonoBehaviour
    {
        private RectTransform root;
        private readonly System.Collections.Generic.List<Action> refreshers = new System.Collections.Generic.List<Action>();
        private int slot;

        private static GameSettings Settings => GameManager.Instance.Settings;

        public void Build(RectTransform parent, HUDCustomizer customizer)
        {
            root = UIKit.Stretch("Pause", parent);
            UIKit.Fill(root, new Color(0.01f, 0.02f, 0.03f, 0.8f), true);
            UIKit.Label(root, "DURAKLATILDI", 46, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(600f, 60f));

            Option(() => "Kalite: " + (Settings.quality == QualityTier.Low ? "Düşük" : Settings.quality == QualityTier.Medium ? "Orta" : "Yüksek"),
                () => Settings.quality = (QualityTier)(((int)Settings.quality + 1) % 3));
            Option(() => "Dinamik çözünürlük: " + OnOff(Settings.dynamicResolution), () => Settings.dynamicResolution = !Settings.dynamicResolution);
            Option(() => $"Ses: %{Mathf.RoundToInt(Settings.masterVolume * 100f)}",
                () => Settings.masterVolume = Settings.masterVolume >= 0.99f ? 0f : Settings.masterVolume + 0.25f);
            Option(() => $"Bakış hassasiyeti: {Settings.lookSensitivity:0.0}",
                () => Settings.lookSensitivity = Settings.lookSensitivity >= 2f ? 0.4f : Settings.lookSensitivity + 0.2f);
            Option(() => "Jiroskopla nişan: " + OnOff(Settings.gyroAim), () => Settings.gyroAim = !Settings.gyroAim);
            Option(() => "Nişan yardımı: " + OnOff(Settings.aimAssist), () => Settings.aimAssist = !Settings.aimAssist);
            Option(() => "Nişan düğmesi: " + (Settings.adsOnHold ? "Basılı tut" : "Dokun"), () => Settings.adsOnHold = !Settings.adsOnHold);
            Option(() => "Koşu kilidi: " + OnOff(Settings.sprintLock), () => Settings.sprintLock = !Settings.sprintLock);
            Option(() => "Yüzen joystick: " + OnOff(Settings.floatingJoystick), () => Settings.floatingJoystick = !Settings.floatingJoystick);
            Option(() => "Titreşim: " + OnOff(Settings.haptics), () => Settings.haptics = !Settings.haptics);
            Option(() => "Maske (yeniden başlayınca): " + OnOff(Settings.commanderMask), () => Settings.commanderMask = !Settings.commanderMask);

            UIKit.TextButton(root, "HUD düzenle", new Vector2(0.5f, 0f), new Vector2(-480f, 40f), new Vector2(300f, 80f), () =>
            {
                root.gameObject.SetActive(false);
                customizer.Open(() => root.gameObject.SetActive(true));
            });
            UIKit.TextButton(root, "Yeniden başlat", new Vector2(0.5f, 0f), new Vector2(-160f, 40f), new Vector2(300f, 80f),
                () => GameManager.Instance.Restart());
            UIKit.TextButton(root, "Çıkış", new Vector2(0.5f, 0f), new Vector2(160f, 40f), new Vector2(300f, 80f), Application.Quit);
            UIKit.TextButton(root, "DEVAM ET", new Vector2(0.5f, 0f), new Vector2(480f, 40f), new Vector2(300f, 80f),
                () => GameManager.Instance.Resume()).SetAccent(UIKit.Good);
            root.gameObject.SetActive(false);
        }

        private static string OnOff(bool value) => value ? "Açık" : "Kapalı";

        private void Option(Func<string> caption, Action change)
        {
            var position = new Vector2(slot % 2 == 0 ? -300f : 300f, -130f - slot / 2 * 84f);
            slot++;
            HudButton button = null;
            button = UIKit.TextButton(root, string.Empty, new Vector2(0.5f, 1f), position, new Vector2(560f, 72f), () =>
            {
                change();
                GameManager.Instance.SaveSettings();
                button.caption.text = caption();
            }, 28);
            refreshers.Add(() => button.caption.text = caption());
        }

        public void Show(bool visible)
        {
            if (visible)
            {
                foreach (Action refresh in refreshers) refresh();
                root.SetAsLastSibling();
            }

            root.gameObject.SetActive(visible);
        }
    }
}
