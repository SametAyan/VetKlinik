using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Veteriner hekim CRUD + uzmanlık/hizmet seçimi (çoka-çok) + haftalık müsaitlik.
/// Liste ve detay herkese açık (hayvan sahibi hekimi seçerken görür); yönetim yalnızca Admin.
/// </summary>
public class VeterinerController : Controller
{
    private readonly VetKlinikContext _db;
    private readonly UserManager<Kullanici> _kullanicilar;

    public VeterinerController(VetKlinikContext db, UserManager<Kullanici> kullanicilar)
    {
        _db = db;
        _kullanicilar = kullanicilar;
    }

    // GET /Veteriner?uzmanlik=3 — uzmanlığa göre süzme (IQueryable'a koşullu Where, Hafta 11)
    public async Task<IActionResult> Index(int? uzmanlik)
    {
        IQueryable<Veteriner> sorgu = _db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler);
        if (uzmanlik is not null)
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Id == uzmanlik));

        ViewData["Uzmanliklar"] = new SelectList(await _db.Uzmanliklar.OrderBy(u => u.Ad).ToListAsync(), "Id", "Ad", uzmanlik);
        ViewData["SeciliUzmanlik"] = uzmanlik;
        return View(await sorgu.OrderBy(v => v.AdSoyad).ToListAsync());
    }

    public async Task<IActionResult> Detay(int id)
    {
        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .Include(v => v.Musaitlikler)
            .Include(v => v.Kullanici)
            .AsSplitQuery()   // üç koleksiyon tek JOIN'de çarpılmasın (Hafta 11 detay bölüm 5)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();
        return View(vet);
    }

    // ---------------------------------------------------------------
    // EKLE / DÜZENLE — Admin
    // ---------------------------------------------------------------
    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Ekle()
    {
        var vm = new VeterinerVM();
        await SecenekleriDoldur(vm);
        return View("Form", vm);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Ekle(VeterinerVM girdi)
    {
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(girdi);
            return View("Form", girdi);
        }

        var vet = new Veteriner
        {
            AdSoyad = girdi.AdSoyad.Trim(), Unvan = girdi.Unvan.Trim(), Telefon = girdi.Telefon, Hakkinda = girdi.Hakkinda,
            // Formdan gelen Id'ler veritabanında VAR MI? Yalnızca var olanlar bağlanır.
            Uzmanliklar = await _db.Uzmanliklar.Where(u => girdi.UzmanlikIdleri.Contains(u.Id)).ToListAsync(),
            Hizmetler = await _db.Hizmetler.Where(h => girdi.HizmetIdleri.Contains(h.Id)).ToListAsync()
        };

        if (!await HesapAcAsync(vet, girdi))
        {
            await SecenekleriDoldur(girdi);
            return View("Form", girdi);
        }

        _db.Veterinerler.Add(vet);
        await _db.SaveChangesAsync();   // ara tablolara (HizmetVeteriner, UzmanlikVeteriner) INSERT'i EF Core yazar
        TempData["Mesaj"] = $"{vet.AdSoyad} eklendi. Şimdi müsaitlik saatlerini tanımlayın.";
        return RedirectToAction(nameof(Musaitlik), new { id = vet.Id });
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();

        var vm = new VeterinerVM
        {
            AdSoyad = vet.AdSoyad, Unvan = vet.Unvan, Telefon = vet.Telefon, Hakkinda = vet.Hakkinda,
            UzmanlikIdleri = vet.Uzmanliklar.Select(u => u.Id).ToList(),
            HizmetIdleri = vet.Hizmetler.Select(h => h.Id).ToList(),
            MevcutHesap = vet.Kullanici?.Email
        };
        await SecenekleriDoldur(vm);
        return View("Form", vm);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, VeterinerVM girdi)
    {
        // Çoka-çok ilişkiyi değiştirmek için mevcut bağlar YÜKLÜ olmalı (Include):
        // yoksa EF Core var olan bağı bilmez ve aynı satırı ikinci kez eklemeye çalışır (Hafta 11 detay bölüm 1).
        var vet = await _db.Veterinerler
            .Include(v => v.Uzmanliklar).Include(v => v.Hizmetler).Include(v => v.Kullanici)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (vet is null)
            return NotFound();
        girdi.MevcutHesap = vet.Kullanici?.Email;
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldur(girdi);
            return View("Form", girdi);
        }

        vet.AdSoyad = girdi.AdSoyad.Trim();
        vet.Unvan = girdi.Unvan.Trim();
        vet.Telefon = girdi.Telefon;
        vet.Hakkinda = girdi.Hakkinda;

        vet.Uzmanliklar.Clear();
        vet.Uzmanliklar.AddRange(await _db.Uzmanliklar.Where(u => girdi.UzmanlikIdleri.Contains(u.Id)).ToListAsync());
        vet.Hizmetler.Clear();
        vet.Hizmetler.AddRange(await _db.Hizmetler.Where(h => girdi.HizmetIdleri.Contains(h.Id)).ToListAsync());

        if (vet.KullaniciId is null && !await HesapAcAsync(vet, girdi))
        {
            await SecenekleriDoldur(girdi);
            return View("Form", girdi);
        }

        await _db.SaveChangesAsync();   // ara tabloda: kalkanlar DELETE, eklenenler INSERT
        TempData["Mesaj"] = "Hekim bilgileri güncellendi.";
        return RedirectToAction(nameof(Detay), new { id });
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Sil(int id)
    {
        var vet = await _db.Veterinerler.FindAsync(id);
        if (vet is null)
            return NotFound();
        ViewData["RandevuSayisi"] = await _db.Randevular.CountAsync(r => r.VeterinerId == id);
        return View(vet);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost, ActionName("Sil")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SilOnay(int id)
    {
        var vet = await _db.Veterinerler.FindAsync(id);
        if (vet is null)
            return NotFound();
        if (await _db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = "Bu hekimin randevu geçmişi var; silinemez. (Hasta kayıtları korunmalı.)";
            return RedirectToAction(nameof(Detay), new { id });
        }

        // Hekimin giriş hesabı da silinir; müsaitlik satırları Cascade ile gider.
        var hesapId = vet.KullaniciId;
        _db.Veterinerler.Remove(vet);
        await _db.SaveChangesAsync();
        if (hesapId is not null && await _kullanicilar.FindByIdAsync(hesapId) is { } hesap)
            await _kullanicilar.DeleteAsync(hesap);

        TempData["Mesaj"] = $"{vet.AdSoyad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------
    // MÜSAİTLİK — hekimin haftalık çalışma aralıkları
    // Admin herkesinkini, Veteriner YALNIZCA KENDİSİNİNKİNİ düzenler.
    // Rol kontrolü ([Authorize(Roles)]) "veteriner misin?" diye sorar; "bu SENİN kaydın mı?"
    // sorusunu yalnızca sorgu sorabilir (IDOR, Hafta 12 bölüm 5.4).
    // ---------------------------------------------------------------

    // Hekimin kendisi ya da Admin değilse null → 404 (başkasının kaydı "yok" sayılır)
    private Task<Veteriner?> MusaitlikIcinBulAsync(int id)
    {
        var i = User.Istekci();
        return _db.Veterinerler
            .Include(v => v.Musaitlikler)
            .FirstOrDefaultAsync(v => v.Id == id && (i.Admin || v.KullaniciId == i.KullaniciId));
    }

    // GET /Veteriner/Musaitligim — hekimin menüdeki bağlantısı: kendi kaydına yönlendirir
    [Authorize(Roles = Tohum.Veteriner)]
    public async Task<IActionResult> Musaitligim()
    {
        var benimId = User.Istekci().KullaniciId;
        var vetId = await _db.Veterinerler.Where(v => v.KullaniciId == benimId).Select(v => (int?)v.Id).FirstOrDefaultAsync();
        return vetId is null ? NotFound() : RedirectToAction(nameof(Musaitlik), new { id = vetId });
    }

    [Authorize(Roles = $"{Tohum.Admin},{Tohum.Veteriner}")]
    [HttpGet]
    public async Task<IActionResult> Musaitlik(int id)
    {
        var vet = await MusaitlikIcinBulAsync(id);
        if (vet is null)
            return NotFound();
        ViewData["Vet"] = vet;
        ViewData["Klinik"] = await _db.CalismaSaatleri.ToListAsync();
        return View(new MusaitlikVM());
    }

    [Authorize(Roles = $"{Tohum.Admin},{Tohum.Veteriner}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Musaitlik(int id, MusaitlikVM girdi)
    {
        var vet = await MusaitlikIcinBulAsync(id);
        if (vet is null)
            return NotFound();

        if (ModelState.IsValid)
        {
            var gun = girdi.Gun!.Value;
            var bas = girdi.Baslangic!.Value;
            var bit = girdi.Bitis!.Value;
            var klinik = await _db.CalismaSaatleri.FirstOrDefaultAsync(c => c.Gun == gun);

            // İş kuralları: klinik saatleri dışına taşmasın, aynı gün başka aralıkla kesişmesin.
            if (klinik is null || klinik.Kapali)
                ModelState.AddModelError(nameof(girdi.Gun), $"Klinik {RandevuServisi.GunAdi(gun)} günleri kapalı.");
            else if (bas < klinik.Acilis || bit > klinik.Kapanis)
                ModelState.AddModelError(nameof(girdi.Baslangic),
                    $"Klinik {RandevuServisi.GunAdi(gun)} günleri {klinik.Acilis:HH\\:mm}–{klinik.Kapanis:HH\\:mm} arası açık.");
            else if (vet.Musaitlikler.Any(m => m.Gun == gun && bas < m.Bitis && m.Baslangic < bit))
                ModelState.AddModelError(nameof(girdi.Baslangic), "Bu aralık hekimin aynı gündeki başka bir aralığıyla kesişiyor.");
        }

        if (!ModelState.IsValid)
        {
            ViewData["Vet"] = vet;
            ViewData["Klinik"] = await _db.CalismaSaatleri.ToListAsync();
            return View(girdi);
        }

        vet.Musaitlikler.Add(new Musaitlik { Gun = girdi.Gun!.Value, Baslangic = girdi.Baslangic!.Value, Bitis = girdi.Bitis!.Value });
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Müsaitlik aralığı eklendi.";
        return RedirectToAction(nameof(Musaitlik), new { id });
    }

    [Authorize(Roles = $"{Tohum.Admin},{Tohum.Veteriner}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id, int musaitlikId)
    {
        if (await MusaitlikIcinBulAsync(id) is null)
            return NotFound();
        // Satır HEM bu hekime ait HEM bu Id olmalı: başka hekimin satırı URL'den silinemesin.
        var m = await _db.Musaitlikler.FirstOrDefaultAsync(x => x.Id == musaitlikId && x.VeterinerId == id);
        if (m is null)
            return NotFound();
        _db.Musaitlikler.Remove(m);
        await _db.SaveChangesAsync();
        TempData["Mesaj"] = "Müsaitlik aralığı silindi. (Mevcut randevular etkilenmez.)";
        return RedirectToAction(nameof(Musaitlik), new { id });
    }

    // ---------------------------------------------------------------
    private async Task SecenekleriDoldur(VeterinerVM vm)
    {
        vm.TumUzmanliklar = await _db.Uzmanliklar.OrderBy(u => u.Ad)
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString())).ToListAsync();
        vm.TumHizmetler = await _db.Hizmetler.OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad, h.Id.ToString())).ToListAsync();
    }

    /// <summary>Formda e-posta + parola yazıldıysa hekime Veteriner rolünde bir giriş hesabı açar.</summary>
    private async Task<bool> HesapAcAsync(Veteriner vet, VeterinerVM girdi)
    {
        if (string.IsNullOrWhiteSpace(girdi.HesapEposta) || string.IsNullOrWhiteSpace(girdi.HesapParola))
            return true;   // hesap istenmedi

        var hesap = new Kullanici { UserName = girdi.HesapEposta, Email = girdi.HesapEposta, AdSoyad = vet.AdSoyad, EmailConfirmed = true };
        var sonuc = await _kullanicilar.CreateAsync(hesap, girdi.HesapParola);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(nameof(girdi.HesapEposta), hata.Description);
            return false;
        }
        await _kullanicilar.AddToRoleAsync(hesap, Tohum.Veteriner);
        vet.KullaniciId = hesap.Id;
        return true;
    }
}
