# Mimari tasarım ve teknik tercihler

Bu belge sistemin nasıl kurulduğunu, neden bu teknolojilerin seçildiğini ve yüksek hacimde veri bütünlüğünün nasıl korunduğunu açıklar.

## 1. Genel bakış

```
  Tarayıcı (React)
       │  multipart/form-data (CSV)          JSON / CSV dışa aktarım
       ▼                                      ▲
  ┌─────────────────────────── ASP.NET Core API ───────────────────────────┐
  │ ImportsController ──► ImportService (yükleme, sorgu, dışa aktarım)      │
  │        │                    │                                          │
  │        │ kaydet + kuyruğa al ▼                                          │
  │        │              IImportFileStorage ──► disk (akış yazımı)         │
  │        │              IImportJobQueue (Channel<Guid>)                   │
  └────────┼────────────────────┬───────────────────────────────────────────┘
           │                    │ tüketir
           │          ┌─────────▼──────────────┐
           │          │ ImportWorker            │  MaxConcurrentJobs ile sınırlı
           │          │ (BackgroundService)     │
           │          └─────────┬──────────────┘
           │                    ▼
           │          CustomerImportProcessor
           │           1. CSV akışı (satır satır)
           │           2. Doğrulama (Domain)
           │           3. Parti (1000 satır)
           │                    ▼
           │          IImportBatchWriter ──► tek transaction:
           │            • müşteriler (unnest + ON CONFLICT DO NOTHING)
           │            • hata kayıtları (unnest)
           │            • işin sayaçları + checkpoint
           ▼                    ▼
        PostgreSQL 16: import_jobs · import_record_errors · customers
```

## 2. Katmanlar ve bağımlılık yönü

| Katman | Proje | Sorumluluk | Bağımlılık |
| --- | --- | --- | --- |
| Domain | `CustomerImport.Domain` | Varlıklar (`ImportJob`, `ImportRecordError`, `CustomerRecord`), durum kuralları, alan doğrulayıcıları | Yok (yalnızca BCL) |
| Application | `CustomerImport.Application` | İş akışı (`CustomerImportProcessor`), servisler, port arayüzleri, DTO'lar | Domain |
| Infrastructure | `CustomerImport.Infrastructure` | Npgsql ile kalıcılık, CSV ayrıştırıcı, yerel dosya deposu, `Channel` kuyruğu, `BackgroundService` | Application, Domain |
| Presentation | `CustomerImport.Api` | HTTP uç noktaları, ProblemDetails hata yönetimi, kompozisyon kökü | Application, Infrastructure |

Bağımlılıklar yalnızca içe doğru akar. İş kuralları (örneğin T.C. kimlik algoritması veya "hiçbir kayıt aktarılamadıysa Failed" kararı) veritabanı veya HTTP kodundan bağımsız olduğu için birim testiyle doğrudan sınanabilir.

**SOLID notları**

- *Single Responsibility:* Ayrıştırıcı yalnızca CSV biçimini, `CustomerRecordValidator` yalnızca alan kurallarını, `PostgresImportBatchWriter` yalnızca yazmayı bilir.
- *Open/Closed:* Yeni bir doğrulama kuralı `CustomerRecordValidator` içine eklenir; yeni bir kaynak biçimi (ör. Excel) için yalnızca `ICsvRecordReader` benzeri yeni bir okuyucu yazılır.
- *Dependency Inversion:* `CustomerImportProcessor` veritabanını değil `IImportBatchWriter` portunu bilir. Testlerde bellek içi sahte uygulamalar kullanılır (`InMemoryBatchWriter`, `InMemoryImportJobRepository`).

## 3. İşlem akışı

1. **Yükleme (`POST /api/imports`)**: Uzantı (`.csv`), boyut ve boş dosya kontrolü yapılır. Dosya 81 KB'lık parçalarla diske akıtılır (belleğe alınmaz). Başlık satırı hemen doğrulanır; kolon eksikse dosya silinir ve 400 döner. Geçerliyse `ImportJob` `Pending` olarak kaydedilir, işlem numarası (GUID) döner ve iş kuyruğa alınır. Yanıt **202 Accepted** olur.
2. **İşleme**: İşçi kuyruktan işi alır ve `MaxConcurrentJobs` sınırı içinde ayrı bir DI kapsamında çalıştırır. İlk olarak dosya satırları sayılır (toplam kayıt), iş `Processing` olur.
3. **Parti döngüsü**: Satırlar 1000'lik partiler halinde doğrulanır. Dosya içi mükerrerler bellekteki bir `HashSet` ile, veritabanı çakışmaları ise unique kısıtlarla belirlenir.
4. **Atomik yazım**: Her parti tek transaction'da yazılır: müşteriler, hata kayıtları, sayaçlar ve checkpoint. Ya hepsi işler ya hiçbiri.
5. **Tamamlanma**: Sayaçlara göre nihai durum belirlenir (aşağıdaki tablo).

| Koşul | Sonuç |
| --- | --- |
| Veri satırı yok, ya da başarılı kayıt = 0 | `Failed` (neden açıklamasıyla) |
| Başarılı > 0, hatalı + mükerrer = 0 | `Completed` |
| Başarılı > 0, hatalı + mükerrer > 0 | `PartiallyCompleted` |
| Başlık eksik, dosya okunamadı, beklenmeyen hata | `Failed` |

## 4. Veri tutarlılığı

**Checkpoint ile devam (resume).** `import_jobs.checkpoint_row_no` her parti ile aynı transaction içinde güncellenir. Sunucu parti ortasında kapanırsa, işçi açılışta `Pending`/`Processing` işleri bulur ve yalnızca checkpoint'ten sonraki satırları işler. Böylece bir kayıt iki kez yazılmaz ve sayaçlar şişmez. Bu davranış `ResumesFromCheckpoint_WithoutReprocessingCommittedRows` testiyle doğrulanır.

**Mükerrer tespiti üç katmanda:**

1. *Dosya içi:* Parti içinde T.C. kimlik no `HashSet` ile kontrol edilir.
2. *Veritabanı:* `customers` tablosunda `UNIQUE(national_id)`, `UNIQUE(customer_id)`, `UNIQUE(email)`. `INSERT ... ON CONFLICT DO NOTHING ... RETURNING national_id` ile eklenen kayıtlar döner; dönmeyenler mükerrer olarak kaydedilir.
3. *Eşzamanlılık:* İki dosya aynı anda aynı müşteriyi yüklerse veritabanı kısıtı yarışı çözer; ikinci yazan atlanır ve mükerrer raporlanır. Uygulama katmanında kilit gerekmez.

**Migration bütünlüğü.** Gömülü SQL dosyaları ad sırasıyla, her biri kendi transaction'ında uygulanır ve `schema_migrations` tablosuna yazılır. `pg_advisory_lock` sayesinde birden fazla örnek aynı anda başlasa bile şema yalnızca bir kez değişir.

## 5. Yüksek hacim ve bellek

- **Akış okuma:** `CsvRecordParser` karakter akışıyla çalışır; dosya hiçbir zaman tamamen belleğe alınmaz. Bellek kullanımı yaklaşık "bir parti + bir satır" boyutundadır (1000 satır), dosya boyutundan bağımsızdır.
- **Toplu yazım:** Müşteriler tek bir `unnest(...)` ifadesiyle eklenir; satır başına round-trip yoktur. 1.000.000 satır ≈ 1.000 transaction.
- **İki geçiş:** Toplam satır sayısı için ilk geçiş yalnızca sayar (bellek tutmaz); ikinci geçiş işler. Bu, ilerleme yüzdesinin baştan doğru olmasını sağlar.
- **Paralellik:** Birden fazla dosya `MaxConcurrentJobs` sınırı içinde paralel işlenir. Her iş kendi bağlantı ve transaction'ını kullanır; `NpgsqlDataSource` bağlantı havuzunu paylaşır.
- **İptal:** Tüm döngüler `CancellationToken` kontrol eder. Uygulama kapanırken iş `Processing` olarak kalır ve bir sonraki açılışta devam eder.

## 6. Hata yönetimi ve raporlama

- Satır hataları **iş akışını durdurmaz**. Her satır bağımsız değerlendirilir ve hata kaydı satır numarası, alan adları, açıklama ve ham içerikle saklanır.
- Bir satırdaki tüm alan hataları birleştirilir (`Ad: ... | Soyad: ...`), böylece düzeltme tek turda yapılabilir.
- API hataları **RFC 7807 ProblemDetails** biçimindedir. İç ayrıntılar (yığın izi, SQL) istemciye gönderilmez; yalnızca sunucu günlüğüne yazılır.
- CSV dışa aktarımı Excel'in formül enjeksiyonuna karşı korunur: `=`, `+`, `-`, `@` ile başlayan hücrelerin başına `'` eklenir.

## 7. Arayüz tasarımı

- **Bilgi mimarisi:** Tek bir "İçe aktarmalar" ekranı (yükleme + geçmiş), ve her işlem için ayrıntı sayfası (ilerleme, sayaçlar, hata tablosu).
- **Canlı izleme:** Devam eden işler varken liste 2 saniyede, detay 1,5 saniyede bir yenilenir; iş bittiğinde sorgulama durur.
- **Yükleme:** XHR ile gerçek yükleme ilerlemesi gösterilir; sürükle-bırak ve klavye erişilebilirliği desteklenir.
- **Tasarım sistemi:** Renk, yarıçap ve gölge değerleri CSS değişkenlerinde tutulur (`styles/app.css`). Durum rozetleri ve sayaç kartları tek bir kaynaktan üretilir. `prefers-reduced-motion` desteklenir.

## 8. Güvenlik

- Girdi doğrulama: uzantı, boyut, başlık sözleşmesi, her alan için biçim ve uzunluk sınırları.
- Dosya adı `Path.GetFileName` ile temizlenir; diskteki dosya adı rastgele GUID'dir (yol geçişi engellenir).
- SQL: tüm sorgular parametreli; dinamik SQL yalnızca sabit kolon listeleri için kullanılır.
- CORS yalnızca yapılandırılmış kaynaklara açıktır.
- **Eksik:** Kimlik doğrulama/yetkilendirme yoktur (bkz. README "Bilinen sınırlamalar").

## 9. Teknoloji tercihleri

| Konu | Seçim | Gerekçe |
| --- | --- | --- |
| Backend çatısı | .NET 8 ASP.NET Core | LTS sürümü, yerleşik DI, BackgroundService, yüksek performanslı Kestrel |
| Veritabanı erişimi | Npgsql + ham SQL | Toplu `unnest` ve `ON CONFLICT` gibi PostgreSQL'e özgü ifadeler ORM ile zor ve yavaş; SQL açık ve denetlenebilir |
| Veritabanı | PostgreSQL 16 | Unique kısıtlar, `ON CONFLICT`, `unnest`, advisory lock, güçlü tip sistemi |
| Kuyruk | `System.Threading.Channels` | Ek altyapı gerektirmez; durum veritabanındadır, bu yüzden kuyruk kaybı kurtarılabilir |
| CSV | Özel akış ayrıştırıcı | RFC 4180 uyumu, çok satırlı alan, ayırıcı tespiti; bağımlılık yok ve bellek kontrollü |
| Testler | xUnit + Testcontainers | Entegrasyon testleri gerçek PostgreSQL'e karşı çalışır |
| Frontend | React + TypeScript + Vite | Hızlı derleme, tip güvenliği, sade dağıtım (statik dosya) |
| Dağıtım | Çok aşamalı Docker imajları + nginx | Küçük çalışma imajları; nginx `/api` isteklerini proxy'ler |

## 10. Ölçekleme yolu

Mevcut tasarım tek örnekte 1 milyon satırı hedefler. Daha büyük yük için:

1. Kuyruğu RabbitMQ / Azure Service Bus gibi dayanıklı bir mesaj aracına taşımak ve işçileri yatay çoğaltmak.
2. Dosya deposunu S3 / Azure Blob'a taşımak.
3. `customers` tablosunu `customer_id` veya bölge bazında bölümlemek (partitioning) ve `COPY` tabanlı yazıma geçmek (yalnızca yeni kayıt ağırlıklıysa).
4. Hata tablosunu aylık bölümlere ayırmak ve eski işleri arşivlemek.
