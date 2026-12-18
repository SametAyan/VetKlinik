using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// Randevular — MVC sayfasıyla AYNI servis (RandevuServisi): aynı çakışma kuralları, aynı yetki süzgeci.
///
///   GET  /api/randevular?durum=Bekliyor   200 · 401
///   GET  /api/randevular/5                200 · 401 · 404
///   POST /api/randevular                  201 + Location · 400 (çakışma nedeniyle) · 401
///   POST /api/randevular/5/iptal          204 · 400 · 404
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class RandevularController : ControllerBase
{
    private readonly RandevuServisi _randevular;

    public RandevularController(RandevuServisi randevular)
    {
        _randevular = randevular;
    }

    [Authorize(AuthenticationSchemes = ApiSemalari.Okuma)]
    [HttpGet]
    public async Task<ActionResult<List<RandevuDto>>> Liste(RandevuDurumu? durum) =>
        await _randevular.ListeAsync(User.Istekci(), durum);

    [Authorize(AuthenticationSchemes = ApiSemalari.Okuma)]
    [HttpGet("{id:int}")]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var r = await _randevular.DtoBulAsync(User.Istekci(), id);
        return r is null ? NotFound() : r;
    }

    // Yazma: YALNIZCA token (CSRF'e karşı). Gövde: {"evcilHayvanId":1,"hizmetId":1,"veterinerId":1,"baslangic":"2026-12-22T10:00"}
    [Authorize(AuthenticationSchemes = ApiSemalari.Yazma)]
    [HttpPost]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuYazDto girdi)
    {
        // Geçersiz gövde buraya hiç gelmez: [ApiController] otomatik 400 döndürür.
        var sonuc = await _randevular.OlusturAsync(User.Istekci(), girdi);
        if (!sonuc.Basarili)
        {
            // Çakışma nedeni, otomatik 400 ile AYNI biçimde (ProblemDetails) döner: istemci tek biçim okur.
            ModelState.AddModelError(nameof(girdi.Baslangic), sonuc.Hata!);
            return ValidationProblem(ModelState);
        }
        var dto = await _randevular.DtoBulAsync(User.Istekci(), sonuc.Deger!.Id);
        return CreatedAtAction(nameof(Getir), new { id = dto!.Id }, dto);   // 201 + Location
    }

    [Authorize(AuthenticationSchemes = ApiSemalari.Yazma)]
    [HttpPost("{id:int}/iptal")]
    public async Task<IActionResult> Iptal(int id)
    {
        if (await _randevular.DtoBulAsync(User.Istekci(), id) is null)
            return NotFound();
        var sonuc = await _randevular.IptalAsync(User.Istekci(), id);
        if (!sonuc.Basarili)
        {
            ModelState.AddModelError("durum", sonuc.Hata!);
            return ValidationProblem(ModelState);
        }
        return NoContent();   // 204
    }
}
