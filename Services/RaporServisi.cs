using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;

namespace VetKlinik.Services;

/// <summary>
/// RAPORLAR — LINQ'in toplama ve gruplama sorguları VERİTABANINDA çalışır (Hafta 9 + Hafta 11).
/// API (GET /api/raporlar/hizmetler) ve Admin panelindeki rapor sayfası bu sınıfı kullanır.
/// </summary>
public class RaporServisi
{
    private readonly VetKlinikContext _db;

    public RaporServisi(VetKlinikContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Hizmet türüne göre randevu sayısı ve ciro. Ciro = TAMAMLANAN randevuların ücreti
    /// (randevuya kopyalanmış ücret: hizmetin fiyatı sonradan değişse de rapor değişmez).
    /// Reddedilen ve iptal edilen randevular sayılmaz.
    /// </summary>
    public async Task<HizmetRaporuDto> HizmetRaporuAsync(DateOnly? baslangic, DateOnly? bitis)
    {
        var sorgu = _db.Randevular
            .Where(r => r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.IptalEdildi);

        // Koşullu süzme: IQueryable'a adım adım eklenir, tek bir SQL'de WHERE olur (Hafta 11 bölüm 2.3).
        if (baslangic is not null)
        {
            var bas = baslangic.Value.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= bas);
        }
        if (bitis is not null)
        {
            var son = bitis.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);   // bitiş günü DAHİL
            sorgu = sorgu.Where(r => r.Baslangic < son);
        }

        // GROUP BY HizmetId — SQL: SELECT HizmetId, COUNT(*), SUM(CASE …) … GROUP BY HizmetId
        var gruplar = await sorgu
            .GroupBy(r => r.HizmetId)
            .Select(g => new
            {
                HizmetId = g.Key,
                Sayi = g.Count(),
                Tamamlanan = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Ciro = g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)
            })
            .ToListAsync();

        // Randevusu olmayan hizmetler de 0 ile görünsün: hizmet listesiyle bellekte birleştir (left join).
        var hizmetler = await _db.Hizmetler.OrderBy(h => h.Ad).Select(h => new { h.Id, h.Ad }).ToListAsync();
        var satirlar = hizmetler
            .Select(h =>
            {
                var g = gruplar.FirstOrDefault(x => x.HizmetId == h.Id);
                return new HizmetRaporDto(h.Id, h.Ad, g?.Sayi ?? 0, g?.Tamamlanan ?? 0, g?.Ciro ?? 0);
            })
            .OrderByDescending(s => s.Ciro)
            .ThenByDescending(s => s.RandevuSayisi)
            .ToList();

        return new HizmetRaporuDto(
            baslangic?.ToString("yyyy-MM-dd"),
            bitis?.ToString("yyyy-MM-dd"),
            satirlar.Sum(s => s.RandevuSayisi),
            satirlar.Sum(s => s.Ciro),
            satirlar);
    }

    /// <summary>
    /// Bir yılın aylara göre randevu sayısı ve cirosu (çizgi grafik için).
    /// GroupBy(r => r.Baslangic.Month) → SQL'de strftime('%m', …) ile GROUP BY. Randevusu olmayan
    /// aylar da 0 ile gelsin diye 1–12 bellekte doldurulur.
    /// </summary>
    public async Task<List<AylikRaporDto>> AylikRaporAsync(int yil)
    {
        var bas = new DateTime(yil, 1, 1);
        var son = bas.AddYears(1);
        var gruplar = await GecerliRandevular()
            .Where(r => r.Baslangic >= bas && r.Baslangic < son)
            .GroupBy(r => r.Baslangic.Month)
            .Select(g => new
            {
                Ay = g.Key,
                Sayi = g.Count(),
                Tamamlanan = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Ciro = g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)
            })
            .ToListAsync();

        var tr = new System.Globalization.CultureInfo("tr-TR");
        return Enumerable.Range(1, 12)
            .Select(ay =>
            {
                var g = gruplar.FirstOrDefault(x => x.Ay == ay);
                return new AylikRaporDto(ay, tr.DateTimeFormat.GetMonthName(ay), g?.Sayi ?? 0, g?.Tamamlanan ?? 0, g?.Ciro ?? 0);
            })
            .ToList();
    }

    /// <summary>Randevuların duruma göre dağılımı (halka grafik için). Burada iptal/ret de sayılır.</summary>
    public async Task<List<DurumSayisiDto>> DurumDagilimiAsync()
    {
        var gruplar = await _db.Randevular
            .GroupBy(r => r.Durum)
            .Select(g => new { Durum = g.Key, Sayi = g.Count() })
            .ToListAsync();
        return Enum.GetValues<RandevuDurumu>()
            .Select(d => new DurumSayisiDto(d.ToString(), gruplar.FirstOrDefault(x => x.Durum == d)?.Sayi ?? 0))
            .ToList();
    }

    /// <summary>Hekim başına randevu sayısı ve ciro (yatay çubuk grafik için).</summary>
    public async Task<List<HekimRaporDto>> HekimRaporuAsync()
    {
        var gruplar = await GecerliRandevular()
            .GroupBy(r => r.VeterinerId)
            .Select(g => new
            {
                VeterinerId = g.Key,
                Sayi = g.Count(),
                Tamamlanan = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Ciro = g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)
            })
            .ToListAsync();
        var hekimler = await _db.Veterinerler.OrderBy(v => v.AdSoyad).Select(v => new { v.Id, v.AdSoyad }).ToListAsync();
        return hekimler
            .Select(h =>
            {
                var g = gruplar.FirstOrDefault(x => x.VeterinerId == h.Id);
                return new HekimRaporDto(h.Id, h.AdSoyad, g?.Sayi ?? 0, g?.Tamamlanan ?? 0, g?.Ciro ?? 0);
            })
            .OrderByDescending(x => x.Ciro)
            .ToList();
    }

    private IQueryable<Randevu> GecerliRandevular() =>
        _db.Randevular.Where(r => r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.IptalEdildi);
}
