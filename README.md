# YMH219-FaceRecognition

OpenCvSharp ile kameradan veya dosyadan **yüz algılama ve yerel tanıma** yapan Windows Forms uygulaması.
YMH 219 – Nesne Tabanlı Programlama dersi ek uygulama ödevidir. Uygulama **tamamen çevrimdışı** çalışır.

![.NET](https://img.shields.io/badge/.NET-8.0-512BD4) ![WinForms](https://img.shields.io/badge/UI-Windows%20Forms-0078D4) ![OpenCV](https://img.shields.io/badge/OpenCvSharp-4.13-2ea44f)

**Öğrenci:** Enes ALADAĞ  ·  **Öğrenci No:** 250541128

---

## Kullanılan Teknolojiler / NuGet Paketleri

| Paket / Teknoloji | Görevi |
|---|---|
| C#, .NET 8 (`net8.0-windows`), Windows Forms | Uygulama ve arayüz |
| `OpenCvSharp4` | Haar Cascade, LBPH, optik akış, DNN |
| `OpenCvSharp4.Extensions` | `Mat` → `Bitmap` dönüşümü |
| `OpenCvSharp4.runtime.win` | Windows için yerel OpenCV kütüphaneleri |

## Kurulum ve Çalıştırma

Gereksinimler: Windows 10/11 (x64), .NET 8 SDK veya Visual Studio 2022 (".NET masaüstü geliştirme" iş yükü).

```powershell
git clone https://github.com/enesaladagg/YMH219-FaceRecognition.git
```

```powershell
cd YMH219-FaceRecognition
```

```powershell
dotnet run --project YMH219-FaceRecognition.csproj
```

Visual Studio kullanıyorsanız `YMH219-FaceRecognition.sln` dosyasını açıp **F5**'e basın.
İlk derlemede NuGet paketleri internetten indirilir; çalışma sırasında ağ kullanılmaz.

### Kullanım

1. **▶ Kamera Başlat** ile canlı akışı açın veya **Görüntü Seç** ile bir fotoğraf yükleyin.
2. "Kişi adı" alanına gönüllünün adını yazıp **Örnek Topla**'ya basın (kamerada 50 örnek; karede tek kişi olmalı, ekrandaki "düz bakın / sağa / sola / gülümseyin" yönergelerini izleyin).
3. İkinci bir kişi için 2. adımı tekrarlayın, ardından **Modeli Eğit**'e basın.
4. Tanınan yüzler **yeşil**, bilinmeyenler **kırmızı** çerçeve alır. Eşiği kaydırıcıyla ayarlayın.
5. **CSV Rapor** ile yoklama ve süre istatistiklerini dışa aktarın.

### Esneme kalibrasyonu (önerilir)

Kamera açıkken **Eğitim** sayfasında önce **Ağız kapalı**, sonra **Ağız açık** düğmesine basın. Uygulama bıyık, ışık
ve yüz şeklinize göre ağzın açık olup olmadığını öğrenir. Yapılmazsa genel bir eşik kullanılır ve daha çok yanılır.

### Duruş eğitimi

Kamera açıkken **Eğitim** sayfasının altındaki duruş düğmelerinden birine basın (ör. "Ayakta"); 5 saniyelik
geri sayımda o pozisyonu alın, ses duyulana kadar bekleyin. En az iki duruş (en iyisi hepsi) kaydedilince
uygulama kendi örneklerinizden k-en yakın komşu (k-NN) ile karar verir. Kamera yeri veya ortam değişirse
yeniden kaydedin. Eğitim yapılmazsa ilk saniyelerdeki dik oturuş referans alınarak kurallar uygulanır.

Dosyaların yeri (derleme çıktı klasörü, ör. `bin/Debug/net8.0-windows/`):

| Klasör | İçerik |
|---|---|
| `Dataset/{KisiAdi}/` | Eğitim örnekleri (100x100 gri) |
| `Models/` | `trained_lbph_model.yml`, `labels.json`, `posture_samples.json`, `mouth_samples.json` |
| `CapturedFaces/` | Anlık kayıtlar ve kırpılan yüzler |
| `Reports/` | CSV raporları |

## Temel Özellikler

- Canlı kamera (Başlat / Durdur) ve statik fotoğraf olmak üzere çift giriş modu
- Aynı karede birden fazla yüzün algılanıp işaretlenmesi
- Arayüzden veri toplama, LBPH eğitimi, kişi silme
- Her yüz için ad ve yüzde güven skoru (görüntüde ve sağ panelde)
- Kamera yok / meşgul, `.xml` veya `.yml` eksik / bozuk durumlarında Türkçe uyarı
- Modüller onay kutularıyla çalışma anında açılıp kapatılır

## 11 Analiz Modülü

| # | Modül | Yöntem |
|---|---|---|
| 1 | Veri Kalitesi Denetçisi | Laplacian varyansı ve ortalama parlaklık; bulanık / karanlık örnek reddedilir |
| 2 | LBPH Kimlik Tanıma | CLAHE + `LBPHFaceRecognizer`, veri çoğaltma, son karelerin oylaması; baş dönünce kimlik en çok 8 sn korunur "(takip)"; TrackBar (40–100) ile eşik |
| 3 | Canlılık Kontrolü | Göz kırpma (açık → kapalı → açık) izlenir |
| 4 | Duygu Analizi | `emotion-ferplus-8.onnx` varsa CNN (Mutlu, Nötr, Şaşkın, Üzgün, Sinirli, Ciddi); yoksa gülümseme cascade'i + ağız / göz oranları |
| 5 | Bakış Yönü ve Baş Açısı | Göz merkezlerinin sapması, `Math.Atan2` ile yatıklık, yön oku |
| 6 | Vücut Duruşu | Kullanıcı örnekleriyle eğitilen k-NN; eğitilmemişse kalibrasyona göre kurallar; yüz kaybolunca üst vücut cascade'i; MoveNet ONNX varsa 17 eklem |
| 7 | Odak ve Yorgunluk | 1,5 sn kapalı göz → uyuklama; ağız 1,5 sn açık → esneme (kullanıcı kalibrasyonuyla k-NN, yoksa açıklık oranı); odak skoru |
| 8 | Mesafe Ölçer | İğne deliği modeli `D = (W × f) / P`, W = 6,3 cm |
| 9 | El ve Kafa Jestleri | Farneback optik akışı; el sallama → anlık kayıt, baş sallama → Evet / Hayır (varsayılan kapalı) |
| 10 | Müfettiş ve Gizlilik Kalkanı | Ham / CLAHE / LBP önizlemeleri; tanınmayan yüzlere Gaussian Blur |
| 11 | Yoklama ve Davranış Analitiği | Kişi başı 30 sn bekleme süresi, duygu / duruş süreleri, CSV |

### İsteğe bağlı ONNX modelleri

"Üzgün" ve "Sinirli" duyguları yalnızca FER+ modeli eklendiğinde hesaplanır. Resmi kaynak: [onnx/models, Emotion FER+](https://github.com/onnx/models/tree/main/validated/vision/body_analysis/emotion_ferplus) (yaklaşık 33 MB).

`emotion-ferplus-8.onnx` ve `movenet_singlepose_lightning.onnx` dosyaları projenin `Models/` klasörüne
konup yeniden derlenirse derin öğrenme moduna geçilir. Dosyalar depoya dahil değildir. Model
çalıştırılamazsa uygulama uyarı verip geometrik moda döner.

## Mimari

```
Core/      IFaceProcessorStep, FaceProcessorStepBase, ProcessingPipeline, FrameContext, sonuç sınıfları
Steps/     Her biri tek sorumluluğa sahip analiz modülleri
Services/  VisionEngine, CameraService, FaceModelService, DatasetService, çizim ve yardımcılar
UI/        Tema ve PipelineInspector kontrolü
MainForm   Yalnızca arayüz olayları
```

- **Arayüz ve kalıtım:** tüm modüller `IFaceProcessorStep` uygular; ortak davranış `FaceProcessorStepBase`'dedir.
- **Çok biçimlilik:** `ProcessingPipeline` modüllerin türünü bilmeden sırayla `Process` çağırır.
- **Thread güvenliği:** kamera `Task` + `CancellationToken` ile arka planda okunur, arayüz `BeginInvoke` ile güncellenir.
- **Bellek:** `Mat` nesneleri `using` ile, eski `Bitmap`'ler `Dispose` ile serbest bırakılır.
- **Türkçe karakterli yollar:** OpenCV'ye yalnızca göreli ASCII yol verilir; görüntüler bellekte kodlanıp çözülür.

## Ekran Görüntüleri

**Yüz tanındı (yeşil çerçeve):** ad ve güven skoru, duygu / duruş / mesafe sonuçları ve sağda müfettiş önizlemeleri

![Tanınan yüz](docs/screenshots/ana-ekran.png)

**Eşiğin altında kaldı (kırmızı çerçeve):** baş yana dönünce güven düştüğü için yüz "Bilinmeyen" olarak işaretlenir; bakış oku dönüş yönünü gösterir

![Bilinmeyen yüz](docs/screenshots/bilinmeyen-yuz.png)

## Gizlilik ve Güvenlik

- Yalnızca ders kapsamında, **gönüllü ve izin vermiş** kişilerin örnekleriyle kullanılmalıdır.
- Hiçbir veri ağ üzerinden gönderilmez; gizli veya arka planda kayıt yapılmaz.
- Görüntü kaydı yalnızca kullanıcı isteğiyle olur: örnek toplama, kayıt düğmeleri veya açıkça etkinleştirilen el sallama jesti.
- `Dataset/`, `CapturedFaces/`, `Reports/` ve eğitilen model `.gitignore` ile depo dışında tutulur.

## Bilinen Sınırlamalar / Geliştirme Notları

- Haar Cascade en iyi önden bakan yüzlerde çalışır. Yan profil ayrı bir cascade ile bulunur, ancak profilde
  kimlik, duygu ve göz ölçümü yenilenmez. Loş ışıkta yüz kaçabilir. Eğik veya yatay baş için görüntü döndürülerek
  yeniden aranır, kısa kaçırmalarda son konum 0,6 sn korunur.
- Baş belirgin döndüğünde veya ışık arkadan geldiğinde güven düşer ve kayıtlı kişi "Bilinmeyen" görünebilir;
  eşik kaydırıcısı ve farklı pozlardan örnek toplamak bunu azaltır. Takip kesilmeden dönülürse son doğrulanan
  ad kısa süre korunur; bu sırada yüz yeniden doğrulanmaz.
- LBPH güven yüzdesi, mesafeden türetilen bir göstergedir (`(1 − mesafe / 150) × 100`), olasılık değildir.
- Canlılık kontrolü yalnızca basit bir gösterimdir; video tekrarı ile aldatılabilir, güvenlik amaçlı kullanılamaz.
- Göz / ağız açıklığı yüz noktaları (landmark) olmadan piksel tabanlı tahmin edilir; gözlük, sakal ve ışık
  uyuklama, esneme ve duygu sonuçlarını etkiler.
- Duruş eğitimi aynı kamera konumu, ortam ve kişi için geçerlidir (öznitelikler küçültülmüş görüntü ve yüz
  konumudur). Ayakta veya çömelirken kameranın sizi görmesi gerekir. Eğitimsiz modda sonuçlar kabadır.
- Mesafe, kameranın yatay görüş açısı 60° varsayılarak hesaplanır; kalibrasyon yapılmamıştır.
- Jest eşikleri sabittir; arka planda hareket varsa yanlış algılama olabilir.
- FER+ modelinin yüklenip çalıştığı doğrulandı (doğruluğu ölçülmedi). MoveNet modu gerçek modelle denenmedi.

---

**Ders:** YMH 219 – Nesne Tabanlı Programlama  ·  **Öğrenci:** Enes ALADAĞ  ·  **Öğrenci No:** 250541128
