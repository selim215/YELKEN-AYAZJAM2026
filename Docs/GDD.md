# Kül ve Kum: İstenmeyen Miras — GDD Özeti

> Kaynak: `Docs/GDD - Kul ve Kum.pdf` (AyazJam final taslak). Çelişki olursa PDF geçerlidir.

## Kimlik
- **Tema:** İstenmeyen Miras — güç bir ödül değil, kurtulunması gereken bir yük.
- **Tür:** 2D Top-Down aksiyon / Boss Rush / Zaman döngüsü.
- **Platform:** PC (Windows), klavye + fare.
- **Hedef his:** Gerilim, vicdan azabı, sabırla kalıp çözme, kendi alışkanlıklarınla yüzleşme.

## Kontroller
| Tuş | Eylem | Kod adı (Input Action) |
|-----|-------|------------------------|
| WASD | Hareket (360°) | `Move` |
| Fare | Nişan / bakış | `Look` |
| Sol tık | Temel saldırı | `Attack` |
| Space | Kaçınma (dash) | `Dash` |
| R | Laneti bilerek aç | `Curse` |
| T | Zamanı geri sar | `Rewind` |

## Çekirdek döngü
1. **Meydana çıkış:** Çocuk, bileğindeki Kum Saati ile köy meydanına girer. 10–15 masum köylü + lanet sahibi düşmanlar.
2. **Kalıp okuma:** Her düşmanın sabit, öğrenilebilir 3 aşamalı saldırı kalıbı var. Açık anı bekle, vur.
3. **Öfke Barı:** Hasar aldıkça / zaman geçtikçe dolar. R ile isteyerek açılır ya da dolunca kontrolsüz tetiklenir.
4. **Miras al / reddet:** Lanetliyken (Enraged) öldürülen düşmanın laneti+yeteneği oyuncuya geçer (Öfke barı kalıcı olarak daha hızlı dolar). Lanetsiz yenersen miras reddedilir, lanetin bir mührü kırılır.
5. **Kum Saati:** Ölümde veya T ile zaman geri sarılır. Önceki turda öldürülen köylülerin hayalet izleri kalır, kum azalır.

## Mekanik sistemler
- **Çift tetiklemeli lanet (Enraged):** Her kullanımda maksimum öfke eşiği daralır, lanet süresi uzar.
- **Köylü halüsinasyonu:** Lanet aktifken koyu kızıl ekran filtresi; köylülerin görsel ve sesleri canavara döner. Lanet bitince yerde masum köylüler yatar. **Köylüler gerçekte hep köylüdür — sadece sunum değişir.**
- **Miras transferi / reddi:** Lanetli öldürme = yetenek + lanet yükü. Lanetsiz = temiz zafer.
- **Kum Saati ve döngü izleri:** Geri sarışta kum sızıntısı tuzakları ve öldürülen köylü silüetleri kalıcı kalır. Kum = sınırlı kaynak.
- **Alışkanlık okuyan Final Boss:** Oyun boyunca kaydedilir: kaçınma yönü (sağ/sol eğilimi), saldırı mesafesi (yakın/uzak oranı), ortalama lanet açma zamanı.

## Düşmanlar
- **Mirasçı — Ağır Kılıçlı Muhafız:** Oyuncuya doğru 2 ağır savurma → 1.5 sn silahını kaldırırken savunmasız. Doğru cevap: 2. savurmadan sonra arkasına geç, vur.
- **Mirasçı — Gölgeli Avcı:** Yaklaşınca geri sıçrar, üçlü hançer atar. Köşeye sıkışınca veya 3. atıştan sonra nefes nefese kalıp açık verir.
- **Final Boss — Ailenin İlk Lanetlisi (Kendi Gölgen):** Kayıtlı 3 istatistiği okur. Oyuncu hep sağa kaçıyorsa saldırıyı sağa yönlendirir; hep lanetle saldırdıysa parry ile cezalandırır.

## Sonlar (mekanik kararlara göre, diyalogla değil)
- **Kötü Son — Mirasın Yeni Sahibi:** Mirası kabul ederek (lanetli öldürerek) ilerlemek veya Kum Saati'ndeki kumu tüketmek. Çocuk canavara dönüşür, Kum Saati sonraki nesle geçer.
- **İyi Son — Zinciri Kıran:** Tüm mirasçılar ve Final Boss lanete teslim olmadan, sadece kalıp okuyarak yenilir. Kum Saati kırılır.

## Öncelik planı
1. **Öncelik 1 — Çekirdek his:** Hareket, dash, kılıç vuruş hissi, Öfke Barı dolunca köylülerin canavara dönüşmesi.
2. **Öncelik 2 — Düşman kalıpları + Kum Saati:** En az 2 ara düşman; ölüm/T ile geri sarma + hayalet izler.
3. **Öncelik 3 — Final Boss + cila:** Alışkanlık okuyan boss AI, kalp atışı sesi, ekran titremesi, iki son ekranı.
