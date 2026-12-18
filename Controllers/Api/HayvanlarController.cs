using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

/// <summary>
/// Evcil hayvanlar ve aşı takvimi — giriş ister, herkes YALNIZCA kendi göreceğini görür.
///
///   GET /api/hayvanlar                 200 (benim hayvanlarım) · 401
///   GET /api/hayvanlar/1/asilar        200 · 401 · 404 (başkasının hayvanı da 404)
///   GET /api/hayvanlar/1/kilolar       200 · 401 · 404
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(AuthenticationSchemes = ApiSemalari.Okuma)]
public class HayvanlarController : ControllerBase
{
    private readonly HayvanServisi _hayvanlar;

    public HayvanlarController(HayvanServisi hayvanlar)
    {
        _hayvanlar = hayvanlar;
    }

    [HttpGet]
    public async Task<ActionResult<List<EvcilHayvanDto>>> Liste() =>
        await _hayvanlar.ListeAsync(User.Istekci());

    /// <summary>Bir evcil hayvanın aşı geçmişi, yaklaşan ve geciken dozları.</summary>
    [HttpGet("{id:int}/asilar")]
    public async Task<ActionResult<AsiTakvimiDto>> Asilar(int id)
    {
        var takvim = await _hayvanlar.AsiTakvimiAsync(User.Istekci(), id);
        return takvim is null ? NotFound() : takvim;
    }

    /// <summary>Bir evcil hayvanın kilo geçmişi (eskiden yeniye).</summary>
    [HttpGet("{id:int}/kilolar")]
    public async Task<ActionResult<List<KiloDto>>> Kilolar(int id)
    {
        var liste = await _hayvanlar.KiloGecmisiAsync(User.Istekci(), id);
        return liste is null ? NotFound() : liste;
    }
}
