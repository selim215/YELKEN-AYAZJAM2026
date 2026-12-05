# Kül ve Kum: İstenmeyen Miras — Claude Kuralları

AyazJam 2026 için 2D top-down aksiyon / boss rush / zaman döngüsü oyunu. Game jam projesi: **hız ve oynanabilirlik, mimari mükemmellikten önce gelir.**

Oyun tasarımı: @Docs/GDD.md (tam metin: `Docs/GDD - Kul ve Kum.pdf`)

## Teknik yığın
- **Unity 6000.6.12f1** (Unity 6.6), **URP 2D Renderer** (`Assets/Settings/Renderer2D.asset`)
- **Yeni Input System** yalnızca (`activeInputHandler: 1`). `UnityEngine.Input` / `Input.GetKey` **kullanma** — derlenir ama çalışma anında hata verir.
- Input asset: `Assets/Settings/InputSystem_Actions.inputactions` (Player map: `Move`, `Look`, `Attack` hazır). GDD için eklenmesi gereken action'lar: `Dash` (Space), `Curse` (R), `Rewind` (T). Template'ten gelen `Jump`, `Crouch`, `Sprint` kullanılmıyor.
- Paketler: 2D Animation, Aseprite/PSD importer, Tilemap (+Extras), uGUI, Timeline, Test Framework, `com.unity.pipeline` (editör kontrolü için, aşağıya bak).
- Platform: Windows, klavye + fare.

## Klasör yapısı
Kendi içeriğimizin hepsi `Assets/_Project/` altında:
```
Assets/_Project/
  Scripts/
    Core/         GameManager, servisler, olay (event) sistemi
    Player/       Hareket, dash, saldırı, can
    Curse/        Öfke barı, Enraged durumu, halüsinasyon, miras
    Hourglass/    Kum Saati, geri sarma, hayalet izler
    Enemies/      Düşman temel sınıfı + her mirasçı + Final Boss
    Villagers/    Köylü davranışı ve görünüm değişimi
    UI/           HUD, menüler, son ekranları
  Prefabs/  Scenes/  Art/  Audio/  Materials/  Data/ (ScriptableObject'ler)
AgentScripts/     Claude'un editör builder script'leri (Assets dışında, oyuna girmez)
Docs/             GDD ve notlar
```
`Assets/Welcome/` ve `Assets/Settings/Scenes/` Unity template dosyalarıdır, dokunma.

## Kod kuralları
- C# isimleri **İngilizce** (`RageMeter`, `HourglassRewind`, `HeavySwordGuard`), yorumlar Türkçe olabilir. Oyun içi metinler Türkçe.
- Bir dosya = bir public sınıf, dosya adı sınıf adıyla aynı. Namespace: `KulVeKum.<Klasör>` (ör. `KulVeKum.Player`).
- Inspector alanları: `[SerializeField] private` — public field yok. Ayarlanabilir sayılar (hız, süre, hasar, eşik) **asla koda gömülmez**: inspector'a veya ScriptableObject'e (`Data/`) koy. GDD'deki sayılar (ör. Muhafız'ın 1.5 sn açığı) varsayılan değerdir.
- Sistemler arası iletişim için C# `event`/`Action` veya ScriptableObject event kanalları kullan; `FindObjectOfType` / `GameObject.Find` her karede kullanılmaz (Awake/Start'ta referans al ya da inspector'dan bağla).
- Fizik: `Rigidbody2D` + `Collider2D`, hareket `FixedUpdate`'te `linearVelocity` (Unity 6 adı; `velocity` eskidi) ile. Top-down olduğu için `gravityScale = 0`.
- Zaman: Hit-stop ve yavaşlatma `Time.timeScale` ile yapılacaksa UI ve geri sarma `unscaledDeltaTime` kullanmalı.
- Update içinde `new`, LINQ, string birleştirme yapma (GC). Mermiler/hançerler için basit havuz (pool) yeterli.
- Debug log'ları `#if UNITY_EDITOR` içinde ya da kolayca kapatılabilir olsun.

## Tasarım kuralları (GDD'den — kod yazarken bozma)
- **Köylüler gerçekte hep masumdur.** Lanet/halüsinasyon yalnızca *sunumu* (sprite, ses, renk filtresi) değiştirir; köylünün gerçek durumu (`isInnocent`, can) değişmez. Lanet bitince gerçek görünüm geri gelir ve öldürülenler yerde yatar.
- **Düşman kalıpları deterministik ve okunabilir olmalı:** Her düşman açık bir durum makinesiyle (state machine) yazılır; rastgelelik yok ya da çok sınırlı. Her saldırıdan önce görsel uyarı (kırmızı alan / telegraph) olur. Lanetsiz kazanmak her zaman mümkün olmalı.
- **Geri sarma (Kum Saati):** Geri sarılabilir her şey ortak bir arayüzden geçer (ör. `IRewindable` — durum kaydet/yükle). Kalıcı kalanlar (hayalet izler, kum miktarı, alınan miraslar, alışkanlık istatistikleri) geri sarmadan **etkilenmez**.
- **Alışkanlık takibi:** Kaçınma yönü (sağ/sol), saldırı mesafesi (yakın/uzak), lanet açma zamanı tek bir `PlayerHabitTracker` içinde toplanır; Final Boss sadece buradan okur.
- **Son belirleme** diyalogla değil oyuncu verisiyle olur: lanetli öldürme sayısı, kalan kum, boss'u lanetli yenip yenmediği.
- Öncelik sırasına uy (GDD §7): Öncelik 1 bitmeden Öncelik 3 işine girme, kullanıcı aksini söylemedikçe.

## Unity dosyalarıyla çalışma
- `.meta` dosyalarını **asla silme veya elle oluşturma**; dosya taşırken/silerken `.meta` eşini de taşı/sil. Mümkünse taşıma işini Unity editöründe yaptır.
- `.unity`, `.prefab`, `.asset` dosyaları YAML'dır ama elle düzenleme risklidir (fileID/GUID referansları). Küçük değer değişiklikleri dışında sahne/prefab'ı elle yazma; bunun yerine editör script'i (`AgentScripts/` veya `Assets/_Project/Editor/`) yaz ya da kullanıcıya editörde yapılacak adımları ver.
- `Library/`, `Temp/`, `Logs/`, `obj/`, `UserSettings/` üretilmiş klasörlerdir: okuma, arama, düzenleme yapma.
- `ProjectSettings/` ve `Packages/manifest.json` değişikliklerini önce kullanıcıya sor.
- Yeni script yazdıktan sonra hangi GameObject'e ekleneceğini ve inspector'da neyin bağlanacağını kısa bir liste halinde söyle.

## Doğrulama
- Unity CLI (`unity`) şu an PATH'te yok. Kurulursa `com.unity.pipeline` paketi üzerinden derleme ve test yapılabilir:
  - `unity command editor set_auto_tick --enabled true`
  - `unity command script recompile` → `unity command script recompile_status` ("completed" olana kadar)
  - `unity command test run --mode editor`
- CLI yoksa: kodu derlenebilir yazdığından emin ol (doğru `using`'ler, Unity 6 API adları) ve kullanıcıdan Unity Console'daki hataları paylaşmasını iste. Derlendiğini doğrulamadan "çalışıyor" deme.

## Çalışma biçimi
- Kullanıcıyla **Türkçe** konuş.
- Jam projesi: küçük, oynanabilir adımlar. Her adım sonunda Play Mode'da ne test edileceğini söyle.
- Gereksiz soyutlama, framework veya paket ekleme. Yeni paket gerekiyorsa önce sor.
