using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// HERKESE AÇIK okuma uçları: hizmetler, hekimler, uygun saatler.
/// Kaynak odaklı adresler (Hafta 13 bölüm 1.3): adres bir İSİM, fiil HTTP metodu.
///
///   GET /api/hizmetler                              200
///   GET /api/hizmetler/3                            200 · 404
///   GET /api/veterinerler?uzmanlikId=4&hizmetId=1   200   (LINQ ile süzme)
///   GET /api/veterinerler/2                         200 · 404
///   GET /api/musaitlik?hizmetId=1&tarih=2026-12-21  200 · 400 · 404
/// </summary>
[ApiController]
[Route("api")]
public class KlinikApiController : ControllerBase
{
    private readonly VetKlinikContext _db;
    private readonly RandevuServisi _randevular;

    public KlinikApiController(VetKlinikContext db, RandevuServisi randevular)
    {
        _db = db;
        _randevular = randevular;
    }

    [HttpGet("hizmetler")]
    public async Task<ActionResult<List<HizmetDto>>> Hizmetler() =>
        await _db.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();

    [HttpGet("hizmetler/{id:int}")]
    public async Task<ActionResult<HizmetDto>> Hizmet(int id)
    {
        var h = await _db.Hizmetler
            .Where(x => x.Id == id)
            .Select(x => new HizmetDto(x.Id, x.Ad, x.Aciklama, x.SureDakika, x.Ucret))
            .FirstOrDefaultAsync();
        return h is null ? NotFound() : h;   // null kontrolü yoksa 204 dönerdi (Hafta 13 bölüm 2.3)
    }

    /// <summary>Tüm veteriner hekimler; isteğe bağlı olarak uzmanlığa ve verdiği hizmete göre süzülür.</summary>
    [HttpGet("veterinerler")]
    public async Task<ActionResult<List<VeterinerDto>>> Veterinerler(int? uzmanlikId, int? hizmetId)
    {
        var sorgu = _db.Veterinerler.AsQueryable();
        if (uzmanlikId is not null)
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Id == uzmanlikId));
        if (hizmetId is not null)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hizmetId));

        return await sorgu
            .OrderBy(v => v.AdSoyad)
            .Select(v => new VeterinerDto(
                v.Id, v.AdSoyad, v.Unvan,
                v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                v.Hizmetler.OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .ToListAsync();
    }

    [HttpGet("veterinerler/{id:int}")]
    public async Task<ActionResult<VeterinerDto>> Veteriner(int id)
    {
        var v = await _db.Veterinerler
            .Where(x => x.Id == id)
            .Select(x => new VeterinerDto(
                x.Id, x.AdSoyad, x.Unvan,
                x.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                x.Hizmetler.OrderBy(h => h.Ad).Select(h => h.Ad).ToList()))
            .FirstOrDefaultAsync();
        return v is null ? NotFound() : v;
    }

    /// <summary>
    /// Belirli bir tarihte, seçilen hizmet için uygun hekimler ve boş saatleri.
    /// Randevu formu saat listesini buradan doldurur; MCP'deki uygun_saatler aracı da aynı servisi çağırır.
    /// </summary>
    [HttpGet("musaitlik")]
    public async Task<ActionResult<UygunSaatlerDto>> Musaitlik(int? hizmetId, DateOnly? tarih, int? veterinerId)
    {
        if (hizmetId is null)
            ModelState.AddModelError(nameof(hizmetId), "hizmetId zorunludur.");
        if (tarih is null)
            ModelState.AddModelError(nameof(tarih), "tarih zorunludur (yyyy-MM-dd).");
        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);   // 400 + ProblemDetails

        if (!await _db.Hizmetler.AnyAsync(h => h.Id == hizmetId))
            return NotFound();

        var sonuc = await _randevular.UygunSaatlerAsync(hizmetId!.Value, tarih!.Value, veterinerId);
        if (!sonuc.Basarili)
        {
            ModelState.AddModelError(nameof(tarih), sonuc.Hata!);
            return ValidationProblem(ModelState);   // geçmiş tarih gibi: 400
        }
        return sonuc.Deger!;
    }
}
