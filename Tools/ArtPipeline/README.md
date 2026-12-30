# Sanat hattı

`Assets/_Project/Art` altındaki modeller (`.bytes`) ve dokular bu Python/Blender (`bpy`) betikleriyle üretildi.
Oyun yalnızca çıktıları kullanır; bu klasör APK'ya girmez.

| Betik | Üretir |
|---|---|
| `characters.py` (`mhdata`, `parts`, `blendkit`) | Komutan, operatör, devriye, üç silahlı; 16 kemikli |
| `weapons.py`, `props.py`, `vehicles.py`, `scenery.py` | Silahlar, araçlar, helikopter, depo ve yol nesneleri |
| `flora.py`, `ground.py` | Çam, çalı, ot, kaya; zemin, yol, cephe ve gökyüzü dokuları |
| `baking.py`, `export.py` | Doku pişirme ve JART biçimi (okuyucusu `Core/ArtLibrary.cs`) |

Çalıştırma: `python <betik>.py <hedefler>`; çıktı yolu `ART_OUT`, insan verisi `MH_DATA` ortam değişkeniyle verilir.
Kaynak dosyaların yolları üretimin yapıldığı makineye göredir, yeniden çalıştırmadan önce düzeltilmelidir.

## Kaynak ve lisans

- İnsan gövdesi ve doku verisi: MakeHuman (CC0). Zemin, kabuk, yaprak ve gökyüzü fotoğrafları: Poly Haven ve ambientCG (CC0).
- Araçlar, silahlar, teçhizat ve binalar bu betiklerle modellendi.
- GTA 5'e ait hiçbir model, doku, ses veya harita verisi kullanılmadı.
