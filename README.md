# Sisli Viraj Operasyonu

Tek görevlik taktik aksiyon oyunu (Android, Unity URP). Jandarma temalı özgün bir çalışmadır.

## Durum

**Aşama 1 / altyapı.** Bu haliyle oynanabilir bir oyun değildir: karakter, araç, harita ve HUD
henüz yok. Play'e basınca sisli boş zemin, altyazılar ve görev akışını elle ilerleten test paneli görünür.

Kod henüz Unity Editor'da açılıp denenmedi.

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

- Aşama 2: `Player/`, `Weapons/`
- Aşama 3: `AI/`
- Aşama 4: `World/` (harita, karakter ve araç geometrisi)
- Aşama 5: `Vehicles/`
- Aşama 6: `UI/` (HUD, radar, pusula, HUD editörü, bitiş ekranı)

## Sonraki aşamalar için sözleşme

Oynanış sistemleri görevi yalnızca `MissionDirector` üzerinden ilerletir:
`Report(MissionSignal)`, `RegisterEnemyNeutralized()`, `RegisterSquadCasualty()`, `NotifyPlayerDown()`.
Oyuncu ve araç kontrolcüleri `MissionAnchor.PlayerFocus` alanını günceller.

Cam HUD shader'ı arka planı bulanıklaştırmaz; yarı saydam koyu zemin kullanır (mobil performans için).
