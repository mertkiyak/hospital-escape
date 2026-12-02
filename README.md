<p align="center">
  <img src="media/banner.png" alt="Hospital Escape" width="100%">
</p>

<p align="center">
  <b>Terk edilmiş bir yeraltı araştırma hastanesinde geçen, izometrik low-poly bir kaçış odası / bulmaca oyunu.</b><br>
  <i>An isometric low-poly escape-room puzzle game set in an abandoned underground research hospital.</i>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Unity-6000.5-black?logo=unity" alt="Unity 6">
  <img src="https://img.shields.io/badge/URP-Universal%20Render%20Pipeline-informational" alt="URP">
  <img src="https://img.shields.io/badge/C%23-149%20dosya%20%C2%B7%2031k%20sat%C4%B1r-239120?logo=csharp" alt="C#">
  <img src="https://img.shields.io/badge/Platform-Android%20%7C%20iOS%20%7C%20Windows-lightgrey" alt="Platform">
</p>

---

## Hikâye

**14 Mart 2021, saat 03:17.** Meridian Araştırma Hastanesi'nin bütün saatleri aynı anda durdu.

Bir hasta yatağında uyanıyorsun. Bileğinde yalnızca bir bileklik var: **D-07**. Koridorlar boş, elektrik kesik, kapılar kilitli. Hastanenin güvenlik yapay zekâsı **SENTINEL** hâlâ çalışıyor ve kapıları senin için açmaya hiç niyetli değil.

Dokuz oda boyunca dağılmış notları, kartları, fotoğrafları ve bulmacaları bir araya getirerek hem dışarı çıkmanın yolunu hem de *Lazarus* adlı gizli projenin ve kendi geçmişinin ne olduğunu ortaya çıkaracaksın. Oyunun **iki farklı sonu** var.

## Ekran Görüntüleri

<p align="center">
  <img src="media/screenshot_1.jpg" width="49%">
  <img src="media/screenshot_2.jpg" width="49%">
  <img src="media/screenshot_3.jpg" width="49%">
  <img src="media/screenshot_4.jpg" width="49%">
  <img src="media/screenshot_5.jpg" width="49%">
  <img src="media/screenshot_6.jpg" width="49%">
</p>

## Oynanış

- **Karakter yok, yürüme yok.** Oda sabit izometrik açılardan görülür; oklarla oda etrafında döner, nesnelere tıklayarak yakınlaşırsın.
- **Tıkla ve keşfet.** Nesneleri 3D olarak elinde çevirip incele, envantere al, sürükleyip dünyadaki bir mekanizmaya bırak.
- **Zamanlayıcı, ölüm, kaybetme yok.** İlerleme tamamen bulmaca, eşya ve bilgiyle açılır.
- **Metroidvania tarzı kilitler.** Bir odada bulduğun kart, anahtar ya da elektrik, önceki odalarda kapalı kalan yerleri açar; geri dönmek oyunun parçası.
- **Kalıcı dünya.** Açılan kapı açık kalır, çözülen bulmaca çözülmüş kalır; ilerleme otomatik kaydedilir.

### Öne çıkan bulmacalar

| | |
|---|---|
| 🔋 **Pilli keypad** | Masadaki pilleri keypad'in gözüne tak, ekranı canlandır, kodu bul. |
| 🖼️ **Kırık tablo** | Beş parçaya bölünmüş fotoğrafı çerçevede birleştir; arkasında bir kod saklı. |
| 🚰 **Boru ve vana hattı** | Döner boru karoları ve sahnelere dağılmış beş renkli vana çarkıyla soğutma hattını doldur. |
| ⚡ **Sigorta + dizel jeneratör** | Dört sigortayı bul, jeneratöre yakıt koy, paneli doğru hazırla ve tesise elektriği geri ver. |
| 📚 **Kitaplık** | Sırtlarındaki çizimler tek bir resmin dilimleri olan kitapları doğru sıraya diz. |
| 🧪 **Eczane** | UV lambasıyla duvardaki gizli tarifi ortaya çıkar, sıvıları karıştır, ısıtma dolabında serumu hazırla. |
| 🗄️ **Arşiv** | Hasta dosyalarının arasında doğru ismi ara. |
| 🎛️ **Lazarus cihazı** | Sembollü kadranlar, 5x5 şifre konsolu ve hafıza ekranıyla finale ulaş. |

Bunlara ek olarak gizli **oyuncak koleksiyonu**, başarımlar, fotoğraf albümü, plak çalar ve hikâyeyi anlatan belgeler var.

## Teknik Detaylar

Proje **Unity 6 (URP)** ve **yeni Input System** ile geliştirildi; mobil (dokunmatik) öncelikli tasarlandı.

- **Kamera:** Cinemachine 3 ile tek gerçek kamera + sabit görünüş noktaları; odanın etrafında silindirik geçişler, yakın plan (odak) görünüşleri.
- **Etkileşim:** Tek bir tıklama yönlendirici (`InteractionController`), `Interactable` tabanlı mekanizmalar, envanterden dünyaya sürükle-bırak (`IItemDropTarget`).
- **Kapı arkası portalları:** Kendi yazdığım bir URP Renderer Feature, kapı boşluğundan görünen koridorları stencil maskesiyle çizer.
- **Prosedürel içerik:** Oyundaki modellerin, dokuların ve belgelerin büyük kısmı (jeneratör, Lazarus cihazı, kasa, kart okuyucular, belgeler, harita, arşiv kartları...) Python script'leriyle üretildi (`Tools/`).
- **Editör araçları:** Tek parça modelleri açılır kapaklı dolaba, çekmeceye ya da sandığa çeviren, bulmacaları ve kamera görünüşlerini tek tıkla kuran özel Unity menüleri (`Source/Scripts/Editor/`).
- **Shader'lar:** Sallanan sıvı, UV mürekkebi, CRT hafıza ekranı, prosedürel oda gökyüzü, portal maskesi (`Source/Shaders/`).
- **Kayıt sistemi:** JSON tabanlı, atomik yazımlı otomatik kayıt; envanter eşyaları bir eşya kataloğundan geri kurulur.
- **Mobil performans:** Ekran dururken düşük kare hızında çizim (`RenderPacer`), static batching, kalite seviyeleri, DPI'a göre dokunma eşikleri.
- **Arayüz:** Tamamen koddan kurulan, Türkçe karakter destekli UI kiti; ana menü, HUD, duraklatma, ayarlar, öğretici ipuçları, son ekranları.

## Depo İçeriği

```
Source/Scripts/   Oyunun C# kodu (oynanış + editör araçları)
Source/Shaders/   Özel shader'lar
Tools/            Model, doku ve ses üreten Python script'leri
media/            Görseller
```

> Bu depo bir **vitrin / portföy** deposudur. Unity projesinin tamamı, Asset Store lisanslı üçüncü parti modeller ve paketler içerdiği için burada paylaşılmamıştır; yani bu depo tek başına açılıp derlenemez.

---

## English

**March 14, 2021, 03:17.** Every clock in the Meridian Research Hospital stopped at the same moment.

You wake up in a hospital bed with nothing but a wristband: **D-07**. The halls are empty, the power is out, and the facility's security AI, **SENTINEL**, is still locking every door. Across nine rooms you piece together notes, keycards, photos and mechanisms to find a way out and uncover the secret *Lazarus* project. Two endings.

- Point-and-click only: no avatar, no walking. Rotate between fixed isometric viewpoints and zoom into close-ups.
- Inspect items in 3D, collect them, drag them from the inventory onto mechanisms in the world.
- No timers, no death, no fail state; Metroidvania-style gating with backtracking and a persistent world.
- Built with Unity 6 (URP), Cinemachine 3 and the new Input System; mobile-first (Android / iOS).

This is a showcase repository with the game's own C# code, shaders and Python content generators. The full Unity project is not included because it contains licensed third-party Asset Store content.

## Geliştirici

**Mert Kıyak** · [GitHub](https://github.com/mertkiyak)

© 2026 Mert Kıyak. Tüm hakları saklıdır. Kod inceleme ve portföy amacıyla paylaşılmıştır.
