# Yüksek Hacimli Veri Aktarım ve İşleme Sistemi

CSV dosyalarıyla gelen müşteri kayıtlarını iş kurallarına göre doğrulayan, uygun olanları merkezi PostgreSQL veritabanına aktaran ve hatalı kayıtları ayrıntılı raporlayan arka plan işleme sistemi.

- **Backend:** .NET 8 (ASP.NET Core Web API), Npgsql, PostgreSQL 16
- **Arayüz:** React 18 + TypeScript + Vite
- **Ölçek:** Tek dosyada 1.000.000 satıra kadar, akış (streaming) tabanlı işleme; aynı anda birden fazla dosya
- **Dağıtım:** Dockerfile'lar ve `docker-compose.yml`

Mimari ayrıntıları için [ARCHITECTURE.md](ARCHITECTURE.md), endpoint'ler için [docs/API.md](docs/API.md) dosyasına bakın.

---

## Özellikler

| Alan | Özellik |
| --- | --- |
| Dosya yönetimi | CSV yükleme, uzantı ve boyut kontrolü, benzersiz işlem numarası, geçmiş listeleme |
| Veri işleme | Zorunlu alan, biçim, T.C. kimlik no (algoritma kontrollü), e-posta, telefon ve tarih doğrulaması |
| Mükerrer kontrol | Dosya içi ve mevcut veritabanı kayıtlarına karşı (T.C. kimlik no, e-posta, müşteri numarası) |
| İşlem takibi | Durum, toplam/işlenen/başarılı/hatalı/mükerrer sayaçları, başlangıç ve bitiş zamanı, yüzde ilerleme |
| Hata raporu | Satır numarası, hata türü, alan, açıklama, ham kayıt; sayfalı API ve CSV dışa aktarım |
| Dayanıklılık | Checkpoint ile yarım kalan işlerin sunucu yeniden başladığında kaldığı yerden devam etmesi |
| Arayüz | Sürükle-bırak yükleme, canlı ilerleme, durum rozetleri, hata tablosu ve dışa aktarım |

### Durumlar

| Durum | Anlamı |
| --- | --- |
| `Pending` | Dosya kaydedildi, sırası bekleniyor |
| `Processing` | Satırlar işleniyor |
| `Completed` | Tüm satırlar sorunsuz aktarıldı |
| `PartiallyCompleted` | Bazı satırlar aktarıldı; bazıları hatalı veya mükerrer |
| `Failed` | Dosya okunamadı (ör. eksik kolon) veya hiçbir kayıt aktarılamadı |

### CSV biçimi

Dosyanın şu kolonları içermesi beklenir (başlık adları büyük/küçük harf, boşluk ve alt çizgi farkı önemsenmez; kolon sırası serbesttir; ayırıcı `,` veya `;` olabilir; UTF-8 ve BOM desteklenir):

| Kolon | Açıklama | Kural |
| --- | --- | --- |
| `Customer ID` | Müşteri numarası | Zorunlu, en fazla 50, yalnızca harf/rakam/`-`/`_` |
| `First Name` | Ad | Zorunlu, en fazla 100, harf/boşluk/`'`/`-` |
| `Last Name` | Soyad | Zorunlu, en fazla 100, harf/boşluk/`'`/`-` |
| `National ID` | T.C. kimlik numarası | Zorunlu, 11 hane, ilk hane 0 değil, kontrol hanesi doğru |
| `Email` | E-posta | Zorunlu, biçim kontrolü, küçük harfe çevrilir |
| `Phone` | Telefon | Zorunlu, 10–15 hane (başta `+` kabul); boşluk/tire/parantez temizlenir |
| `Birth Date` | Doğum tarihi | `yyyy-MM-dd`, `dd.MM.yyyy` veya `dd/MM/yyyy`; 1900-01-01 ile bugün arası |
| `Created Date` | Kayıt tarihi | Aynı biçimler; gelecek olamaz ve doğum tarihinden önce olamaz |

Tek bir satırdaki tüm hatalar toplanır ve tek hata kaydında listelenir.

---

## Hızlı başlangıç (Docker Compose)

Gereksinim: Docker Desktop.

```powershell
docker compose up --build
```

- Arayüz: http://localhost:8081
- API dokümantasyonu (Swagger): http://localhost:8080/swagger
- Sağlık kontrolü: http://localhost:8080/api/health

Veritabanı şeması API başladığında otomatik olarak uygulanır (`backend/src/CustomerImport.Infrastructure/Persistence/Migrations`).

### Örnek veri

Repo ile birlikte 10.000 satırlık örnek dosya gelir: `samples/customers-10000.csv` (9.600 geçerli, 250 hatalı, 150 mükerrer satır içerir).

Yeniden üretmek veya 1 milyon satırlık dosya oluşturmak için (Node.js 18+):

```powershell
node tools/generate-sample-csv.mjs
```

```powershell
node tools/generate-sample-csv.mjs --rows 1000000 --out samples/customers-1m.csv
```

---

## Yerel geliştirme

Veritabanını Docker ile başlatın, sonra backend ve frontend'i ayrı ayrı çalıştırın.

```powershell
docker compose up -d postgres
```

Backend (.NET 8 SDK gerekir). Vite geliştirme sunucusu `/api` isteklerini `http://localhost:8080` adresine yönlendirir:

```powershell
dotnet run --project backend/src/CustomerImport.Api --urls http://localhost:8080
```

Frontend (Node.js 18+):

```powershell
cd frontend
npm install
npm run dev
```

Arayüz: http://localhost:5173

---

## Testler

Backend birim ve entegrasyon testleri (entegrasyon testleri Testcontainers ile geçici bir PostgreSQL konteyneri açar; Docker'ın çalışıyor olması gerekir):

```powershell
dotnet test backend/CustomerImport.sln
```

Frontend birim testleri:

```powershell
cd frontend
npm test
```

| Proje | Kapsam |
| --- | --- |
| `CustomerImport.UnitTests` | CSV ayrıştırıcı (tırnak, çok satırlı alan, CRLF, ayırıcı), başlık eşleme, T.C. kimlik algoritması, doğrulama kuralları, durum geçişleri, checkpoint ile devam, dışa aktarım kaçışı |
| `CustomerImport.IntegrationTests` | Gerçek PostgreSQL ile uçtan uca yükleme, işlem tamamlanması, mükerrer tespiti, hata listesi ve CSV dışa aktarımı, 400/404 yanıtları |
| Frontend (`vitest`) | Biçimlendirme yardımcıları ve durum mantığı |

---

## Yapılandırma

`backend/src/CustomerImport.Api/appsettings.json` içindeki `Import` bölümü:

| Anahtar | Varsayılan | Açıklama |
| --- | --- | --- |
| `Import:MaxFileSizeBytes` | 209715200 (200 MB) | Tek dosyanın en büyük boyutu |
| `Import:BatchSize` | 1000 | Tek transaction'da yazılan satır sayısı |
| `Import:MaxConcurrentJobs` | 3 | Aynı anda işlenen dosya sayısı |
| `Import:StoragePath` | `data/uploads` | Yüklenen dosyaların klasörü |
| `ConnectionStrings:Default` | localhost PostgreSQL | Veritabanı bağlantısı (Docker'da `ConnectionStrings__Default` ile geçersiz kılınır) |

---

## Proje yapısı

```
backend/
  CustomerImport.sln
  Dockerfile
  src/
    CustomerImport.Domain/          Varlıklar, durum kuralları, doğrulayıcılar (bağımlılıksız)
    CustomerImport.Application/     Servisler, işleyici (iş akışı), arayüzler, DTO'lar
    CustomerImport.Infrastructure/  PostgreSQL erişimi, CSV okuyucu, dosya deposu, arka plan işçisi
    CustomerImport.Api/             Controller'lar, hata yönetimi, başlangıç
  tests/
    CustomerImport.UnitTests/
    CustomerImport.IntegrationTests/
frontend/
  Dockerfile, nginx.conf
  src/
    api/          HTTP istemcisi ve tipler
    components/   Yeniden kullanılabilir arayüz bileşenleri
    hooks/        İş durumu izleme (polling)
    pages/        İçe aktarma listesi ve detay ekranı
    styles/       Tasarım belirteçleri ve stiller
tools/
  generate-sample-csv.mjs
samples/
  customers-10000.csv
docker-compose.yml
```

---

## Bilinen sınırlamalar

- **Kimlik doğrulama yok.** Uç noktalar herkese açıktır. Üretimde API arkasına kimlik doğrulama/yetkilendirme (ör. OIDC) eklenmelidir.
- **Tek örnek kuyruğu.** İş kuyruğu bellek içindedir. Birden fazla API örneği çalıştırılacaksa kuyruk bir mesaj aracına (RabbitMQ, Azure Service Bus) taşınmalı veya veritabanı tabanlı kilitleme kullanılmalıdır. Kalıcı durum zaten veritabanındadır; açılışta kurtarma mevcuttur.
- **Dosya deposu yerel disktir.** Birden fazla örnek için paylaşımlı depolama (S3, Azure Blob) ile değiştirilmelidir.
- **Mükerrer kuralı.** Müşteri numarası, T.C. kimlik no ve e-posta veritabanında benzersiz tutulur. Aynı e-postayı paylaşan farklı kişiler kabul edilmez; gerekirse kısıt gevşetilebilir.

---

## Doğrulama notu

Aşağıdaki kontroller .NET SDK 8.0.428, Node 22 ve Docker 28.5 ile çalıştırıldı ve geçti:

- `dotnet build backend/CustomerImport.sln`: 0 uyarı, 0 hata.
- `dotnet test backend/CustomerImport.sln`: 48 birim testi ve 8 entegrasyon testi (Testcontainers ile gerçek PostgreSQL 16) başarılı.
- Frontend: `tsc --noEmit`, `vitest` (5 test) ve `vite build` başarılı.
- `docker compose up --build`: üç servis ayağa kalktı. `samples/customers-10000.csv` arayüzün nginx proxy'si üzerinden yüklendi; iş yaklaşık 1 saniyede `PartiallyCompleted` durumuyla bitti: 9.600 başarılı, 250 hatalı, 150 mükerrer. Hata listesi ve CSV dışa aktarımı (başlık + 400 satır) doğru döndü.

1 milyon satırlık performans testi çalıştırılmadı; `node tools/generate-sample-csv.mjs --rows 1000000 --out samples/customers-1m.csv` ile dosya üretilip denenebilir.
