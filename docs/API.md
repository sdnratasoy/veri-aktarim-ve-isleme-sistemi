# API dokümantasyonu

Taban adres: `http://localhost:8080` (Docker Compose) · Tüm yollar `/api` altındadır.
Etkileşimli dokümantasyon: `http://localhost:8080/swagger`.

Tüm tarihler ISO 8601 biçimindedir (UTC ofsetli). Sayfalama parametreleri `page` (1'den başlar) ve `pageSize` (1–100) alır.

---

## Özet

| Yöntem | Yol | Açıklama | Başarı kodu |
| --- | --- | --- | --- |
| `POST` | `/api/imports` | CSV dosyası yükler, işlemi kuyruğa alır | 202 |
| `GET` | `/api/imports` | İşlem geçmişini sayfalı listeler | 200 |
| `GET` | `/api/imports/{id}` | Tek bir işlemin durumunu döner | 200 |
| `GET` | `/api/imports/{id}/errors` | Hatalı ve mükerrer satırları sayfalı listeler | 200 |
| `GET` | `/api/imports/{id}/errors/export` | Hata raporunu CSV olarak indirir | 200 |
| `GET` | `/api/health` | Sağlık kontrolü | 200 |

---

## POST /api/imports

CSV dosyasını yükler. Dosya diske kaydedilir, başlık satırı doğrulanır ve iş arka planda işlenmek üzere kuyruğa alınır. Yanıt, işlem bitmeden döner.

**İstek:** `multipart/form-data`, alan adı `file`.

```powershell
curl.exe -F "file=@samples/customers-10000.csv" http://localhost:8080/api/imports
```

**Yanıt 202 Accepted**

```json
{
  "id": "3f6c1b2e-8a4d-4f7e-9c21-5b0e7d9a1c44",
  "fileName": "customers-10000.csv",
  "fileSizeBytes": 1184230,
  "status": "Pending",
  "uploadedAt": "2026-12-17T09:12:44.318+03:00",
  "startedAt": null,
  "finishedAt": null,
  "totalRecords": 0,
  "processedRecords": 0,
  "successfulRecords": 0,
  "errorRecords": 0,
  "duplicateRecords": 0,
  "progressPercent": 0,
  "failureReason": null
}
```

`Location` başlığı `GET /api/imports/{id}` adresini gösterir.

**Hata yanıtları**

| Kod | Neden |
| --- | --- |
| 400 | Uzantı `.csv` değil, dosya boş, boyut sınırı aşıldı (varsayılan 200 MB), başlık zorunlu kolon içermiyor |

---

## GET /api/imports

Yüklemeleri en yeniden eskiye listeler.

| Parametre | Varsayılan | Açıklama |
| --- | --- | --- |
| `page` | 1 | Sayfa numarası |
| `pageSize` | 20 | Sayfa boyutu (en fazla 100) |

**Yanıt 200 OK**

```json
{
  "items": [ { "id": "3f6c1b2e-...", "status": "PartiallyCompleted", "...": "..." } ],
  "page": 1,
  "pageSize": 20,
  "totalCount": 1,
  "totalPages": 1
}
```

---

## GET /api/imports/{id}

Bir işlemin durumunu ve sayaçlarını döner. Arayüz bu uç noktayı devam eden işler için periyodik olarak çağırır.

**Yanıt 200 OK**

```json
{
  "id": "3f6c1b2e-8a4d-4f7e-9c21-5b0e7d9a1c44",
  "fileName": "customers-10000.csv",
  "fileSizeBytes": 1184230,
  "status": "PartiallyCompleted",
  "uploadedAt": "2026-12-17T09:12:44.318+03:00",
  "startedAt": "2026-12-17T09:12:45.001+03:00",
  "finishedAt": "2026-12-17T09:12:51.774+03:00",
  "totalRecords": 10000,
  "processedRecords": 10000,
  "successfulRecords": 9600,
  "errorRecords": 250,
  "duplicateRecords": 150,
  "progressPercent": 100,
  "failureReason": null
}
```

### Alanlar

| Alan | Tür | Açıklama |
| --- | --- | --- |
| `status` | string | `Pending`, `Processing`, `Completed`, `PartiallyCompleted`, `Failed` |
| `totalRecords` | sayı | Dosyadaki veri satırı sayısı (başlık hariç) |
| `processedRecords` | sayı | Şimdiye kadar değerlendirilen satır |
| `successfulRecords` | sayı | Veritabanına yazılan müşteri sayısı |
| `errorRecords` | sayı | Doğrulama hatası olan satır |
| `duplicateRecords` | sayı | Mükerrer olduğu için yazılmayan satır |
| `progressPercent` | sayı | `processedRecords / totalRecords × 100` (0–100) |
| `failureReason` | string/null | `Failed` durumunda neden |

Kural: `processedRecords = successfulRecords + errorRecords + duplicateRecords`.

**Hata yanıtları:** 404 — işlem bulunamadı.

---

## GET /api/imports/{id}/errors

Aktarılamayan satırları satır numarasına göre sayfalı listeler.

| Parametre | Varsayılan | Açıklama |
| --- | --- | --- |
| `page` | 1 | Sayfa numarası |
| `pageSize` | 50 | Sayfa boyutu (en fazla 100) |

**Yanıt 200 OK**

```json
{
  "items": [
    {
      "id": 1,
      "rowNumber": 4,
      "errorType": "Validation",
      "fieldName": "National ID",
      "message": "National ID: Geçersiz T.C. kimlik numarası (11 haneli olmalı ve kontrol hanesi doğru olmalıdır).",
      "rawContent": "CUST-0000042,Ayşe,Yılmaz,12345678901,ayse@example.com,05321234567,1990-01-01,2020-01-01"
    },
    {
      "id": 2,
      "rowNumber": 5,
      "errorType": "Duplicate",
      "fieldName": null,
      "message": "Mükerrer kayıt: aynı T.C. kimlik no, e-posta veya müşteri numarası ile daha önce kayıt edilmiş.",
      "rawContent": "CUST-DUP-000001,Mehmet,Kaya,10000000146,copy1.mehmet@example.com,05001112233,1985-07-20,2019-02-11"
    }
  ],
  "page": 1,
  "pageSize": 50,
  "totalCount": 400,
  "totalPages": 8
}
```

| Alan | Açıklama |
| --- | --- |
| `rowNumber` | Dosyadaki satır numarası. Başlık 1'dir; ilk veri satırı 2'dir. |
| `errorType` | `Validation` (kural ihlali) veya `Duplicate` (mükerrer) |
| `fieldName` | Hatalı alan(lar); mükerrerlerde `null` |
| `message` | Okunabilir açıklama |
| `rawContent` | Satırın ham metni (en fazla 2000 karakter) |

**Hata yanıtları:** 404 — işlem bulunamadı.

---

## GET /api/imports/{id}/errors/export

Tüm hata kayıtlarını indirilebilir CSV olarak döner. Satırlar akış (stream) olarak yazılır, büyük raporlar bellek tüketmez.

**Yanıt 200 OK**

- `Content-Type: text/csv; charset=utf-8`
- `Content-Disposition: attachment; filename="hatalar-{id}.csv"`
- Dosya UTF-8 BOM ile başlar (Excel uyumu), ayırıcı `;` (Türkçe yerel ayarlarda Excel ile doğrudan açılır).

```csv
Satır No;Hata Türü;Alan;Açıklama;Ham Kayıt
4;Doğrulama;National ID;"National ID: Geçersiz T.C. kimlik numarası (11 haneli olmalı ve kontrol hanesi doğru olmalıdır)";CUST-0000042,Ayşe,Yılmaz,12345678901,ayse@example.com,05321234567,1990-01-01,2020-01-01
5;Mükerrer;;"Mükerrer kayıt: aynı T.C. kimlik no, e-posta veya müşteri numarası ile daha önce kayıt edilmiş.";CUST-DUP-000001,Mehmet,Kaya,10000000146,copy1.mehmet@example.com,05001112233,1985-07-20,2019-02-11
```

Hücreler `;`, `"`, satır sonu içeriyorsa tırnaklanır. `=`, `+`, `-`, `@` ile başlayan değerler formül olarak yorumlanmasın diye başına `'` eklenir.

**Hata yanıtları:** 404 — işlem bulunamadı.

---

## Hata biçimi (RFC 7807)

Tüm hatalar `application/problem+json` döner:

```json
{
  "status": 404,
  "title": "Kayıt bulunamadı",
  "detail": "İçe aktarma işlemi bulunamadı: 3f6c1b2e-8a4d-4f7e-9c21-5b0e7d9a1c44",
  "instance": "/api/imports/3f6c1b2e-8a4d-4f7e-9c21-5b0e7d9a1c44"
}
```

| Kod | Anlamı |
| --- | --- |
| 400 | Geçersiz istek (dosya kuralları, biçim) |
| 404 | Kaynak bulunamadı |
| 413 | Çok büyük istek gövdesi (sunucu sınırı; nginx için `client_max_body_size 250m`) |
| 500 | Beklenmeyen sunucu hatası (ayrıntılar yalnızca sunucu günlüğünde) |

---

## Sağlık kontrolü

`GET /api/health` → `200 OK` `{ "status": "ok", "utc": "2026-12-17T06:12:44Z" }`
