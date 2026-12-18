using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// Raporlar — yalnızca Admin. Admin panelindeki grafikler bu uçlardan beslenir.
///   GET /api/raporlar/hizmetler?baslangic=2026-12-01&bitis=2026-12-31   200 · 400 · 401 · 403
///   GET /api/raporlar/aylik?yil=2026                                     200 · 400 · 401 · 403
///   GET /api/raporlar/durumlar                                           200 · 401 · 403
///   GET /api/raporlar/hekimler                                           200 · 401 · 403
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = ApiSemalari.Okuma, Roles = Tohum.Admin)]
public class RaporlarController : ControllerBase
{
    private readonly RaporServisi _rapor;

    public RaporlarController(RaporServisi rapor)
    {
        _rapor = rapor;
    }

    /// <summary>Hizmet türüne göre randevu sayısı ve ciro (GroupBy + Count + Sum, veritabanında).</summary>
    [HttpGet("hizmetler")]
    public async Task<ActionResult<HizmetRaporuDto>> Hizmetler(DateOnly? baslangic, DateOnly? bitis)
    {
        if (baslangic is not null && bitis is not null && bitis < baslangic)
        {
            ModelState.AddModelError(nameof(bitis), "Bitiş tarihi başlangıçtan önce olamaz.");
            return ValidationProblem(ModelState);
        }
        return await _rapor.HizmetRaporuAsync(baslangic, bitis);
    }

    /// <summary>Bir yılın aylara göre randevu sayısı ve cirosu.</summary>
    [HttpGet("aylik")]
    public async Task<ActionResult<List<AylikRaporDto>>> Aylik(int? yil)
    {
        var y = yil ?? DateTime.Today.Year;
        if (y < 2000 || y > 2100)
        {
            ModelState.AddModelError(nameof(yil), "Yıl 2000 ile 2100 arasında olmalı.");
            return ValidationProblem(ModelState);
        }
        return await _rapor.AylikRaporAsync(y);
    }

    /// <summary>Randevuların duruma göre dağılımı.</summary>
    [HttpGet("durumlar")]
    public async Task<ActionResult<List<DurumSayisiDto>>> Durumlar() => await _rapor.DurumDagilimiAsync();

    /// <summary>Hekim başına randevu sayısı ve ciro.</summary>
    [HttpGet("hekimler")]
    public async Task<ActionResult<List<HekimRaporDto>>> Hekimler() => await _rapor.HekimRaporuAsync();
}
