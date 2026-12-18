using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Hizmet CRUD. Listeleme ve detay herkese açık; ekleme, düzenleme, silme yalnızca Admin.
/// Kilit her ACTION'da (GET ve POST ayrı action'lardır): bağlantıyı gizlemek yetki değildir.
/// </summary>
public class HizmetController : Controller
{
    private readonly VetKlinikContext _db;

    public HizmetController(VetKlinikContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        // Her hizmeti kaç hekimin verdiği: Select içinde koleksiyon sayımı → alt sorgu (Hafta 11 bölüm 2.5)
        var liste = await _db.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new { Hizmet = h, HekimSayisi = h.Veterinerler.Count })
            .ToListAsync();
        ViewData["HekimSayilari"] = liste.ToDictionary(x => x.Hizmet.Id, x => x.HekimSayisi);
        return View(liste.Select(x => x.Hizmet).ToList());
    }

    public async Task<IActionResult> Detay(int id)
    {
        var hizmet = await _db.Hizmetler
            .Include(h => h.Veterinerler)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();
        return View(hizmet);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public IActionResult Ekle() => View("Form", new HizmetVM());

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(HizmetVM girdi)
    {
        await AdBenzersizMi(girdi.Ad, null);
        if (!ModelState.IsValid)
            return View("Form", girdi);

        _db.Hizmetler.Add(new Hizmet
        {
            Ad = girdi.Ad.Trim(), Aciklama = girdi.Aciklama, SureDakika = girdi.SureDakika!.Value, Ucret = girdi.Ucret!.Value
        });
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{girdi.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));   // PRG: yenileyince ikinci kez eklenmez (Hafta 4)
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var h = await _db.Hizmetler.FindAsync(id);
        if (h is null)
            return NotFound();
        return View("Form", new HizmetVM { Ad = h.Ad, Aciklama = h.Aciklama, SureDakika = h.SureDakika, Ucret = h.Ucret });
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, HizmetVM girdi)
    {
        var h = await _db.Hizmetler.FindAsync(id);
        if (h is null)
            return NotFound();
        await AdBenzersizMi(girdi.Ad, id);
        if (!ModelState.IsValid)
            return View("Form", girdi);

        // Update() yok: Find'ın getirdiği nesne izleniyor; yalnızca değişen sütunlar yazılır (Hafta 10 bölüm 6.4).
        // Ücret değişse de geçmiş randevuların ücreti değişmez: randevuya kopyalanmıştı.
        h.Ad = girdi.Ad.Trim();
        h.Aciklama = girdi.Aciklama;
        h.SureDakika = girdi.SureDakika!.Value;
        h.Ucret = girdi.Ucret!.Value;
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Hizmet güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var h = await _db.Hizmetler.FindAsync(id);
        if (h is null)
            return NotFound();
        ViewData["RandevuSayisi"] = await _db.Randevular.CountAsync(r => r.HizmetId == id);
        return View(h);
    }

    // GET ile POST'un parametresi aynı (int id): C# aynı adı veremez → SilOnay + [ActionName("Sil")]
    [Authorize(Roles = Tohum.Admin)]
    [HttpPost, ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var h = await _db.Hizmetler.FindAsync(id);
        if (h is null)
            return NotFound();

        // Randevusu olan hizmet silinemez (Fluent API'de Restrict). Veritabanı hatası yerine açık mesaj.
        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = "Bu hizmete ait randevular var; silinemez. Geçmiş kayıtlar ve ciro raporu korunmalı.";
            return RedirectToAction(nameof(Index));
        }
        _db.Hizmetler.Remove(h);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"\"{h.Ad}\" silindi.";
        return RedirectToAction(nameof(Index));
    }

    // İş kuralı: aynı adla iki hizmet olmasın. Attribute bunu bilemez, veritabanı bilir (Hafta 6 bölüm 3.4).
    private async Task AdBenzersizMi(string ad, int? haricId)
    {
        var temiz = (ad ?? "").Trim();
        if (await _db.Hizmetler.AnyAsync(h => h.Ad == temiz && h.Id != haricId))
            ModelState.AddModelError(nameof(HizmetVM.Ad), "Bu adla bir hizmet zaten var.");
    }
}
