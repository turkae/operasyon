using System;
using System.Collections.Generic;
using UnityEngine;

namespace Joak.Core
{
    [Serializable]
    public sealed class DialogueLine
    {
        public string id;
        public string speaker;
        [TextArea(2, 4)] public string text;
        [Tooltip("Saniye. 0 ise metin uzunluğundan hesaplanır.")]
        public float duration;
        public bool overRadio;
        [Tooltip("Seslendirme / TTS yuvası. Boşsa yalnızca altyazı gösterilir.")]
        public AudioClip voice;

        public DialogueLine() { }

        public DialogueLine(string id, string speaker, string text, bool overRadio = false)
        {
            this.id = id;
            this.speaker = speaker;
            this.text = text;
            this.overRadio = overRadio;
        }

        public float ResolveDuration()
        {
            if (duration > 0f) return duration;
            if (voice != null) return voice.length + 0.2f;
            int length = string.IsNullOrEmpty(text) ? 0 : text.Length;
            return Mathf.Clamp(0.9f + length * 0.055f, 1.2f, 7.5f);
        }
    }

    /// <summary>Görevin tüm replikleri. Metinler Inspector'dan değiştirilebilir.</summary>
    [CreateAssetMenu(menuName = "JOAK/Dialogue Library", fileName = "DialogueLibrary")]
    public sealed class DialogueLibrary : ScriptableObject
    {
        public List<DialogueLine> lines = new List<DialogueLine>();

        public void FillWithDefaults()
        {
            lines = CreateDefaultLines();
        }

        public static List<DialogueLine> CreateDefaultLines()
        {
            const string commander = "Komutan";
            const string green = "Yeşil Tim";
            const string yellow = "Sarı Tim";
            const string survivor = "Jandarma";

            var list = new List<DialogueLine>
            {
                new DialogueLine("intro_01", "Devriye", "Dayanın aslanlarım, sniper var!"),
                new DialogueLine("intro_02", survivor, "Telsizler çalışmıyor, anons yarıda kesildi!"),
                new DialogueLine("intro_03", "Pusucu", "Teslim olun, sizi rehin alacağız!"),
                new DialogueLine("intro_04", survivor, "Asla teslim olmam, Özel Harekat gelecek!"),
                new DialogueLine("intro_05", survivor, "Cemil iyi misin?"),
                new DialogueLine("intro_06", "Yaralı Asker", "Komutanım, bacağımı hissetmiyorum!"),
                new DialogueLine("intro_07", survivor, "Dayanın, buradayım!"),

                new DialogueLine("brief_01", commander, "Devriye ekibimizin telsizi kesildi."),
                new DialogueLine("brief_02", commander, "Son sinyal konumu tespit edildi."),
                new DialogueLine("brief_03", commander, "Kardeşlerimizi kurtarmaya gidiyoruz. Araçlara!"),
                new DialogueLine("brief_04", "Tim", "Emredersiniz komutanım!"),
                new DialogueLine("board_01", green, "Yeşil Tim araçta, hazırız.", true),
                new DialogueLine("board_02", yellow, "Sarı Tim tamam.", true),

                new DialogueLine("convoy_01", green, "GPS yok, ana yoldan devam.", true),
                new DialogueLine("convoy_02", commander, "Gaza yüklenin, her saniye önemli.", true),
                new DialogueLine("convoy_03", yellow, "Sis bastırıyor.", true),
                new DialogueLine("convoy_04", commander, "Bölgeye yaklaştık, sireni kapatalım, sessiz gidelim.", true),
                new DialogueLine("convoy_05", green, "Silah sesleri buradan geliyor!", true),
                new DialogueLine("convoy_06", commander, "Hızlanın!", true),

                new DialogueLine("intervene_01", commander, "İn, in, in! Yol kenarını ve pikap kasalarını temizleyin!"),
                new DialogueLine("intervene_02", survivor, "Komutanım! İki yaralımız var."),
                new DialogueLine("intervene_03", commander, "Yaralıların başında kal. Gerisi bizde."),

                new DialogueLine("ridge_01", green, "Yukarıdalar!", true),
                new DialogueLine("ridge_02", commander, "Çevre güvenliği alın, yürüyün!", true),
                new DialogueLine("ridge_03", yellow, "Kaçıyorlar! Yukarıdaki depoya çekiliyorlar.", true),

                new DialogueLine("depot_01", commander, "Variller ve makaralar siper. Önce bahçeyi temizleyin."),
                new DialogueLine("depot_02", commander, "Depoya birlikte giriyoruz!"),
                new DialogueLine("depot_03", green, "Teslim oluyor gibi... Dikkat, tabanca çekiyor!"),
                new DialogueLine("depot_04", yellow, "Depo temiz komutanım."),

                new DialogueLine("regroup_01", commander, "Yola dönüyoruz. Yaralıların yanında toplanın.", true),
                new DialogueLine("twist_01", survivor, "Komutanım, canlıymış!"),
                new DialogueLine("twist_02", survivor, "Canlı olduğunu fark ettiğim için sıktım komutanım!"),
                new DialogueLine("twist_03", survivor, "Tabancamın mermisi bitmişti, hainin birinden aldım."),
                new DialogueLine("twist_04", commander, "Eline sağlık."),
                new DialogueLine("roll_start", commander, "Toplanın! Sayım ver!"),
            };

            string[] numbers = { "Bir", "İki", "Üç", "Dört", "Beş", "Altı", "Yedi", "Sekiz", "Dokuz", "On", "On bir" };
            for (int i = 0; i < numbers.Length; i++)
            {
                string speaker = i == 0 ? commander : "Personel " + (i + 1);
                var line = new DialogueLine("roll_" + (i + 1).ToString("00"), speaker, numbers[i] + "!");
                line.duration = 0.55f;
                list.Add(line);
            }

            list.Add(new DialogueLine("roll_end", commander, "On bir, tam. Çevre güvenliği alınsın."));
            list.Add(new DialogueLine("evac_01", commander,
                "Yuva, Yuva, konuşan Kartal-1. Operasyon başarılı, aslanlarımızı kurtardık, lakin ikisi yaralı. Acilen helikopter gönderin. Tamam.", true));
            list.Add(new DialogueLine("evac_02", "Yuva", "Anlaşıldı Kartal-1.", true));
            list.Add(new DialogueLine("evac_03", commander, "İniş alanını boşaltın, yaralıları taşımaya hazır olun."));
            list.Add(new DialogueLine("evac_04", "Pilot", "Kartal-1, yaralılar emniyette. Kalkıyoruz.", true));
            list.Add(new DialogueLine("complete_01", "Yuva", "Kartal-1, elinize sağlık. Yuva'ya dönün.", true));
            list.Add(new DialogueLine("fail_01", green, "Komutan yaralandı! Sağlıkçı!", true));
            return list;
        }
    }
}
