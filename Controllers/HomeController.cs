using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

public class HomeController : Controller
{
    private readonly VetKlinikContext _db;
    private readonly RandevuServisi _randevular;
    private readonly HayvanServisi _hayvanlar;

    public HomeController(VetKlinikContext db, RandevuServisi randevular, HayvanServisi hayvanlar)
    {
        _db = db;
        _randevular = randevular;
        _hayvanlar = hayvanlar;
    }

    // GET / — vitrin: hizmetler, hekimler, çalışma saatleri. Giriş yapmış kullanıcıya kısa özet.
    public async Task<IActionResult> Index()
    {
        ViewData["Hizmetler"] = await _db.Hizmetler.OrderBy(h => h.Ucret).ToListAsync();
        ViewData["Saatler"] = await _db.CalismaSaatleri.ToListAsync();
        ViewData["Hekimler"] = await _db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .OrderBy(v => v.AdSoyad)
            .ToListAsync();

        if (User.Identity?.IsAuthenticated == true)
        {
            var i = User.Istekci();
            var simdi = DateTime.Now;
            // Yetki süzgecinden geçen sorgu: herkes yalnızca kendi göreceğini sayar.
            ViewData["YaklasanSayisi"] = await _randevular.Erisilebilir(i)
                .CountAsync(r => r.Baslangic >= simdi
                                 && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi));
            ViewData["BekleyenSayisi"] = await _randevular.Erisilebilir(i)
                .CountAsync(r => r.Durum == RandevuDurumu.Bekliyor);

            // Üyeye hatırlatma paneli: yaklaşan/geciken aşılar ve sıradaki 3 randevu
            if (i.Uye)
            {
                ViewData["Hatirlatmalar"] = await _hayvanlar.HatirlatmalarAsync(i);
                ViewData["SiradakiRandevular"] = await _randevular.Erisilebilir(i)
                    .Where(r => r.Baslangic >= simdi && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
                    .OrderBy(r => r.Baslangic)
                    .Take(3)
                    .Include(r => r.EvcilHayvan).Include(r => r.Hizmet).Include(r => r.Veteriner)
                    .ToListAsync();
            }
        }
        return View();
    }

    // GET /Home/Durum/404 — UseStatusCodePagesWithReExecute buraya düşer (Program.cs)
    public IActionResult Durum(int id)
    {
        Response.StatusCode = id;
        ViewData["Kod"] = id;
        return View();
    }

    // Üretimde (Development dışı) yakalanmayan hatalar
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Hata() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
