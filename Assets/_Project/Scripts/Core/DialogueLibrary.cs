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
            const string survivor = "Uzm. Baran";

            var list = new List<DialogueLine>
            {
                new DialogueLine("intro_01", "Devriye", "Yamaçta nişancı var! Başınızı kaldırmayın!"),
                new DialogueLine("intro_02", survivor, "Telsiz cevap vermiyor! Anonsumuz yarıda kesildi!"),
                new DialogueLine("intro_03", "Pusucu", "Sarıldınız! Silahı bırakın, sizi sağ alacağız!"),
                new DialogueLine("intro_04", survivor, "Bu silah yere düşmez! Arkadaşlarımız gelecek!"),
                new DialogueLine("intro_05", survivor, "Yiğit! Yiğit, ses ver!"),
                new DialogueLine("intro_06", "Er Yiğit", "Vuruldum... Bacağımı oynatamıyorum!"),
                new DialogueLine("intro_07", survivor, "Dayan kardeşim. Kimse yanına yaklaşamayacak."),

                new DialogueLine("brief_01", commander, "Dinleyin. Asayiş devriyemizin telsizi on iki dakika önce kesildi."),
                new DialogueLine("brief_02", commander, "Son sinyal dağ yolundaki keskin virajdan. Pusu ihtimali yüksek."),
                new DialogueLine("brief_03", commander, "Üç zırhlı, tek konvoy. Kardeşlerimizi alıp döneceğiz."),
                new DialogueLine("brief_04", "Tim", "Emredersiniz komutanım!"),
                new DialogueLine("board_01", green, "Yeşil Tim araçta, hazırız.", true),
                new DialogueLine("board_02", yellow, "Sarı Tim tamam.", true),

                new DialogueLine("convoy_01", green, "Navigasyon yok, ana yoldan devam ediyoruz.", true),
                new DialogueLine("convoy_02", commander, "Gaza yüklenin, her saniye önemli.", true),
                new DialogueLine("convoy_03", yellow, "Sis bastırıyor, bölgeye yaklaştık.", true),
                new DialogueLine("convoy_04", commander, "Sirenleri kapatın, sessiz yaklaşıyoruz.", true),
                new DialogueLine("convoy_05", green, "Silah sesleri! Virajın arkasından geliyor!", true),
                new DialogueLine("convoy_06", commander, "Hızlanın!", true),

                new DialogueLine("intervene_01", commander, "İn, in, in! Yol kenarını ve pikap kasalarını temizleyin!"),
                new DialogueLine("intervene_02", survivor, "Geldiniz... Şükür. İki yaralımız var komutanım."),
                new DialogueLine("intervene_03", commander, "Yaralıların başında kal. Gerisi bizde."),

                new DialogueLine("ridge_01", green, "Yukarıdalar! Çamların arasında nişancı var!", true),
                new DialogueLine("ridge_02", commander, "Çevre güvenliğini alın, yürüyün! Yeşil sağdan, Sarı soldan.", true),
                new DialogueLine("ridge_03", yellow, "Kaçıyorlar! Yukarıdaki depoya çekiliyorlar.", true),

                new DialogueLine("depot_01", commander, "Variller ve makaralar siper. Önce bahçeyi temizleyin."),
                new DialogueLine("depot_02", commander, "Kapıda yığılmayın. Birlikte giriyoruz!"),
                new DialogueLine("depot_03", green, "Teslim oluyor gibi... Dikkat, elinde tabanca!"),
                new DialogueLine("depot_04", yellow, "Depo temiz komutanım."),

                new DialogueLine("regroup_01", commander, "Yola dönüyoruz. Yaralıların yanında toplanın.", true),
                new DialogueLine("twist_01", survivor, "Komutanım, yerdeki! Silahına davranıyor!"),
                new DialogueLine("twist_02", survivor, "Kıpırdadığını gördüm, o yüzden ateş ettim komutanım."),
                new DialogueLine("twist_03", survivor, "Tabancamda mermi kalmamıştı. Bu tüfeği onlardan birinden aldım."),
                new DialogueLine("twist_04", commander, "Gözün açıkmış Baran. Eline sağlık."),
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
                "Yuva, Yuva, burası Kartal-1. Görev başarılı, personelimiz kurtarıldı. İki yaralımız var, acil helikopter istiyorum. Tamam.", true));
            list.Add(new DialogueLine("evac_02", "Yuva", "Kartal-1, anlaşıldı. Helikopter yola çıktı.", true));
            list.Add(new DialogueLine("evac_03", commander, "İniş alanını boşaltın, yaralıları taşımaya hazır olun."));
            list.Add(new DialogueLine("evac_04", "Pilot", "Kartal-1, yaralılar emniyette. Kalkıyoruz.", true));
            list.Add(new DialogueLine("complete_01", "Yuva", "Kartal-1, elinize sağlık. Yuva'ya dönün.", true));
            list.Add(new DialogueLine("fail_01", green, "Komutan yaralandı! Sağlıkçı!", true));
            return list;
        }
    }
}
