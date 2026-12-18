using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>Kliniğin haftalık çalışma saatleri — Admin düzenler.</summary>
[Authorize(Roles = Tohum.Admin)]
public class KlinikController : Controller
{
    private readonly VetKlinikContext _db;

    public KlinikController(VetKlinikContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> CalismaSaatleri()
    {
        var satirlar = await _db.CalismaSaatleri
            .Select(c => new CalismaSaatiSatiriVM { Id = c.Id, Gun = c.Gun, Kapali = c.Kapali, Acilis = c.Acilis, Kapanis = c.Kapanis })
            .ToListAsync();
        return View(Sirala(satirlar));
    }

    // Liste bağlama: name="[0].Acilis", "[1].Acilis" … → List<CalismaSaatiSatiriVM> (Hafta 4, Model Binding)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CalismaSaatleri(List<CalismaSaatiSatiriVM> satirlar)
    {
        for (var i = 0; i < satirlar.Count; i++)
            if (!satirlar[i].Kapali && satirlar[i].Acilis >= satirlar[i].Kapanis)
                ModelState.AddModelError($"[{i}].Kapanis", "Kapanış açılıştan sonra olmalıdır.");

        if (!ModelState.IsValid)
            return View(Sirala(satirlar));

        // Formdaki Id'lere GÜVENMİYORUZ: veritabanındaki satırları getirip yalnızca onları güncelliyoruz.
        var kayitlar = await _db.CalismaSaatleri.ToListAsync();
        foreach (var kayit in kayitlar)
        {
            var g = satirlar.FirstOrDefault(s => s.Id == kayit.Id);
            if (g is null) continue;
            kayit.Kapali = g.Kapali;
            kayit.Acilis = g.Acilis!.Value;
            kayit.Kapanis = g.Kapanis!.Value;
        }
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Çalışma saatleri kaydedildi. (Hekim müsaitlikleri bu saatlerle kesiştirilerek kullanılır.)";
        return RedirectToAction(nameof(CalismaSaatleri));
    }

    // Pazartesi'den başlat (DayOfWeek'te Pazar = 0)
    private static List<CalismaSaatiSatiriVM> Sirala(List<CalismaSaatiSatiriVM> s) =>
        s.OrderBy(x => ((int)x.Gun + 6) % 7).ToList();
}
