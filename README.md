# Sisli Viraj Operasyonu

Tek görevlik taktik aksiyon oyunu (Android, Unity URP). Senaryo, proje sahibinin kendi mod videosunu izler;
GTA 5 modeli, dokusu veya sesi içermez.

## Durum

Tüm modüller yazıldı ve ilk APK Unity Build Automation ile üretilip telefonda çalıştırıldı.

Görsel yenileme: karakterler, silahlar, araçlar, ağaçlar ve zemin dokulu, ayrıntılı modellerle değiştirildi
(`Assets/_Project/Art`, kaynakları ve lisansları `Tools/ArtPipeline/README.md`). Bu sürümün C# kodu Unity 6000.0
kütüphanelerine karşı derlendi; harita ve karakter kodu Unity dışında çalıştırılıp görüntüsü kontrol edildi.
**Unity içinde ve telefonda henüz denenmedi**; ışık, performans ve shader davranışı cihazda doğrulanmalıdır.

## APK üretme

İlk açılışta her şeyi `AutoProjectSetup` kurar; sahne, URP ve Android ayarları elle yapılmaz.

**A) Bilgisayarla:** Unity Hub ile Unity 6 LTS (6000.0) ve *Android Build Support* kurun, klasörü açın,
**JOAK > Tek Tıkla Kurulum**, sonra **File > Build Profiles > Android > Build**.

**B) Unity Build Automation (tarayıcıdan):** depoyu ve dalı bağlayın, platform Android, App Bundle kapalı,
gelişmiş ayarlarda *Pre-Export Method* = `CiBuild.PreExport`. İlk APK bu yolla, ücretsiz hesapla üretildi.

**C) GitHub Actions:** `.github/workflows/android-apk.yml` elle çalıştırılır; `UNITY_LICENSE`, `UNITY_EMAIL`,
`UNITY_PASSWORD` sırları gerekir.

## Editor kontrolleri

Yaya: WASD, fare bakış (imleç için tıklayın, bırakmak için sol Alt), sol tık ateş, sağ tık nişan, Shift koşu,
C çömelme, R şarjör, Q silah değiştir, B atış modu, V red-dot, E etkileşim, X sis bombası, T telsiz,
Enter sinematiği atla.
Tim: 0-3 grup seç, F takip, G siperden ateş, H hücum, J noktaya ilerle, K araca bin/in, L çevre güvenliği.
Araç: WASD sürüş, Space el freni, Q siren, E in.

Telefonda bunların yerini dokunmatik HUD alır; HUD, duraklatma menüsünden düzenlenebilir.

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

## Görev akışı sözleşmesi

Oynanış sistemleri görevi yalnızca `MissionDirector` üzerinden ilerletir:
`Report(MissionSignal)`, `RegisterEnemyNeutralized()`, `RegisterSquadCasualty()`, `NotifyPlayerDown()`.
Oyuncu ve araç kontrolcüleri `MissionAnchor.PlayerFocus` alanını günceller.

Cam HUD shader'ı arka planı bulanıklaştırmaz; yarı saydam koyu zemin kullanır (mobil performans için).
