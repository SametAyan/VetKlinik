using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.Services;

/// <summary>
/// RANDEVU İŞ KURALLARI — tek doğruluk kaynağı.
///
/// MVC'deki RandevuController, API'deki RandevularController ve MCP'deki randevu_olustur aracı
/// aynı metotları çağırır. "Bu saat uygun mu?" sorusunun cevabı yalnızca burada yazılıdır;
/// kural değişirse (ör. 15 yerine 30 dakikalık aralıklar) tek dosya değişir.
///
/// Çakışma kuralları (sırayla denetlenir, ilk bozulan kural kullanıcıya NEDENİYLE söylenir):
///   1. Geçmiş saate randevu yok, başlangıç 15 dakikanın katı
///   2. Hekim bu hizmeti veriyor olmalı
///   3. Klinik o gün açık olmalı, randevu çalışma saatleri içinde kalmalı
///   4. Randevu [başlangıç, başlangıç + HİZMET SÜRESİ) hekimin bir müsaitlik aralığına sığmalı
///   5. Hekimin o aralıkla kesişen aktif bir randevusu olmamalı
///   6. Aynı hayvanın o aralıkla kesişen aktif bir randevusu olmamalı
/// </summary>
public class RandevuServisi
{
    public const int SlotDakika = 15;
    public const int EnUzakGun = 90;

    private static readonly CultureInfo Tr = new("tr-TR");
    private readonly VetKlinikContext _db;
    private readonly ILogger<RandevuServisi> _log;

    // ILogger DI'dan gelir (ASP.NET Core her sınıfa hazır verir). Testlerde verilmezse
    // NullLogger: log yazılmaz, kod aynı çalışır.
    public RandevuServisi(VetKlinikContext db, ILogger<RandevuServisi>? log = null)
    {
        _db = db;
        _log = log ?? NullLogger<RandevuServisi>.Instance;
    }

    // ---------------------------------------------------------------
    // YETKİ SÜZGECİ — IDOR'a karşı tek kapı (Hafta 12 bölüm 5.4)
    // Kullanıcıya ait bir randevuyu okuyan / değiştiren HER sorgu buradan başlar:
    //   Admin     → hepsi
    //   Veteriner → yalnızca kendisine alınmış randevular
    //   Üye       → yalnızca kendi hayvanlarının randevuları
    // /Randevu/Detay/5'te 5'i değiştiren üye başkasının randevusunu "bulamaz": 404.
    // ---------------------------------------------------------------
    public IQueryable<Randevu> Erisilebilir(Istekci i)
    {
        IQueryable<Randevu> sorgu = _db.Randevular;
        if (i.Admin)
            return sorgu;
        if (i.Veteriner)
            return sorgu.Where(r => r.Veteriner!.KullaniciId == i.KullaniciId);
        return sorgu.Where(r => r.EvcilHayvan!.SahipId == i.KullaniciId);
    }

    /// <summary>Erişilebilir randevuları DTO olarak (API ve MCP için). Select → yalnızca gereken sütunlar.</summary>
    public Task<List<RandevuDto>> ListeAsync(Istekci i, RandevuDurumu? durum = null)
    {
        var sorgu = Erisilebilir(i);
        if (durum is not null)
            sorgu = sorgu.Where(r => r.Durum == durum);
        return DtoyaCevir(sorgu.OrderByDescending(r => r.Baslangic)).ToListAsync();
    }

    public Task<RandevuDto?> DtoBulAsync(Istekci i, int id) =>
        DtoyaCevir(Erisilebilir(i).Where(r => r.Id == id)).FirstOrDefaultAsync();

    public static IQueryable<RandevuDto> DtoyaCevir(IQueryable<Randevu> sorgu) =>
        sorgu.Select(r => new RandevuDto(
            r.Id,
            r.EvcilHayvan!.Ad,
            r.Hizmet!.Ad,
            r.Veteriner!.AdSoyad,
            r.Baslangic.ToString("yyyy-MM-dd HH:mm"),
            r.Baslangic.AddMinutes(r.SureDakika).ToString("yyyy-MM-dd HH:mm"),
            r.SureDakika,
            r.Ucret,
            r.Durum.ToString(),
            r.MuayeneNotu,
            r.RedNedeni));

    // ---------------------------------------------------------------
    // UYGUN SAATLER: seçilen gün, seçilen hizmet için boş hekim + saatler
    // (API: GET /api/musaitlik · MCP: uygun_saatler · MVC: randevu formundaki saat listesi)
    // ---------------------------------------------------------------
    public async Task<IslemSonucu<UygunSaatlerDto>> UygunSaatlerAsync(int hizmetId, DateOnly tarih, int? veterinerId = null)
    {
        var hizmet = await _db.Hizmetler.FindAsync(hizmetId);
        if (hizmet is null)
            return IslemSonucu<UygunSaatlerDto>.Hatali("Hizmet bulunamadı.");

        var bugun = DateOnly.FromDateTime(DateTime.Now);
        if (tarih < bugun)
            return IslemSonucu<UygunSaatlerDto>.Hatali("Geçmiş bir tarih için randevu alınamaz.");
        if (tarih > bugun.AddDays(EnUzakGun))
            return IslemSonucu<UygunSaatlerDto>.Hatali($"En fazla {EnUzakGun} gün sonrasına randevu alınabilir.");

        UygunSaatlerDto Sonuc(List<UygunHekimDto> hekimler, string? bilgi) => new(
            hizmet.Id, hizmet.Ad, hizmet.SureDakika, hizmet.Ucret,
            tarih.ToString("yyyy-MM-dd"), hekimler, bilgi);

        var klinik = await _db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == tarih.DayOfWeek);
        if (klinik is null || klinik.Kapali)
            return IslemSonucu<UygunSaatlerDto>.Tamam(Sonuc([], $"Klinik {GunAdi(tarih.DayOfWeek)} günleri kapalı."));

        // Bu hizmeti veren hekimler ve O GÜNKÜ müsaitlik aralıkları — tek sorgu (Select içinde
        // koleksiyon navigation'ı: EF Core JOIN kurar, Include gerekmez — Hafta 11 bölüm 2.5).
        var gun = tarih.DayOfWeek;
        var hekimler = await _db.Veterinerler
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .OrderBy(v => v.AdSoyad)
            .Select(v => new
            {
                v.Id,
                v.AdSoyad,
                Araliklar = v.Musaitlikler
                    .Where(m => m.Gun == gun)
                    .Select(m => new { m.Baslangic, m.Bitis })
                    .ToList()
            })
            .ToListAsync();

        // O günün dolu randevuları — hepsi tek sorguda (döngü içinde sorgu = N+1, Hafta 11 bölüm 3.1).
        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);
        var hekimIdleri = hekimler.Select(h => h.Id).ToList();
        var dolular = await AktifRandevular()
            .Where(r => hekimIdleri.Contains(r.VeterinerId) && r.Baslangic >= gunBasi && r.Baslangic < gunSonu)
            .Select(r => new { r.VeterinerId, r.Baslangic, r.SureDakika })
            .ToListAsync();

        var simdi = DateTime.Now;
        var sonuc = new List<UygunHekimDto>();
        foreach (var hekim in hekimler)
        {
            var saatler = new List<string>();
            foreach (var aralik in hekim.Araliklar.OrderBy(a => a.Baslangic))
            {
                // Hekimin aralığını kliniğin çalışma saatleriyle kesiştir.
                var bas = tarih.ToDateTime(Enbuyuk(aralik.Baslangic, klinik.Acilis));
                var son = tarih.ToDateTime(Enkucuk(aralik.Bitis, klinik.Kapanis));

                // HİZMET SÜRESİ çakışma hesabına dahil: randevu aralığın sonuna kadar BİTMELİ.
                for (var t = bas; t.AddMinutes(hizmet.SureDakika) <= son; t = t.AddMinutes(SlotDakika))
                {
                    if (t <= simdi)
                        continue;
                    var bitis = t.AddMinutes(hizmet.SureDakika);
                    var cakisiyor = dolular.Any(d =>
                        d.VeterinerId == hekim.Id && Kesisir(t, bitis, d.Baslangic, d.Baslangic.AddMinutes(d.SureDakika)));
                    if (!cakisiyor)
                        saatler.Add(t.ToString("HH:mm"));
                }
            }
            if (saatler.Count > 0)
                sonuc.Add(new UygunHekimDto(hekim.Id, hekim.AdSoyad, saatler));
        }

        var bilgi = sonuc.Count == 0 ? "Bu tarih için uygun saat kalmadı. Başka bir gün deneyin." : null;
        return IslemSonucu<UygunSaatlerDto>.Tamam(Sonuc(sonuc, bilgi));
    }

    // ---------------------------------------------------------------
    // ÇAKIŞMA DENETİMİ: uygunsa null, değilse kullanıcıya gösterilecek NEDEN
    // ---------------------------------------------------------------
    public async Task<string?> CakismaNedeniAsync(
        int veterinerId, Hizmet hizmet, DateTime baslangic, int evcilHayvanId, int? haricRandevuId = null)
    {
        // 1. Zaman
        if (baslangic <= DateTime.Now)
            return "Geçmiş bir saate randevu alınamaz.";
        if (baslangic.Date > DateTime.Today.AddDays(EnUzakGun))
            return $"En fazla {EnUzakGun} gün sonrasına randevu alınabilir.";
        if (baslangic.Minute % SlotDakika != 0 || baslangic.Second != 0)
            return $"Randevular {SlotDakika} dakikalık aralıklarla başlar (ör. 09:00, 09:15, 09:30).";
        var bitis = baslangic.AddMinutes(hizmet.SureDakika);
        if (bitis.Date != baslangic.Date)
            return "Randevu aynı gün içinde bitmelidir.";

        // 2. Hekim bu hizmeti veriyor mu?
        var hekim = await _db.Veterinerler
            .Where(v => v.Id == veterinerId)
            .Select(v => new { v.AdSoyad, VeriyorMu = v.Hizmetler.Any(h => h.Id == hizmet.Id) })
            .FirstOrDefaultAsync();
        if (hekim is null)
            return "Veteriner bulunamadı.";
        if (!hekim.VeriyorMu)
            return $"{hekim.AdSoyad} \"{hizmet.Ad}\" hizmetini vermiyor.";

        // 3. Klinik açık mı?
        var gun = baslangic.DayOfWeek;
        var t1 = TimeOnly.FromDateTime(baslangic);
        var t2 = TimeOnly.FromDateTime(bitis);
        var klinik = await _db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == gun);
        if (klinik is null || klinik.Kapali)
            return $"Klinik {GunAdi(gun)} günleri kapalı.";
        if (t1 < klinik.Acilis || t2 > klinik.Kapanis)
            return $"Klinik {GunAdi(gun)} günleri {klinik.Acilis:HH\\:mm}–{klinik.Kapanis:HH\\:mm} arası açık. " +
                   $"Seçilen randevu {t1:HH\\:mm}–{t2:HH\\:mm} ({hizmet.SureDakika} dk).";

        // 4. Hekimin müsaitlik aralığına SÜRESİYLE BİRLİKTE sığıyor mu?
        var araliklar = await _db.Musaitlikler
            .Where(m => m.VeterinerId == veterinerId && m.Gun == gun)
            .OrderBy(m => m.Baslangic)
            .ToListAsync();
        if (araliklar.Count == 0)
            return $"{hekim.AdSoyad} {GunAdi(gun)} günleri çalışmıyor.";
        if (!araliklar.Any(m => m.Baslangic <= t1 && t2 <= m.Bitis))
            return $"Seçilen saat ({t1:HH\\:mm}–{t2:HH\\:mm}, {hizmet.SureDakika} dk) hekimin müsaitlik saatlerine sığmıyor. " +
                   $"{hekim.AdSoyad} {GunAdi(gun)}: {string.Join(", ", araliklar.Select(m => $"{m.Baslangic:HH\\:mm}–{m.Bitis:HH\\:mm}"))}.";

        // 5. Hekimin o gün kesişen bir randevusu var mı?
        var gunBasi = baslangic.Date;
        var gunSonu = gunBasi.AddDays(1);
        var hekimRandevulari = await AktifRandevular()
            .Where(r => r.VeterinerId == veterinerId && r.Baslangic >= gunBasi && r.Baslangic < gunSonu)
            .Where(r => haricRandevuId == null || r.Id != haricRandevuId)
            .Select(r => new { r.Baslangic, r.SureDakika })
            .ToListAsync();
        var hekimCakisan = hekimRandevulari
            .FirstOrDefault(r => Kesisir(baslangic, bitis, r.Baslangic, r.Baslangic.AddMinutes(r.SureDakika)));
        if (hekimCakisan is not null)
            return $"{hekim.AdSoyad} hekiminin {hekimCakisan.Baslangic:HH\\:mm}–{hekimCakisan.Baslangic.AddMinutes(hekimCakisan.SureDakika):HH\\:mm} " +
                   "arasında başka bir randevusu var. Uygun saatler listesinden seçin.";

        // 6. Aynı hayvanın kesişen bir randevusu var mı?
        var hayvanRandevulari = await AktifRandevular()
            .Where(r => r.EvcilHayvanId == evcilHayvanId && r.Baslangic >= gunBasi && r.Baslangic < gunSonu)
            .Where(r => haricRandevuId == null || r.Id != haricRandevuId)
            .Select(r => new { r.Baslangic, r.SureDakika, Hayvan = r.EvcilHayvan!.Ad })
            .ToListAsync();
        var hayvanCakisan = hayvanRandevulari
            .FirstOrDefault(r => Kesisir(baslangic, bitis, r.Baslangic, r.Baslangic.AddMinutes(r.SureDakika)));
        if (hayvanCakisan is not null)
            return $"{hayvanCakisan.Hayvan} için {hayvanCakisan.Baslangic:HH\\:mm} saatinde zaten bir randevu var.";

        return null;
    }

    // ---------------------------------------------------------------
    // OLUŞTUR — randevu her zaman "Bekliyor" doğar
    // ---------------------------------------------------------------
    public async Task<IslemSonucu<Randevu>> OlusturAsync(Istekci i, RandevuYazDto girdi)
    {
        if (i.Veteriner && !i.Admin)
            return IslemSonucu<Randevu>.Hatali("Randevuyu hayvan sahibi ya da yönetici oluşturur.");

        // Hayvan İSTEKÇİNİN mi? (Admin herkesin hayvanına randevu açabilir.)
        var hayvan = await _db.EvcilHayvanlar
            .FirstOrDefaultAsync(h => h.Id == girdi.EvcilHayvanId && (i.Admin || h.SahipId == i.KullaniciId));
        if (hayvan is null)
            return IslemSonucu<Randevu>.Hatali("Evcil hayvan bulunamadı.");

        var hizmet = await _db.Hizmetler.FindAsync(girdi.HizmetId);
        if (hizmet is null)
            return IslemSonucu<Randevu>.Hatali("Hizmet bulunamadı.");

        if (girdi.Baslangic is null)
            return IslemSonucu<Randevu>.Hatali("Randevu zamanı zorunludur.");

        var neden = await CakismaNedeniAsync(girdi.VeterinerId, hizmet, girdi.Baslangic.Value, hayvan.Id);
        if (neden is not null)
        {
            // Yapısal log: {Hekim} gibi adlandırılmış alanlar log sisteminde ayrı ayrı aranabilir.
            _log.LogInformation("Randevu reddedildi (çakışma): hekim {Hekim}, {Baslangic}, neden: {Neden}",
                girdi.VeterinerId, girdi.Baslangic, neden);
            return IslemSonucu<Randevu>.Hatali(neden);
        }

        var randevu = new Randevu
        {
            EvcilHayvanId = hayvan.Id,
            VeterinerId = girdi.VeterinerId,
            HizmetId = hizmet.Id,
            Baslangic = girdi.Baslangic.Value,
            SureDakika = hizmet.SureDakika,   // o anki süre ve ücret KOPYALANIR
            Ucret = hizmet.Ucret,
            Durum = RandevuDurumu.Bekliyor,
            OlusturmaZamani = DateTime.Now,
            SahipNotu = girdi.SahipNotu
        };
        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();
        _log.LogInformation("Randevu #{Id} oluşturuldu: hayvan {Hayvan}, hekim {Hekim}, hizmet {Hizmet}, {Baslangic}",
            randevu.Id, hayvan.Id, randevu.VeterinerId, hizmet.Ad, randevu.Baslangic);
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    // ---------------------------------------------------------------
    // ONAY MEKANİZMASI — Admin ya da İLGİLİ veteriner (Erisilebilir bunu sağlar)
    // ---------------------------------------------------------------
    public async Task<IslemSonucu> OnaylaAsync(Istekci i, int id)
    {
        if (!i.Admin && !i.Veteriner)
            return IslemSonucu.Hatali("Randevuyu yalnızca yönetici ya da ilgili veteriner onaylayabilir.");
        var r = await Erisilebilir(i).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        if (r.Durum != RandevuDurumu.Bekliyor)
            return IslemSonucu.Hatali("Yalnızca bekleyen randevular onaylanabilir.");
        if (r.Baslangic <= DateTime.Now)
            return IslemSonucu.Hatali("Zamanı geçmiş bir randevu onaylanamaz.");

        r.Durum = RandevuDurumu.Onaylandi;
        await _db.SaveChangesAsync();
        _log.LogInformation("Randevu #{Id} onaylandı (kullanıcı {Kullanici})", id, i.KullaniciId);
        return IslemSonucu.Tamam();
    }

    public async Task<IslemSonucu> ReddetAsync(Istekci i, int id, string? neden)
    {
        if (!i.Admin && !i.Veteriner)
            return IslemSonucu.Hatali("Randevuyu yalnızca yönetici ya da ilgili veteriner reddedebilir.");
        if (string.IsNullOrWhiteSpace(neden))
            return IslemSonucu.Hatali("Ret nedeni yazın.");
        var r = await Erisilebilir(i).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        if (r.Durum != RandevuDurumu.Bekliyor)
            return IslemSonucu.Hatali("Yalnızca bekleyen randevular reddedilebilir.");

        r.Durum = RandevuDurumu.Reddedildi;
        r.RedNedeni = neden.Trim();
        await _db.SaveChangesAsync();
        _log.LogInformation("Randevu #{Id} reddedildi (kullanıcı {Kullanici}): {Neden}", id, i.KullaniciId, r.RedNedeni);
        return IslemSonucu.Tamam();
    }

    /// <summary>Hekim randevuyu tamamlar ve muayene notunu yazar. Not sonradan düzenlenebilir.</summary>
    public async Task<IslemSonucu> MuayeneNotuYazAsync(Istekci i, int id, string? not)
    {
        if (!i.Admin && !i.Veteriner)
            return IslemSonucu.Hatali("Muayene notunu yalnızca veteriner ya da yönetici yazabilir.");
        if (string.IsNullOrWhiteSpace(not))
            return IslemSonucu.Hatali("Muayene notu boş olamaz.");
        var r = await Erisilebilir(i).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        if (r.Durum != RandevuDurumu.Onaylandi && r.Durum != RandevuDurumu.Tamamlandi)
            return IslemSonucu.Hatali("Muayene notu yalnızca onaylanmış randevulara yazılır.");
        if (r.Baslangic > DateTime.Now)
            return IslemSonucu.Hatali("Randevu saati gelmeden muayene notu yazılamaz.");

        r.MuayeneNotu = not.Trim();
        r.Durum = RandevuDurumu.Tamamlandi;
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam();
    }

    /// <summary>Hayvan sahibi gelecekteki randevusunu iptal eder.</summary>
    public async Task<IslemSonucu> IptalAsync(Istekci i, int id)
    {
        var r = await Erisilebilir(i).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        if (r.Durum != RandevuDurumu.Bekliyor && r.Durum != RandevuDurumu.Onaylandi)
            return IslemSonucu.Hatali("Bu randevu iptal edilemez.");
        if (r.Baslangic <= DateTime.Now)
            return IslemSonucu.Hatali("Zamanı geçmiş bir randevu iptal edilemez.");

        r.Durum = RandevuDurumu.IptalEdildi;
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam();
    }

    /// <summary>Yönetici randevunun hekimini, hizmetini ya da zamanını değiştirir — aynı çakışma kurallarıyla.</summary>
    public async Task<IslemSonucu> GuncelleAsync(Istekci i, int id, int veterinerId, int hizmetId, DateTime baslangic)
    {
        if (!i.Admin)
            return IslemSonucu.Hatali("Randevuyu yalnızca yönetici düzenleyebilir.");
        var r = await _db.Randevular.FindAsync(id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        if (r.Durum is RandevuDurumu.Tamamlandi or RandevuDurumu.Reddedildi or RandevuDurumu.IptalEdildi)
            return IslemSonucu.Hatali("Kapanmış bir randevu düzenlenemez.");
        var hizmet = await _db.Hizmetler.FindAsync(hizmetId);
        if (hizmet is null)
            return IslemSonucu.Hatali("Hizmet bulunamadı.");

        // Kendisiyle çakışmasın diye haricRandevuId = id
        var neden = await CakismaNedeniAsync(veterinerId, hizmet, baslangic, r.EvcilHayvanId, haricRandevuId: id);
        if (neden is not null)
            return IslemSonucu.Hatali(neden);

        if (r.HizmetId != hizmetId)
        {
            r.SureDakika = hizmet.SureDakika;
            r.Ucret = hizmet.Ucret;
        }
        r.VeterinerId = veterinerId;
        r.HizmetId = hizmetId;
        r.Baslangic = baslangic;
        await _db.SaveChangesAsync();   // change tracking: yalnızca değişen sütunlar (Hafta 10 bölüm 6.4)
        return IslemSonucu.Tamam();
    }

    public async Task<IslemSonucu> SilAsync(Istekci i, int id)
    {
        if (!i.Admin)
            return IslemSonucu.Hatali("Randevuyu yalnızca yönetici silebilir.");
        var r = await _db.Randevular.FindAsync(id);
        if (r is null)
            return IslemSonucu.Hatali("Randevu bulunamadı.");
        _db.Randevular.Remove(r);
        await _db.SaveChangesAsync();
        return IslemSonucu.Tamam();
    }

    // ---------------------------------------------------------------
    // Yardımcılar
    // ---------------------------------------------------------------

    // Reddedilen ve iptal edilen randevular saati MEŞGUL etmez.
    private IQueryable<Randevu> AktifRandevular() =>
        _db.Randevular.Where(r => r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.IptalEdildi);

    // [a1, a2) ile [b1, b2) kesişir mi? Uç uca değmek (10:30'da biten, 10:30'da başlayan) çakışma DEĞİL.
    public static bool Kesisir(DateTime a1, DateTime a2, DateTime b1, DateTime b2) => a1 < b2 && b1 < a2;

    public static string GunAdi(DayOfWeek gun) => Tr.DateTimeFormat.GetDayName(gun);

    private static TimeOnly Enbuyuk(TimeOnly a, TimeOnly b) => a > b ? a : b;
    private static TimeOnly Enkucuk(TimeOnly a, TimeOnly b) => a < b ? a : b;
}
