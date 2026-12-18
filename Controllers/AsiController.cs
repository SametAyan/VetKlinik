using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Aşı kaydı CRUD. Kayıt bir hayvana bağlıdır; erişim HAYVAN üzerinden sorulur:
/// hayvanı görebilen (sahibi, ilgili veteriner, Admin) aşısını da yazabilir.
/// Aşı kaydının Id'si URL'de: başka hayvanın kaydı Id değiştirilerek açılamasın diye
/// her sorgu "bu kaydın hayvanı istekçinin erişebildiği hayvanlardan mı?" diye sorar.
/// </summary>
[Authorize]
public class AsiController : Controller
{
    private readonly VetKlinikContext _db;
    private readonly HayvanServisi _hayvanlar;

    public AsiController(VetKlinikContext db, HayvanServisi hayvanlar)
    {
        _db = db;
        _hayvanlar = hayvanlar;
    }

    // Erişilebilir hayvanların aşı kayıtları — IDOR süzgeci
    // (Erişilebilir hayvan sorgusu bir değişkene alınır; EF Core onu alt sorgu olarak SQL'e gömer.)
    private IQueryable<AsiKaydi> Erisilebilir()
    {
        var hayvanlar = _hayvanlar.Erisilebilir(User.Istekci());
        return _db.AsiKayitlari.Where(a => hayvanlar.Any(h => h.Id == a.EvcilHayvanId));
    }

    [HttpGet]
    public async Task<IActionResult> Ekle(int hayvanId)
    {
        var hayvan = await _hayvanlar.Erisilebilir(User.Istekci()).FirstOrDefaultAsync(h => h.Id == hayvanId);
        if (hayvan is null)
            return NotFound();
        return View("Form", new AsiVM { HayvanId = hayvan.Id, HayvanAdi = hayvan.Ad, YapildigiTarih = DateOnly.FromDateTime(DateTime.Today) });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(int hayvanId, AsiVM girdi)
    {
        var hayvan = await _hayvanlar.Erisilebilir(User.Istekci()).FirstOrDefaultAsync(h => h.Id == hayvanId);
        if (hayvan is null)
            return NotFound();
        if (!ModelState.IsValid)
        {
            girdi.HayvanId = hayvan.Id;
            girdi.HayvanAdi = hayvan.Ad;
            return View("Form", girdi);
        }

        _db.AsiKayitlari.Add(new AsiKaydi
        {
            EvcilHayvanId = hayvan.Id, AsiAdi = girdi.AsiAdi.Trim(), YapildigiTarih = girdi.YapildigiTarih!.Value,
            SonrakiDozTarihi = girdi.SonrakiDozTarihi, Not = girdi.Not
        });
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{girdi.AsiAdi} kaydı eklendi.";
        return RedirectToAction("Detay", "Hayvan", new { id = hayvan.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var a = await Erisilebilir().Include(x => x.EvcilHayvan).FirstOrDefaultAsync(x => x.Id == id);
        if (a is null)
            return NotFound();
        return View("Form", new AsiVM
        {
            HayvanId = a.EvcilHayvanId, HayvanAdi = a.EvcilHayvan!.Ad,
            AsiAdi = a.AsiAdi, YapildigiTarih = a.YapildigiTarih, SonrakiDozTarihi = a.SonrakiDozTarihi, Not = a.Not
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, AsiVM girdi)
    {
        var a = await Erisilebilir().Include(x => x.EvcilHayvan).FirstOrDefaultAsync(x => x.Id == id);
        if (a is null)
            return NotFound();
        if (!ModelState.IsValid)
        {
            girdi.HayvanId = a.EvcilHayvanId;
            girdi.HayvanAdi = a.EvcilHayvan!.Ad;
            return View("Form", girdi);
        }

        // EvcilHayvanId DEĞİŞMEZ: kayıt başka bir hayvana taşınamaz (formda o alan yok).
        a.AsiAdi = girdi.AsiAdi.Trim();
        a.YapildigiTarih = girdi.YapildigiTarih!.Value;
        a.SonrakiDozTarihi = girdi.SonrakiDozTarihi;
        a.Not = girdi.Not;
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Aşı kaydı güncellendi.";
        return RedirectToAction("Detay", "Hayvan", new { id = a.EvcilHayvanId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var a = await Erisilebilir().FirstOrDefaultAsync(x => x.Id == id);
        if (a is null)
            return NotFound();
        _db.AsiKayitlari.Remove(a);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{a.AsiAdi} kaydı silindi.";
        return RedirectToAction("Detay", "Hayvan", new { id = a.EvcilHayvanId });
    }
}
