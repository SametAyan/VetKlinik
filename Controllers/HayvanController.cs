using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Evcil hayvan CRUD. [Authorize] SINIFTA: hepsi giriş ister. Ama giriş yapmış olmak
/// "her hayvana izinlisin" demek değildir: her sorgu HayvanServisi'nin süzgecinden geçer.
///
/// IDOR denemesi: ayse@ ile giriş → /Hayvan/Detay/{Maviş'in Id'si} → 404 (Maviş, can@'in hayvanı).
/// </summary>
[Authorize]
public class HayvanController : Controller
{
    private readonly VetKlinikContext _db;
    private readonly HayvanServisi _hayvanlar;
    private readonly FotografServisi _fotograflar;

    public HayvanController(VetKlinikContext db, HayvanServisi hayvanlar, FotografServisi fotograflar)
    {
        _db = db;
        _hayvanlar = hayvanlar;
        _fotograflar = fotograflar;
    }

    // GET /Hayvan — Üye: kendi hayvanları · Veteriner: hastaları · Admin: hepsi
    public async Task<IActionResult> Index(string? ara)
    {
        var i = User.Istekci();
        var sorgu = _hayvanlar.Erisilebilir(i).Include(h => h.Sahip).AsQueryable();
        var liste = await sorgu.OrderBy(h => h.Ad).ToListAsync();

        // Türkçe harf duyarsız arama bellekte (SQLite "İ"/"i" eşlemesini bilmez — Hafta 11 Klasik Tuzak)
        if (!string.IsNullOrWhiteSpace(ara))
            liste = liste.Where(h => h.Ad.Contains(ara.Trim(), StringComparison.CurrentCultureIgnoreCase)
                                     || (h.Sahip?.AdSoyad ?? "").Contains(ara.Trim(), StringComparison.CurrentCultureIgnoreCase))
                         .ToList();
        ViewData["Ara"] = ara;
        return View(liste);
    }

    public async Task<IActionResult> Detay(int id)
    {
        var i = User.Istekci();
        var hayvan = await _hayvanlar.Erisilebilir(i)
            .Include(h => h.Sahip)
            .Include(h => h.Asilar)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();   // yok ya da başkasının: ikisi de 404 (403 demek varlığını söylerdi)

        ViewData["Takvim"] = HayvanServisi.Takvim(hayvan.Id, hayvan.Ad, hayvan.Asilar);
        // Veteriner yalnızca KENDİ randevularını görür; sahibi ve Admin hepsini.
        ViewData["Randevular"] = await _db.Randevular
            .Where(r => r.EvcilHayvanId == id && (!i.Veteriner || i.Admin || r.Veteriner!.KullaniciId == i.KullaniciId))
            .Include(r => r.Hizmet).Include(r => r.Veteriner)
            .OrderByDescending(r => r.Baslangic)
            .ToListAsync();
        ViewData["DuzenleyebilirMi"] = i.Admin || hayvan.SahipId == i.KullaniciId;
        ViewData["Kilolar"] = await _hayvanlar.KiloGecmisiAsync(i, id) ?? [];
        return View(hayvan);
    }

    // Hayvanı yalnızca ÜYE kendi adına ekler (SahipId = giriş yapan kullanıcı).
    [Authorize(Roles = Tohum.Uye)]
    [HttpGet]
    public IActionResult Ekle() => View("Form", new HayvanVM { DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddYears(-1)) });

    [Authorize(Roles = Tohum.Uye)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(HayvanVM girdi)
    {
        var fotoHata = FotografServisi.Denetle(girdi.Fotograf);
        if (fotoHata is not null)
            ModelState.AddModelError(nameof(girdi.Fotograf), fotoHata);
        if (!ModelState.IsValid)
            return View("Form", girdi);

        var hayvan = new EvcilHayvan
        {
            Ad = girdi.Ad.Trim(), Tur = girdi.Tur, Irk = girdi.Irk?.Trim(),
            DogumTarihi = girdi.DogumTarihi!.Value, Kilo = girdi.Kilo!.Value,
            SahipId = User.Istekci().KullaniciId   // formdan DEĞİL, cookie'den
        };
        if (girdi.Fotograf is { Length: > 0 })
            hayvan.FotografYolu = await _fotograflar.KaydetAsync(girdi.Fotograf);

        // İlk kilo, kilo geçmişinin de ilk satırı olur
        hayvan.KiloOlcumleri.Add(new KiloOlcumu { Tarih = DateOnly.FromDateTime(DateTime.Today), Kilo = hayvan.Kilo, Not = "İlk kayıt" });
        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} kaydedildi.";
        return RedirectToAction(nameof(Detay), new { id = hayvan.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var hayvan = await _hayvanlar.DuzenlenebilirBulAsync(User.Istekci(), id);
        if (hayvan is null)
            return NotFound();
        return View("Form", HayvanVM.Kimden(hayvan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, HayvanVM girdi)
    {
        // POST'ta da sahiplik sorulur: GET'i kilitlemek yetmez, POST'u başka yerden gönderen olabilir.
        var hayvan = await _hayvanlar.DuzenlenebilirBulAsync(User.Istekci(), id);
        if (hayvan is null)
            return NotFound();

        var fotoHata = FotografServisi.Denetle(girdi.Fotograf);
        if (fotoHata is not null)
            ModelState.AddModelError(nameof(girdi.Fotograf), fotoHata);
        if (!ModelState.IsValid)
        {
            girdi.MevcutFotograf = hayvan.FotografYolu;
            return View("Form", girdi);
        }

        hayvan.Ad = girdi.Ad.Trim();
        hayvan.Tur = girdi.Tur;
        hayvan.Irk = girdi.Irk?.Trim();
        hayvan.DogumTarihi = girdi.DogumTarihi!.Value;
        // Kilo formdan değiştiyse bugünün ölçümü olarak geçmişe de yazılır: grafik ile alan tutarlı kalsın.
        if (hayvan.Kilo != girdi.Kilo!.Value)
        {
            _db.KiloOlcumleri.Add(new KiloOlcumu { EvcilHayvanId = hayvan.Id, Tarih = DateOnly.FromDateTime(DateTime.Today), Kilo = girdi.Kilo.Value });
            hayvan.Kilo = girdi.Kilo.Value;
        }

        if (girdi.Fotograf is { Length: > 0 })
        {
            _fotograflar.Sil(hayvan.FotografYolu);
            hayvan.FotografYolu = await _fotograflar.KaydetAsync(girdi.Fotograf);
        }
        else if (girdi.FotografKaldir)
        {
            _fotograflar.Sil(hayvan.FotografYolu);
            hayvan.FotografYolu = null;
        }

        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Bilgiler güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var hayvan = await _hayvanlar.DuzenlenebilirBulAsync(User.Istekci(), id);
        if (hayvan is null)
            return NotFound();
        ViewData["RandevuSayisi"] = await _db.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        ViewData["AsiSayisi"] = await _db.AsiKayitlari.CountAsync(a => a.EvcilHayvanId == id);
        return View(hayvan);
    }

    [HttpPost, ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var hayvan = await _hayvanlar.DuzenlenebilirBulAsync(User.Istekci(), id);
        if (hayvan is null)
            return NotFound();

        // Gelecekte onaylı/bekleyen randevusu olan hayvan silinmesin: önce iptal.
        var simdi = DateTime.Now;
        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id && r.Baslangic > simdi
                && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)))
        {
            TempData["Hata"] = $"{hayvan.Ad} için yaklaşan randevular var. Önce onları iptal edin.";
            return RedirectToAction(nameof(Detay), new { id });
        }

        _fotograflar.Sil(hayvan.FotografYolu);
        _db.EvcilHayvanlar.Remove(hayvan);   // aşı kayıtları ve geçmiş randevular Cascade ile silinir
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------
    // KİLO TAKİBİ — hayvanı GÖREBİLEN herkes (sahibi, ilgili hekim, Admin) ölçüm ekler.
    // Hekim muayenede tartar; sahip evde tartar.
    // ---------------------------------------------------------------
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KiloEkle(int id, KiloVM girdi)
    {
        var hayvan = await _hayvanlar.Erisilebilir(User.Istekci()).FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();
        if (!ModelState.IsValid)
        {
            // Form detay sayfasının içinde; hatayı TempData ile taşıyıp detaya dönüyoruz (PRG).
            TempData["Hata"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Detay), new { id });
        }

        _db.KiloOlcumleri.Add(new KiloOlcumu { EvcilHayvanId = id, Tarih = girdi.Tarih!.Value, Kilo = girdi.Kilo!.Value, Not = girdi.Not });
        await _db.SaveChangesAsync();
        await _hayvanlar.SonKiloyuGuncelleAsync(hayvan);   // geçmiş bir tarih girildiyse son kilo değişmez
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = $"{girdi.Kilo:0.##} kg ölçümü eklendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> KiloSil(int id, int olcumId)
    {
        var hayvan = await _hayvanlar.Erisilebilir(User.Istekci()).FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();
        // Ölçüm HEM bu hayvanın HEM bu Id olmalı: başka hayvanın ölçümü URL'den silinemesin.
        var olcum = await _db.KiloOlcumleri.FirstOrDefaultAsync(k => k.Id == olcumId && k.EvcilHayvanId == id);
        if (olcum is null)
            return NotFound();
        if (await _db.KiloOlcumleri.CountAsync(k => k.EvcilHayvanId == id) == 1)
        {
            TempData["Hata"] = "Son kalan ölçüm silinemez.";
            return RedirectToAction(nameof(Detay), new { id });
        }

        _db.KiloOlcumleri.Remove(olcum);
        await _db.SaveChangesAsync();
        await _hayvanlar.SonKiloyuGuncelleAsync(hayvan);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Ölçüm silindi.";
        return RedirectToAction(nameof(Detay), new { id });
    }
}
