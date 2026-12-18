using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>Uzmanlık alanları (küçük hayvan, egzotik, cerrahi …) — Admin tanımlar.</summary>
[Authorize(Roles = Tohum.Admin)]
public class UzmanlikController : Controller
{
    private readonly VetKlinikContext _db;

    public UzmanlikController(VetKlinikContext db)
    {
        _db = db;
    }

    // Liste ve ekleme formu aynı sayfada
    public async Task<IActionResult> Index()
    {
        await ListeyiDoldur();
        return View(new UzmanlikVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(UzmanlikVM girdi)
    {
        var ad = (girdi.Ad ?? "").Trim();
        if (await _db.Uzmanliklar.AnyAsync(u => u.Ad == ad))
            ModelState.AddModelError(nameof(girdi.Ad), "Bu uzmanlık zaten var.");
        if (!ModelState.IsValid)
        {
            await ListeyiDoldur();
            return View(girdi);
        }
        _db.Uzmanliklar.Add(new Uzmanlik { Ad = ad });
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{ad}\" eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var u = await _db.Uzmanliklar.FindAsync(id);
        if (u is null)
            return NotFound();
        return View(new UzmanlikVM { Ad = u.Ad });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, UzmanlikVM girdi)
    {
        var u = await _db.Uzmanliklar.FindAsync(id);
        if (u is null)
            return NotFound();
        var ad = (girdi.Ad ?? "").Trim();
        if (await _db.Uzmanliklar.AnyAsync(x => x.Ad == ad && x.Id != id))
            ModelState.AddModelError(nameof(girdi.Ad), "Bu uzmanlık zaten var.");
        if (!ModelState.IsValid)
            return View(girdi);
        u.Ad = ad;
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Uzmanlık güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var u = await _db.Uzmanliklar.FindAsync(id);
        if (u is null)
            return NotFound();
        // Çoka-çok ara tablodaki bağlar Cascade ile silinir; hekimler kalır (Hafta 11 detay bölüm 6).
        _db.Uzmanliklar.Remove(u);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{u.Ad}\" silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ListeyiDoldur()
    {
        ViewData["Liste"] = await _db.Uzmanliklar
            .OrderBy(u => u.Ad)
            .Select(u => new KeyValuePair<Uzmanlik, int>(u, u.Veterinerler.Count))
            .ToListAsync();
    }
}
