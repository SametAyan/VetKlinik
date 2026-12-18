# 🐾 Pati Dostu — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci numarası** | B221210402 |
| **Adı Soyadı** | Samet AYAN |
| **Bölüm** | Bilgisayar Mühendisliği |
| **Ders grubu** | 1. Öğretim A Grubu |
| **GitHub** | https://github.com/SametAyan/VetKlinik |

Web Programlama dersi (2026-2027 Güz) dönem projesi. ASP.NET Core MVC (.NET 10) ile yazılmış; hayvan sahiplerinin online randevu aldığı, veteriner hekimlerin randevuları onaylayıp muayene notu girdiği, yöneticinin kliniği yönettiği bir web uygulaması. Uygulama aynı veriyi üç ayrı yüzden sunar:

- **Tarayıcıya HTML:** MVC sayfaları (Bootstrap 5)
- **Programlara JSON:** REST API (`/api/...`)
- **Yapay zekâ asistanlarına araçlar:** MCP sunucusu (`/mcp`)

---

## İçindekiler
1. [Özellikler](#1-özellikler)
2. [Kullanılan teknolojiler](#2-kullanılan-teknolojiler)
3. [Kurulum ve çalıştırma](#3-kurulum-ve-çalıştırma)
4. [Mimari: servis katmanı](#4-mimari-servis-katmanı)
5. [Veritabanı modeli (ER diyagramı)](#5-veritabanı-modeli-er-diyagramı)
6. [Roller ve yetkilendirme](#6-roller-ve-yetkilendirme)
7. [Randevu ve çakışma kuralları](#7-randevu-ve-çakışma-kuralları)
8. [REST API](#8-rest-api)
9. [MCP sunucusu](#9-mcp-sunucusu)
10. [Birim testleri](#10-birim-testleri)
11. [Güvenlik, loglama ve işletim](#11-güvenlik-loglama-ve-işletim)
12. [Ekran görüntüleri](#12-ekran-görüntüleri)

---

## 1. Özellikler

| Ödev maddesi | Projede |
|---|---|
| Klinik tanımları | Tek klinik. Haftalık çalışma saatleri (Admin düzenler). Hizmetlerin süresi ve ücreti tanımlıdır |
| Veteriner hekim yönetimi | Hekim CRUD; uzmanlık alanları ve verebildiği hizmetler (çoka-çok); haftalık müsaitlik aralıkları (Admin ya da hekimin kendisi düzenler); hekime giriş hesabı açma; **haftalık hekim takvimi** |
| Hayvan sahibi ve evcil hayvan | Üyelik; bir üyenin birden çok hayvanı olabilir (tür, ırk, doğum tarihi, kilo, **isteğe bağlı fotoğraf**). **Kilo takibi**: ölçüm geçmişi ve grafiği. Profil düzenleme ve parola değiştirme |
| Aşı kayıtları | Aşı adı, yapıldığı tarih, sonraki doz. Takvim üç gruba ayrılır: geçmiş, yaklaşan ve geciken. Üyenin ana sayfasında **30 günlük aşı hatırlatma paneli** |
| Muayene notu | Hekim, onaylanmış ve saati gelmiş randevuya not yazar; randevu “Tamamlandı” olur |
| Randevu sistemi | Hayvan, hizmet, tarih ve hekim/saat seçilir. Saatler REST API'den canlı yüklenir. Randevu **.ics dosyası olarak takvime eklenebilir** (telefon, Outlook, Google Takvim) |
| Çakışma uyarısı | Hekim müsaitliği, klinik saatleri, diğer randevular ve **hizmet süresi** hesaba katılır. Uygun değilse kullanıcıya **nedeni** söylenir |
| Onay mekanizması | Randevu “Bekliyor” olarak oluşur; Admin ya da ilgili veteriner onaylar veya (nedeniyle) reddeder |
| REST API + LINQ | Hekimleri listeleme ve süzme, uygun saatler, aşı geçmişi ve yaklaşan aşılar, hizmet başına randevu ve ciro raporu. Hepsi DTO döndürür ve doğru durum kodlarını kullanır |
| MCP | 9 araç (2'si veri yazar). Uç yetkiyle korunur; araçlar yalnızca çağıranın verisini döndürür |
| CRUD | Hizmet, Veteriner (+ müsaitlik), Uzmanlık, Evcil Hayvan, Aşı Kaydı, Randevu, Çalışma saatleri |
| Doğrulama | DataAnnotation ve `IValidatableObject` ile **sunucuda**; aynı kurallar `data-val-*` ile **istemcide** (jQuery Validation, Türkçe sayı biçimi) |
| Admin paneli | Özet sayılar, onay bekleyenler, yaklaşan aşılar; kullanıcı yönetimi (yönetici yetkisi verme/alma, hesap kilitleme); **Chart.js grafikli raporlar** (aylık randevu ve ciro, durum dağılımı, hizmet ve hekim bazında); raporu **CSV olarak indirme** (Excel) |
| Rol bazlı yetki | `Admin`, `Veteriner`, `Uye` |
| IDOR koruması | Adres çubuğunda Id değiştiren üye başkasının hayvanını veya randevusunu göremez: **404** |
| Birim testleri | xUnit, 22 test (25 durum): çakışma kuralları, uygun saatler, IDOR, onay yetkisi, aşı takvimi, kilo takibi |
| Güvenlik ve işletim | Giriş denemesi sınırı (rate limiting, 429), yapısal loglama, `/saglik` sağlık kontrolü ucu |

## 2. Kullanılan teknolojiler

- ASP.NET Core MVC, **.NET 10 (LTS)**, C#
- **Entity Framework Core 10** (Code First, Migration, LINQ), **SQLite**
- **ASP.NET Core Identity** (cookie ile MVC, bearer token ile API ve MCP)
- **ModelContextProtocol.AspNetCore 2.4.1** (MCP C# SDK)
- Bootstrap 5.3, HTML5, CSS3, JavaScript, **jQuery** (`$.getJSON` ile REST API çağrıları, DOM kurma) + jQuery Validation
- **Chart.js 4** (rapor grafikleri)
- **xUnit** (birim testleri, bellekte SQLite)
- OpenAPI (`/openapi/v1.json`)

## 3. Kurulum ve çalıştırma

```bash
git clone https://github.com/SametAyan/VetKlinik.git
cd VetKlinik
dotnet tool install --global dotnet-ef --version 10.0.16   # bir kez
dotnet ef database update                                   # Migrations/ → vetklinik.db
dotnet run --launch-profile http                            # http://localhost:5080
```

Visual Studio'da: **Package Manager Console** → `Update-Database`, ardından **F5**.

Veritabanı dosyası (`vetklinik.db`) depoda yoktur (`.gitignore`). Migration'lar şemanın tarifidir; veritabanı her bilgisayarda bu tariften kurulur. İlk açılışta roller ve deneme hesapları oluşturulur (`Data/Tohum.cs`):

| Rol | E-posta | Parola |
|---|---|---|
| Admin | `b221210402@sakarya.edu.tr` | `sau` |
| Veteriner | `elif.yildiz@vetklinik.test` · `mehmet.kaya@vetklinik.test` · `zeynep.arslan@vetklinik.test` | `Demo2026` |
| Üye | `ayse@vetklinik.test` (Pamuk, Karabaş) · `can@vetklinik.test` (Maviş) | `Demo2026` |

> Deneme parolaları yalnızca `appsettings.Development.json`'dadır; Development dışında demo hesaplar oluşmaz. Depoda bağlantı dizesi parolası veya API anahtarı yoktur: SQLite bağlantı dizesi yalnızca bir dosya adıdır.

## 4. Mimari: servis katmanı

```
               ┌─────────────────────┐
 Tarayıcı ───► │ MVC Controller'ları │──┐
               └─────────────────────┘  │      ┌──────────────────────────┐      ┌───────────────┐
               ┌─────────────────────┐  ├────► │  SERVİS KATMANI          │ ───► │ VetKlinik     │
 Program  ───► │ API Controller'ları │──┤      │  RandevuServisi          │      │ Context       │ ─► SQLite
               └─────────────────────┘  │      │  HayvanServisi           │      │ (EF Core)     │
               ┌─────────────────────┐  │      │  RaporServisi            │      └───────────────┘
 Yapay zekâ ─► │ MCP araçları        │──┘      └──────────────────────────┘
               └─────────────────────┘
```

İş kuralları **tek yerde** yazılıdır. “Bu saat uygun mu?” sorusunun cevabı yalnızca `RandevuServisi.CakismaNedeniAsync`'tedir. Bu metodu üç yer kullanır: `/Randevu/Al` formu, `POST /api/randevular` ve MCP'deki `randevu_olustur` aracı. Yetki süzgeci de tek yerdedir: `RandevuServisi.Erisilebilir(...)` ve `HayvanServisi.Erisilebilir(...)`.

| Klasör | İçerik |
|---|---|
| `Models/` | Entity'ler: `Kullanici`, `Hizmet`, `Veteriner`, `Uzmanlik`, `Musaitlik`, `CalismaSaati`, `EvcilHayvan`, `AsiKaydi`, `Randevu` |
| `Data/` | `VetKlinikContext` (Fluent API + seed), `Tohum` (roller, hesaplar, demo veriler) |
| `Services/` | İş kuralları ve yetki süzgeçleri |
| `Controllers/` | MVC controller'ları |
| `Controllers/Api/` | REST API controller'ları |
| `Mcp/` | MCP araçları |
| `Dtos/` | API ve MCP'nin dışa verdiği şekiller |
| `ViewModels/` | Form modelleri ve doğrulama kuralları |
| `Istemci/` | Ayrı konsol projesi: API ve MCP istemcisi |
| `Tests/` | Ayrı xUnit projesi: servis katmanının birim testleri |
| `VetKlinik.http` | API'yi Visual Studio'dan denemek için istekler |

## 5. Veritabanı modeli (ER diyagramı)

```mermaid
erDiagram
    AspNetUsers ||--o{ EvcilHayvan : "sahibi (SahipId)"
    AspNetUsers |o--o| Veteriner : "giriş hesabı (KullaniciId)"
    AspNetUsers }o--o{ AspNetRoles : "AspNetUserRoles"
    Veteriner }o--o{ Uzmanlik : "UzmanlikVeteriner"
    Veteriner }o--o{ Hizmet : "HizmetVeteriner"
    Veteriner ||--o{ Musaitlik : "haftalık aralıklar"
    Veteriner ||--o{ Randevu : "Restrict"
    Hizmet ||--o{ Randevu : "Restrict"
    EvcilHayvan ||--o{ Randevu : "Cascade"
    EvcilHayvan ||--o{ AsiKaydi : "Cascade"
    EvcilHayvan ||--o{ KiloOlcumu : "Cascade"

    AspNetUsers {
        string Id PK
        string Email
        string PasswordHash
        string AdSoyad
    }
    Veteriner {
        int Id PK
        string AdSoyad
        string Unvan
        string Telefon
        string KullaniciId FK "null olabilir"
    }
    Uzmanlik {
        int Id PK
        string Ad UK
    }
    Hizmet {
        int Id PK
        string Ad UK
        int SureDakika
        decimal Ucret
    }
    Musaitlik {
        int Id PK
        int VeterinerId FK
        int Gun "DayOfWeek"
        time Baslangic
        time Bitis
    }
    CalismaSaati {
        int Id PK
        int Gun "DayOfWeek"
        bool Kapali
        time Acilis
        time Kapanis
    }
    EvcilHayvan {
        int Id PK
        string Ad
        string Tur
        string Irk
        date DogumTarihi
        decimal Kilo
        string FotografYolu
        string SahipId FK
    }
    AsiKaydi {
        int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapildigiTarih
        date SonrakiDozTarihi "null olabilir"
    }
    KiloOlcumu {
        int Id PK
        int EvcilHayvanId FK
        date Tarih
        decimal Kilo
        string Not
    }
    Randevu {
        int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        int SureDakika "kopya"
        decimal Ucret "kopya"
        string Durum "Bekliyor/Onaylandi/..."
        string MuayeneNotu
        string RedNedeni
    }
```

**Tasarım kararları**
- **Bire-çok:** Üye → Evcil hayvan, Hayvan → Aşı kaydı, Hayvan → Kilo ölçümü, Hayvan / Hekim / Hizmet → Randevu, Hekim → Müsaitlik.
- **Bilinçli kopya:** `EvcilHayvan.Kilo` her zaman en yeni ölçümü tutar. Listelerde her hayvan için alt sorgu atmamak için yapıldı; ölçüm eklenince veya silinince güncellenir.
- **Çoka-çok:** Hekim ↔ Uzmanlık, Hekim ↔ Hizmet. Ara tabloları EF Core kurar.
- **Silme davranışı:** Randevusu olan hekim ve hizmet silinemez (`Restrict`). Cascade olsaydı bir hizmeti silmek geçmiş randevuları ve ciro raporunu da silerdi. Hayvan silinince aşı kayıtları ve randevuları da silinir (`Cascade`). Hekimin hesabı silinince hekim kaydı kalır (`SetNull`).
- **Ücret ve süre randevuya kopyalanır:** Hizmetin fiyatı sonradan değişse de geçmiş randevuların ücreti ve ciro raporu değişmez.
- **`Durum` metin olarak saklanır** (`HasConversion<string>()`). Veritabanında `0` yerine `Bekliyor` okunur.
- **Index'ler:** `Randevu(VeterinerId, Baslangic)` çakışma sorgusu için kullanılır. `Hizmet.Ad` ve `Uzmanlik.Ad` tekildir (UNIQUE).

Migration'lar: `Migrations/` klasöründe (`dotnet ef migrations add Ilk` ile üretildi).

## 6. Roller ve yetkilendirme

| | Admin | Veteriner | Üye |
|---|:-:|:-:|:-:|
| Hizmet, hekim, uzmanlık, çalışma saatleri CRUD | ✓ | | |
| Hekim müsaitlik saatleri | hepsi | yalnızca kendisininki | |
| Haftalık hekim takvimi | hekim seçerek | yalnızca kendisininki | |
| Evcil hayvan ekle / düzenle / sil | düzenle, sil | | yalnızca kendi |
| Hayvanı ve aşı takvimini görme | hepsi | kendisine randevu alınmış | yalnızca kendi |
| Aşı kaydı CRUD | ✓ | kendi hastaları | kendi hayvanları |
| Randevu al | ✓ | | kendi hayvanına |
| Randevu onayla / reddet | hepsi | yalnızca kendi randevuları | |
| Muayene notu | ✓ | kendi randevuları | (okur) |
| Randevu iptal | ✓ | | kendi randevuları |
| Randevu düzenle / sil, raporlar ve grafikler | ✓ | | |
| Kullanıcıya yönetici yetkisi verme, hesap kilitleme | ✓ (kendisi hariç) | | |

Yetki üç katmanda sorulur:
1. **Action:** `[Authorize]` ve `[Authorize(Roles = "Admin")]`. Giriş yoksa `/Hesap/Giris`'e, rol yetmiyorsa `/Hesap/Yasak`'a yönlendirilir.
2. **Sorgu:** Her kullanıcı verisi sorgusu sahibe göre süzülür. Örnek: `Where(h => h.SahipId == kullaniciId)`. Kullanıcı Id'si formdan ya da URL'den değil, şifreli cookie'deki veya token'daki claim'den okunur.
3. **404, 403 değil:** Başkasının kaydı “yok” sayılır. 403 dönmek, o Id'nin var olduğunu söylerdi.

**IDOR denemesi:** `ayse@vetklinik.test` ile giriş yapın ve `/Hayvan/Detay/3` adresini açın (Maviş, `can@`'in hayvanı) → **404**. Aynısı `/Randevu/Detay/{id}`, `/Asi/Duzenle/{id}`, `GET /api/hayvanlar/3/asilar` ve MCP `asi_takvimi("Maviş")` için de geçerlidir.

Diğer güvenlik önlemleri:
- Tüm POST formlarında `[ValidateAntiForgeryToken]` kullanılır. Silme ve çıkış POST ile yapılır.
- `Url.IsLocalUrl` ile open redirect engellenir.
- 5 yanlış girişte hesap kilitlenir.
- Fotoğraf yüklemede uzantı beyaz listesi ve 2 MB sınırı vardır; dosya adı Guid ile verilir.
- JavaScript ile DOM `textContent` kullanılarak kurulur (XSS'e kapalı).

## 7. Randevu ve çakışma kuralları

`RandevuServisi.CakismaNedeniAsync` kuralları sırayla denetler. Bozulan ilk kural kullanıcıya **nedeniyle** söylenir:

1. Geçmiş bir saate randevu alınamaz. Randevu 15 dakikanın katında başlar, en fazla 90 gün sonrasına alınabilir.
2. Hekim seçilen hizmeti veriyor olmalıdır. Örnek: *“Zeynep Arslan "Kısırlaştırma" hizmetini vermiyor.”*
3. Klinik o gün açık olmalı ve randevu çalışma saatleri içinde kalmalıdır.
4. **[başlangıç, başlangıç + hizmet süresi)** aralığı, hekimin müsaitlik aralıklarından birine sığmalıdır. Örnek: 11:30'da başlayan 60 dakikalık diş temizliği, 12:00'de biten aralığa sığmaz.
5. Hekimin bu aralıkla kesişen aktif bir randevusu olmamalıdır. Örnek: *“Elif Yıldız hekiminin 10:00–10:30 arasında başka bir randevusu var.”*
6. Aynı hayvanın bu aralıkla kesişen başka bir randevusu olmamalıdır.

Reddedilen ve iptal edilen randevular saati meşgul etmez. `GET /api/musaitlik` aynı kurallarla boş saatleri üretir; randevu formu saatleri buradan yükler. Sunucu POST'ta kuralları yeniden denetler, çünkü tarayıcının gösterdiği liste bir kolaylıktır, güvence değildir.

## 8. REST API

Belge: `/openapi/v1.json` (Development). Denemek için: `VetKlinik.http` veya `Istemci/` konsol projesi.

| Metot | Adres | Yetki | Açıklama | Kodlar |
|---|---|---|---|---|
| POST | `/api/hesap/login` | — | E-posta ve parola ile token alır (dakikada 10 deneme) | 200, 401, 429 |
| GET | `/api/hizmetler` | — | Hizmetler | 200 |
| GET | `/api/hizmetler/{id}` | — | Tek hizmet | 200, 404 |
| GET | `/api/veterinerler?uzmanlikId=&hizmetId=` | — | **Tüm hekimler**, LINQ ile süzülebilir | 200 |
| GET | `/api/veterinerler/{id}` | — | Tek hekim | 200, 404 |
| GET | `/api/musaitlik?hizmetId=&tarih=` | — | **Belirli tarihte, seçilen hizmet için uygun hekimler ve saatler** | 200, 400, 404 |
| GET | `/api/hayvanlar` | token / cookie | Benim hayvanlarım | 200, 401 |
| GET | `/api/hayvanlar/{id}/asilar` | token / cookie | **Aşı geçmişi, yaklaşan ve geciken aşılar** | 200, 401, 404 |
| GET | `/api/hayvanlar/{id}/kilolar` | token / cookie | Kilo geçmişi | 200, 401, 404 |
| GET | `/api/randevular?durum=` | token / cookie | Benim randevularım | 200, 401 |
| GET | `/api/randevular/{id}` | token / cookie | Tek randevu | 200, 401, 404 |
| POST | `/api/randevular` | **token** | Randevu oluştur (Bekliyor) | **201** + Location, 400, 401 |
| POST | `/api/randevular/{id}/iptal` | **token** | İptal | 204, 400, 401, 404 |
| GET | `/api/raporlar/hizmetler?baslangic=&bitis=` | Admin | **Hizmet türüne göre randevu sayısı ve ciro** | 200, 400, 401, 403 |
| GET | `/api/raporlar/aylik?yil=` | Admin | Aylara göre randevu ve ciro (`GroupBy(r => r.Baslangic.Month)`) | 200, 400, 401, 403 |
| GET | `/api/raporlar/durumlar` | Admin | Randevu durumlarının dağılımı | 200, 401, 403 |
| GET | `/api/raporlar/hekimler` | Admin | Hekim başına randevu ve ciro | 200, 401, 403 |

- API entity yerine **DTO** döndürür (`Dtos/Dtolar.cs`). Böylece döngü hatası oluşmaz ve `SahipId`, `PasswordHash` gibi alanlar dışarı sızmaz.
- Yazma uçları yalnızca **bearer token** kabul eder. Cookie kabul etseydi CSRF'e açık olurdu.
- Hatalar standart **ProblemDetails** (`application/problem+json`) biçimindedir.
- **API'nin sitedeki tüketicileri:** randevu formundaki saat listesi (`/api/musaitlik`) ve Admin rapor sayfasındaki tablo ve dört grafik (`/api/raporlar/*`). Bu sayfaların HTML'inde veri yoktur; jQuery `$.getJSON` ile JSON alır ve DOM'u `.text()` ile kurar (XSS'e kapalı).

**Örnek: uygun saatler**
```http
GET /api/musaitlik?hizmetId=4&tarih=2026-12-22
```
```json
{
  "hizmetId": 4, "hizmet": "Diş Temizliği", "sureDakika": 60, "ucret": 2000.0,
  "tarih": "2026-12-22",
  "hekimler": [
    { "veterinerId": 3, "adSoyad": "Zeynep Arslan",
      "saatler": ["09:00", "09:15", "09:30", "…", "16:00"] }
  ],
  "bilgi": null
}
```

**Örnek: randevu oluştur ve çakışma**
```http
POST /api/randevular
Authorization: Bearer CfDJ8…
Content-Type: application/json

{ "evcilHayvanId": 1, "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-12-23T10:00" }
```
```http
HTTP/1.1 201 Created
Location: http://localhost:5080/api/Randevular/9

{ "id": 9, "hayvan": "Pamuk", "hizmet": "Genel Muayene", "veteriner": "Elif Yıldız",
  "baslangic": "2026-12-23 10:00", "bitis": "2026-12-23 10:30", "sureDakika": 30,
  "ucret": 600.0, "durum": "Bekliyor", "muayeneNotu": null, "redNedeni": null }
```
Aynı istek ikinci kez gönderilirse:
```http
HTTP/1.1 400 Bad Request
Content-Type: application/problem+json

{ "title": "One or more validation errors occurred.", "status": 400,
  "errors": { "Baslangic": [ "Elif Yıldız hekiminin 10:00–10:30 arasında başka bir randevusu var. Uygun saatler listesinden seçin." ] } }
```

**Örnek: ciro raporu (LINQ GroupBy, veritabanında)**
```http
GET /api/raporlar/hizmetler?baslangic=2026-01-01&bitis=2026-12-31
```
```json
{ "baslangic": "2026-01-01", "bitis": "2026-12-31", "toplamRandevu": 8, "toplamCiro": 2550.0,
  "satirlar": [
    { "hizmetId": 6, "hizmet": "Dermatolojik Muayene", "randevuSayisi": 1, "tamamlananSayisi": 1, "ciro": 900.0 },
    { "hizmetId": 1, "hizmet": "Genel Muayene", "randevuSayisi": 4, "tamamlananSayisi": 2, "ciro": 1200.0 },
    { "hizmetId": 2, "hizmet": "Aşı Uygulaması", "randevuSayisi": 1, "tamamlananSayisi": 1, "ciro": 450.0 } ] }
```

![REST API: 201 Created, aynı saatte tekrar → 400, iptal → 204](docs/ekran/api-http.png)

*Gerçek istekler: giriş → randevu oluştur (201) → aynı saat tekrar (400, çakışma nedeni) → iptal (204).*

## 9. MCP sunucusu

Uç: `POST /mcp` (Streamable HTTP, durumsuz). Kurulum `Program.cs`'tedir: `AddMcpServer().WithHttpTransport().WithToolsFromAssembly()` ve `MapMcp("/mcp").RequireAuthorization(...)`. Araçlar: `Mcp/KlinikAraclari.cs`.

| Araç | Tür | Açıklama |
|---|---|---|
| `hizmetleri_listele()` | okur | Hizmetler, süre ve ücret |
| `uygun_saatler(hizmetId, tarih)` | okur | O gün boş olan hekimler ve saatler |
| `hayvanlarim()` | okur | Kullanıcının evcil hayvanları |
| `asi_takvimi(hayvanAdi)` | okur | Geçmiş, yaklaşan ve geciken aşılar. *“Pamuk'un bir sonraki aşısı ne zaman?”* |
| `yaklasan_asilar(gun = 30)` | okur | Kullanıcının bütün hayvanlarında geciken ve yaklaşan dozlar |
| `kilo_gecmisi(hayvanAdi)` | okur | Kilo ölçümleri. *“Karabaş kilo verdi mi?”* |
| `randevularim()` | okur | Kullanıcının randevuları |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat, not?)` | **yazar** | “Bekliyor” durumunda randevu oluşturur; çakışma varsa **nedenini** açıklar |
| `randevu_iptal(randevuId)` | **yazar** | Randevuyu iptal eder |

- **Aynı servis katmanı:** `randevu_olustur`, MVC formunun ve `POST /api/randevular` ucunun çağırdığı `RandevuServisi.OlusturAsync`'i çağırır.
- **Yetki:** `/mcp` bearer token ister; token'sız istek **401** alır.
- **Kullanıcıya özel veri:** Araçlar kimliği token'dan kurulan `User`'dan okur, asistanın gönderdiği bir parametreden değil. Ayşe'nin token'ıyla `asi_takvimi("Maviş")` boş liste döner.

**MCP Inspector ile deneme**
1. Uygulamayı çalıştırın. Token alın: `VetKlinik.http` → “Giriş” isteği → `accessToken`.
2. `npx @modelcontextprotocol/inspector` (Node.js gerekir).
3. Transport: **Streamable HTTP**, URL: `http://localhost:5080/mcp`. Authentication bölümünde header adı `Authorization`, değeri `Bearer <accessToken>`.
4. **Connect** → **List Tools** → `asi_takvimi`'ni seçin → `hayvanAdi = Pamuk` → **Run Tool**.

**Konsol istemcisi ile deneme:** `Istemci/` projesi giriş yapar, API'yi çağırır, sonra MCP'ye bağlanıp `tools/list` ve `asi_takvimi` çağrılarını yapar:
```
10. MCP — /mcp (token'la). Araçları keşfet, sonra çağır
  araç: hizmetleri_listele
  araç: uygun_saatler
  araç: hayvanlarim
  araç: asi_takvimi
  araç: yaklasan_asilar
  araç: kilo_gecmisi
  araç: randevularim
  araç: randevu_olustur
  araç: randevu_iptal
  asi_takvimi("pamuk") → { "hayvanAdi": "Pamuk", "yaklasan": [ { "asiAdi": "Karma Aşı", … } ] … }
  asi_takvimi("Maviş") → []   (başkasının hayvanı: boş)
```

![MCP: token olmadan 401, tools/list 9 araç, asi_takvimi çağrısı](docs/ekran/mcp.png)

*`/mcp` ucuna tarayıcıdan gönderilen gerçek JSON-RPC çağrıları: token yoksa 401; `tools/list` 9 araç; `asi_takvimi("Pamuk")` takvimi döndürür, başka üyenin hayvanı `Maviş` için boş liste.*

## 10. Birim testleri

`Tests/` klasöründe ayrı bir xUnit projesi var. Testler gerçek veritabanı yerine **bellekte bir SQLite veritabanı** kullanır (`TestVeritabani.cs`). Her test seed verili temiz bir veritabanıyla başlar, bitince veritabanı silinir. EF Core'un InMemory provider'ı yerine SQLite seçildi: InMemory SQL'e çevrilemeyen sorguları ve foreign key kısıtlarını yakalamaz.

```bash
dotnet test
```

| Test | Doğruladığı kural |
|---|---|
| `Kesisir_UcUcaDegenAraliklar_CakismaSayilmaz` | 10:00–10:30 ile 10:30–11:00 çakışmaz |
| `UygunSaatler_HizmetSuresiMusaitlikAraligininSonunaSigmali` | 11:45'te başlayan 30 dk'lık randevu 12:00'de biten aralığa sığmaz |
| `UygunSaatler_DoluSaatVeKesisenSaatlerListedeCikmaz` | 10:00 doluysa 09:45 ve 10:15 de listede yok, 09:30 ve 10:30 var |
| `Olustur_HekiminDoluSaati_ReddedilirVeNedeniSoylenir` | Çakışan randevu reddedilir, mesajda saat yazar |
| `Olustur_HekimBuHizmetiVermiyor_Reddedilir` | Hekim–hizmet ilişkisi denetlenir |
| `Olustur_HizmetSuresiMusaitligeSigmiyor_Reddedilir` | 60 dk'lık hizmet 16:30'da başlayıp 17:00'de biten aralığa sığmaz |
| `Olustur_KlinikKapaliGun_Reddedilir`, `Olustur_GecmisSaat_Reddedilir` | Takvim kuralları |
| `Olustur_UygunSaat_BekliyorDurumundaOlusurVeUcretKopyalanir` | Durum “Bekliyor”; hizmetin fiyatı değişse de randevu ücreti değişmez |
| `Olustur_BaskasininHayvani_BulunamadiDoner` | **IDOR:** başkasının hayvanına randevu alınamaz |
| `Erisilebilir_UyeYalnizcaKendiRandevulariniGorur` | **IDOR:** üye yalnızca kendi randevularını görür, Admin hepsini |
| `Onayla_YalnizcaIlgiliVeterinerOnaylayabilir` | Başka hekim ve üye onaylayamaz |
| `Reddet_ReddedilenRandevuSaatiYenidenBosalir`, `Reddet_NedenYazilmadan_Reddedilemez` | Onay mekanizması |
| `MuayeneNotu_SaatiGelmemisRandevuya_Yazilamaz` | Muayene notu kuralı |
| `Takvim_HerAsininYalnizcaEnSonKaydinaBakar` | Yenilenmiş aşının eski kaydı “gecikmiş” sayılmaz |
| `AsiDurumu_KalanGuneGoreMetin` (4 durum) | “5 gün kaldı”, “3 gün gecikti”, “Bugün”, “Tek doz” |
| `AsiTakvimiAdIle_TurkceHarfDuyarsizVeYalnizcaKendiHayvani` | MCP `asi_takvimi`: “inci” → “İnci”; başkasının hayvanı boş |
| `Erisilebilir_VeterinerYalnizcaKendisineRandevuAlinmisHayvanlariGorur` | Hekimin hasta listesi |
| `SonKiloyuGuncelle_EnYeniTarihliOlcumuAlir` | Sonradan girilen eski tarihli ölçüm “son kilo” olmaz |
| `KiloGecmisi_BaskasininHayvani_NullDoner` | **IDOR:** başkasının hayvanının kilo geçmişi görünmez |

![dotnet test: 25 başarılı, 0 başarısız](docs/ekran/testler.png)

## 11. Güvenlik, loglama ve işletim

| Konu | Uygulama |
|---|---|
| Kaba kuvvet saldırısı | **Rate limiting:** aynı IP'den dakikada en fazla 10 giriş/kayıt isteği (`/Hesap/Giris`, `/Hesap/Kayit`, `/api/hesap/login`), fazlası **429**. Bu sınır **hesap kilidiyle** (5 yanlış denemede 5 dakika) birlikte çalışır: kilit tek hesabı, sınır bütün hesapları korur |
| Hesap yönetimi | Parola değiştirme (`ChangePasswordAsync`; diğer oturumlar düşer); Admin hesap kilitler, yönetici yetkisi verir veya alır. SecurityStamp sayesinde açık oturumlar 1 dakika içinde düşer |
| Loglama | `ILogger` ile yapısal log: randevu oluşturma, çakışma nedeniyle reddetme, onay ve ret. `{Hekim}`, `{Neden}` gibi alanlar log sisteminde ayrı ayrı aranabilir |
| Hata yönetimi | Üretimde `UseExceptionHandler("/Home/Hata")`; 404 ve 429 için dostça sayfalar (`UseStatusCodePagesWithReExecute`). API ve MCP ham durum kodunu ve JSON'u görür |
| Sağlık kontrolü | `GET /saglik` → `Healthy`. Yük dengeleyici veya Docker uygulamanın ayakta olup olmadığını buradan anlar |
| Diğer | CSRF (`[ValidateAntiForgeryToken]`), open redirect (`Url.IsLocalUrl`), XSS (Razor `@` kodlaması, jQuery `.text()`, `JsonSerializer` kaçışı), dosya yükleme beyaz listesi |

## 12. Ekran görüntüleri

| | |
|---|---|
| Ana sayfa ![](docs/ekran/anasayfa.png) | Randevu al (saatler API'den) ![](docs/ekran/randevu-al.png) |
| Çakışma uyarısı ![](docs/ekran/cakisma.png) | Evcil hayvan ve aşı takvimi ![](docs/ekran/hayvan-detay.png) |
| Veteriner: kendi randevuları ![](docs/ekran/veteriner-randevular.png) | Admin paneli ![](docs/ekran/admin-panel.png) |
| Raporlar ve grafikler (jQuery + REST API + Chart.js) ![](docs/ekran/rapor.png) | IDOR denemesi → 404 ![](docs/ekran/idor-404.png) |
| Hekimin haftalık takvimi ![](docs/ekran/takvim.png) | Üye ana sayfası: aşı hatırlatmaları ![](docs/ekran/hatirlatma.png) |
| Kilo takibi grafiği ![](docs/ekran/kilo.png) | `dotnet test`: 25/25 başarılı ![](docs/ekran/testler.png) |
