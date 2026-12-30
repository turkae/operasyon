# Sisli Viraj Operasyonu

Tek görevlik taktik aksiyon oyunu (Android, Unity URP). Senaryo, proje sahibinin kendi mod videosunu izler;
GTA 5 modeli, dokusu veya sesi içermez.

## Durum

**Aşama 3 / yapay zekâ.** Görevin tamamı henüz oynanamaz: harita, araçlar ve dokunmatik HUD yok.
Play'e basınca bir deneme alanında 10 kişilik timle pusuculara karşı çatışma açılması beklenir.
Eksik adımlar (araca binme, helikopter vb.) sol üstteki "Test" düğmesiyle geçilir.

Kod henüz Unity Editor'da açılıp denenmedi.

Editor kontrolleri: WASD hareket, fare bakış (imleç için tıklayın, bırakmak için sol Alt), sol tık ateş,
sağ tık nişan, Shift koşu, C çömelme, R şarjör, Q silah değiştir, B atış modu, V red-dot görünümü, E etkileşim.
Tim: 0-3 grup seç (hepsi/Yeşil/Sarı/Destek), F takip et, G siperden ateş, H hedefe hücum,
J noktaya ilerle, K araca bin/in, L çevre güvenliği.
Telefonda kontroller HUD aşamasıyla gelecek.

Sahneyi Aşama 1'de oluşturduysanız **JOAK > Tek Tıkla Kurulum**'u yeniden çalıştırıp "Yeniden oluştur" deyin.

## Kurulum

1. Unity Hub ile **Unity 6 LTS (6000.0)** ve *Android Build Support* (SDK, NDK, OpenJDK) kurun.
2. Bu klasörü Unity Hub'dan açın.
3. Üst menüden **JOAK > Tek Tıkla Kurulum**.
4. `Assets/_Project/Scenes/Mission.unity` açıkken Play'e basın.
5. APK: **File > Build Profiles > Android > Build**.

## Android ve URP ayarları (kurulum scripti uygular)

| Ayar | Değer |
|---|---|
| Scripting backend / mimari | IL2CPP / ARM64 |
| Min / Target API | 26 / 35 |
| Grafik API | Vulkan, yedek OpenGL ES 3 |
| Renk uzayı | Linear |
| Yön | Yalnızca yatay, çentik alanına çizim açık |
| Gradle / JDK | Unity 6'nın gömülü sürümleri (özel şablon yok) |
| Low | ölçek 0.75, MSAA yok, gölge 45 m, 30 FPS |
| Medium | ölçek 0.85, 2x MSAA, gölge 70 m, 60 FPS |
| High | ölçek 1.0, 4x MSAA, gölge 110 m, SSAO, 60 FPS |

60 FPS bir hedeftir; gerçek cihazda ölçülmedi.

## Sıradaki modüller

- Aşama 4: `World/` (harita ve araç geometrisi; karakter ve silah geometrisi Aşama 2'de yazıldı)
- Aşama 5: `Vehicles/`
- Aşama 6: `UI/` (HUD, radar, pusula, HUD editörü, bitiş ekranı)

## Sonraki aşamalar için sözleşme

Oynanış sistemleri görevi yalnızca `MissionDirector` üzerinden ilerletir:
`Report(MissionSignal)`, `RegisterEnemyNeutralized()`, `RegisterSquadCasualty()`, `NotifyPlayerDown()`.
Oyuncu ve araç kontrolcüleri `MissionAnchor.PlayerFocus` alanını günceller.

Cam HUD shader'ı arka planı bulanıklaştırmaz; yarı saydam koyu zemin kullanır (mobil performans için).
