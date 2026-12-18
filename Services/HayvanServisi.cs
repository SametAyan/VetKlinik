using System.Globalization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.Services;

/// <summary>
/// EVCİL HAYVAN ve AŞI kuralları — MVC, API ve MCP aynı süzgeci kullanır.
///
/// Kim hangi hayvanı GÖREBİLİR?
///   Admin     → hepsini
///   Veteriner → yalnızca kendisine randevu alınmış hayvanları (muayene ve aşı kaydı için)
///   Üye       → yalnızca kendi hayvanlarını
/// Kim hayvanın bilgilerini DEĞİŞTİREBİLİR? Sahibi ve Admin.
/// Kim aşı kaydı yazabilir? Hayvanı görebilen herkes (sahip, ilgili hekim, Admin).
/// </summary>
public class HayvanServisi
{
    private static readonly StringComparer TrHarfDuyarsiz = StringComparer.Create(new CultureInfo("tr-TR"), ignoreCase: true);
    private readonly VetKlinikContext _db;

    public HayvanServisi(VetKlinikContext db)
    {
        _db = db;
    }

    public IQueryable<EvcilHayvan> Erisilebilir(Istekci i)
    {
        IQueryable<EvcilHayvan> sorgu = _db.EvcilHayvanlar;
        if (i.Admin)
            return sorgu;
        if (i.Veteriner)
            return sorgu.Where(h => h.Randevular.Any(r => r.Veteriner!.KullaniciId == i.KullaniciId));
        return sorgu.Where(h => h.SahipId == i.KullaniciId);
    }

    /// <summary>Düzenleme / silme için: yalnızca sahibi ya da Admin bulur, başkası için null (→ 404).</summary>
    public Task<EvcilHayvan?> DuzenlenebilirBulAsync(Istekci i, int id) =>
        _db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Id == id && (i.Admin || h.SahipId == i.KullaniciId));

    public Task<bool> GorebilirMiAsync(Istekci i, int hayvanId) =>
        Erisilebilir(i).AnyAsync(h => h.Id == hayvanId);

    public async Task<List<EvcilHayvanDto>> ListeAsync(Istekci i)
    {
        // Veritabanından yalnızca gereken sütunlar gelir; yaş hesabı C#'ta (SQL'e çevrilmez).
        var satirlar = await Erisilebilir(i)
            .OrderBy(h => h.Ad)
            .Select(h => new { h.Id, h.Ad, h.Tur, h.Irk, h.DogumTarihi, h.Kilo })
            .ToListAsync();
        return satirlar
            .Select(h => new EvcilHayvanDto(h.Id, h.Ad, h.Tur, h.Irk,
                h.DogumTarihi.ToString("yyyy-MM-dd"), YasYil(h.DogumTarihi), h.Kilo))
            .ToList();
    }

    // ---------------------------------------------------------------
    // AŞI TAKVİMİ — geçmiş, yaklaşan ve geciken dozlar
    // ---------------------------------------------------------------
    public async Task<AsiTakvimiDto?> AsiTakvimiAsync(Istekci i, int hayvanId)
    {
        var hayvan = await Erisilebilir(i)
            .Where(h => h.Id == hayvanId)
            .Select(h => new { h.Id, h.Ad })
            .FirstOrDefaultAsync();
        if (hayvan is null)
            return null;   // yok ya da başkasının: ikisi de "bulunamadı"

        var asilar = await _db.AsiKayitlari
            .Where(a => a.EvcilHayvanId == hayvanId)
            .OrderByDescending(a => a.YapildigiTarih)
            .ToListAsync();
        return Takvim(hayvan.Id, hayvan.Ad, asilar);
    }

    /// <summary>
    /// MCP için: asistan hayvanı Id ile değil ADIYLA sorar ("Pamuk'un aşısı ne zaman?").
    /// Ad yalnızca İSTEKÇİNİN görebildiği hayvanlar arasında aranır. Türkçe büyük-küçük harf
    /// kuralıyla karşılaştırma bellekte yapılır: SQLite "İ"/"i" eşlemesini bilmez (Hafta 11 Klasik Tuzak).
    /// </summary>
    public async Task<List<AsiTakvimiDto>> AsiTakvimiAdIleAsync(Istekci i, string hayvanAdi)
    {
        var adaylar = await Erisilebilir(i).Select(h => new { h.Id, h.Ad }).ToListAsync();
        var eslesen = adaylar.Where(h => TrHarfDuyarsiz.Equals(h.Ad.Trim(), hayvanAdi.Trim())).ToList();

        var sonuc = new List<AsiTakvimiDto>();
        foreach (var h in eslesen)   // genellikle tek hayvan; aynı adlı iki hayvan da olabilir
        {
            var takvim = await AsiTakvimiAsync(i, h.Id);
            if (takvim is not null)
                sonuc.Add(takvim);
        }
        return sonuc;
    }

    /// <summary>
    /// Ana sayfadaki hatırlatma paneli: istekçinin hayvanlarında GECİKEN ya da önümüzdeki
    /// <paramref name="gun"/> gün içinde dozu gelen aşılar. Takvim() ile aynı kural:
    /// her aşının yalnızca EN SON kaydına bakılır.
    /// </summary>
    public async Task<List<AsiHatirlatmaDto>> HatirlatmalarAsync(Istekci i, int gun = 30)
    {
        // Hayvanlar ve aşıları tek sorguda (Include) — hayvan başına ayrı sorgu N+1 olurdu.
        var hayvanlar = await Erisilebilir(i).Include(h => h.Asilar).ToListAsync();
        var sinir = DateOnly.FromDateTime(DateTime.Today).AddDays(gun);

        return hayvanlar
            .Select(h => Takvim(h.Id, h.Ad, h.Asilar))
            .SelectMany(t =>
                t.Geciken.Select(a => new AsiHatirlatmaDto(t.HayvanId, t.HayvanAdi, a.AsiAdi, a.SonrakiDozTarihi!, a.Durum, true))
                .Concat(t.Yaklasan
                    .Where(a => DateOnly.Parse(a.SonrakiDozTarihi!) <= sinir)
                    .Select(a => new AsiHatirlatmaDto(t.HayvanId, t.HayvanAdi, a.AsiAdi, a.SonrakiDozTarihi!, a.Durum, false))))
            .OrderBy(x => x.Tarih)
            .ToList();
    }

    /// <summary>Kilo geçmişi (eskiden yeniye). Hayvanı göremeyen için null → 404.</summary>
    public async Task<List<KiloDto>?> KiloGecmisiAsync(Istekci i, int hayvanId)
    {
        if (!await GorebilirMiAsync(i, hayvanId))
            return null;
        var satirlar = await _db.KiloOlcumleri
            .Where(k => k.EvcilHayvanId == hayvanId)
            .OrderBy(k => k.Tarih).ThenBy(k => k.Id)
            .ToListAsync();
        return satirlar.Select(k => new KiloDto(k.Id, k.Tarih.ToString("yyyy-MM-dd"), k.Kilo, k.Not)).ToList();
    }

    /// <summary>Hayvanın Kilo alanını EN YENİ ölçüme eşitler (ölçüm eklenince/silinince çağrılır).</summary>
    public async Task SonKiloyuGuncelleAsync(EvcilHayvan hayvan)
    {
        var son = await _db.KiloOlcumleri
            .Where(k => k.EvcilHayvanId == hayvan.Id)
            .OrderByDescending(k => k.Tarih).ThenByDescending(k => k.Id)
            .Select(k => (decimal?)k.Kilo)
            .FirstOrDefaultAsync();
        if (son is not null)
            hayvan.Kilo = son.Value;
    }

    /// <summary>Adı verilen hayvanı İSTEKÇİNİN hayvanları arasında bulur (MCP randevu_olustur için).</summary>
    public async Task<List<(int Id, string Ad)>> AdIleBulAsync(Istekci i, string hayvanAdi)
    {
        var adaylar = await _db.EvcilHayvanlar
            .Where(h => i.Admin || h.SahipId == i.KullaniciId)
            .Select(h => new { h.Id, h.Ad })
            .ToListAsync();
        return adaylar
            .Where(h => TrHarfDuyarsiz.Equals(h.Ad.Trim(), hayvanAdi.Trim()))
            .Select(h => (h.Id, h.Ad))
            .ToList();
    }

    /// <summary>
    /// Takvimi kurar. Aynı aşı birden çok kez yapılmış olabilir (her yıl kuduz):
    /// "yaklaşan / geciken" yalnızca her aşının EN SON kaydına bakılarak hesaplanır,
    /// yoksa geçen yılın kaydı yanlışlıkla "gecikmiş" görünürdü. GroupBy → her grubun en yenisi.
    /// </summary>
    public static AsiTakvimiDto Takvim(int hayvanId, string hayvanAdi, List<AsiKaydi> asilar)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var sonKayitlar = asilar
            .GroupBy(a => a.AsiAdi.Trim(), TrHarfDuyarsiz)
            .Select(g => g.OrderByDescending(a => a.YapildigiTarih).First())
            .Where(a => a.SonrakiDozTarihi is not null)
            .ToList();

        var yaklasan = sonKayitlar
            .Where(a => a.SonrakiDozTarihi >= bugun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(a => Dto(a, bugun))
            .ToList();

        var geciken = sonKayitlar
            .Where(a => a.SonrakiDozTarihi < bugun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(a => Dto(a, bugun))
            .ToList();

        var gecmis = asilar
            .OrderByDescending(a => a.YapildigiTarih)
            .Select(a => Dto(a, bugun))
            .ToList();

        return new AsiTakvimiDto(hayvanId, hayvanAdi, gecmis, yaklasan, geciken);
    }

    public static AsiDto Dto(AsiKaydi a, DateOnly bugun) => new(
        a.Id,
        a.AsiAdi,
        a.YapildigiTarih.ToString("yyyy-MM-dd"),
        a.SonrakiDozTarihi?.ToString("yyyy-MM-dd"),
        a.Not,
        AsiDurumu(a.SonrakiDozTarihi, bugun));

    public static string AsiDurumu(DateOnly? sonraki, DateOnly bugun)
    {
        if (sonraki is null) return "Tek doz";
        var kalan = sonraki.Value.DayNumber - bugun.DayNumber;
        if (kalan < 0) return $"{-kalan} gün gecikti";
        if (kalan == 0) return "Bugün";
        return $"{kalan} gün kaldı";
    }

    public static int YasYil(DateOnly dogum)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var yas = bugun.Year - dogum.Year;
        if (dogum > bugun.AddYears(-yas)) yas--;
        return Math.Max(0, yas);
    }

    /// <summary>Bir hayvanın sahibine göre özet satırı (Admin ve veteriner listeleri için).</summary>
    public static string YasMetni(DateOnly dogum)
    {
        var yil = YasYil(dogum);
        if (yil > 0) return $"{yil} yaş";
        var ay = (DateTime.Today.Year - dogum.Year) * 12 + DateTime.Today.Month - dogum.Month;
        return $"{Math.Max(0, ay)} aylık";
    }
}
