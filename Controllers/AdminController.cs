using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

/// <summary>
/// ADMİN PANELİ. [Authorize(Roles = "Admin")] SINIFTA: bütün action'lar yönetici ister.
///   anonim → 302 /Hesap/Giris (challenge)     üye/veteriner → 302 /Hesap/Yasak (forbid)
/// </summary>
[Authorize(Roles = Tohum.Admin)]
public class AdminController : Controller
{
    private readonly VetKlinikContext _db;
    private readonly UserManager<Kullanici> _kullanicilar;

    public AdminController(VetKlinikContext db, UserManager<Kullanici> kullanicilar)
    {
        _db = db;
        _kullanicilar = kullanicilar;
    }

    // GET /Admin — özet sayılar (her biri ayrı, küçük bir SQL: COUNT, SUM … Hafta 11 bölüm 2.4)
    public async Task<IActionResult> Index()
    {
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);
        var ayBasi = new DateTime(bugun.Year, bugun.Month, 1);

        ViewData["HayvanSayisi"] = await _db.EvcilHayvanlar.CountAsync();
        ViewData["VeterinerSayisi"] = await _db.Veterinerler.CountAsync();
        ViewData["HizmetSayisi"] = await _db.Hizmetler.CountAsync();
        ViewData["UyeSayisi"] = (await _kullanicilar.GetUsersInRoleAsync(Tohum.Uye)).Count;
        ViewData["BekleyenSayisi"] = await _db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor);
        ViewData["BugunSayisi"] = await _db.Randevular.CountAsync(r => r.Baslangic >= bugun && r.Baslangic < yarin
            && (r.Durum == RandevuDurumu.Onaylandi || r.Durum == RandevuDurumu.Bekliyor));
        ViewData["AyCirosu"] = await _db.Randevular
            .Where(r => r.Durum == RandevuDurumu.Tamamlandi && r.Baslangic >= ayBasi)
            .SumAsync(r => r.Ucret);

        // Onay bekleyen ilk 8 randevu — panelden tek tıkla onay/ret
        ViewData["Bekleyenler"] = await _db.Randevular
            .Where(r => r.Durum == RandevuDurumu.Bekliyor)
            .OrderBy(r => r.Baslangic)
            .Take(8)
            .Include(r => r.EvcilHayvan).Include(r => r.Hizmet).Include(r => r.Veteriner)
            .ToListAsync();

        // Yaklaşan 30 günde dozu gelen aşılar (hatırlatma listesi)
        var bugunD = DateOnly.FromDateTime(bugun);
        var otuzGun = bugunD.AddDays(30);
        ViewData["YaklasanAsilar"] = await _db.AsiKayitlari
            .Where(a => a.SonrakiDozTarihi != null && a.SonrakiDozTarihi >= bugunD && a.SonrakiDozTarihi <= otuzGun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Include(a => a.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Take(10)
            .ToListAsync();
        return View();
    }

    // GET /Admin/Kullanicilar — kullanıcılar ve rolleri
    public async Task<IActionResult> Kullanicilar()
    {
        var kullanicilar = await _db.Users.OrderBy(u => u.Email).ToListAsync();

        // Rol adları: AspNetUserRoles ⨝ AspNetRoles — tek sorguda (döngüde GetRolesAsync = N+1)
        var roller = await (from ur in _db.UserRoles
                            join r in _db.Roles on ur.RoleId equals r.Id
                            select new { ur.UserId, r.Name })
                           .ToListAsync();
        ViewData["Roller"] = roller
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => string.Join(", ", g.Select(x => x.Name)));
        ViewData["HayvanSayilari"] = await _db.EvcilHayvanlar
            .GroupBy(h => h.SahipId)
            .Select(g => new { g.Key, Sayi = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Sayi);
        return View(kullanicilar);
    }

    // POST /Admin/YoneticiYetkisi — bir kullanıcıya Admin rolü ver / al
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> YoneticiYetkisi(string id, bool ver)
    {
        var k = await _kullanicilar.FindByIdAsync(id);
        if (k is null)
            return NotFound();
        if (k.Id == User.Istekci().KullaniciId)
        {
            TempData["Hata"] = "Kendi yönetici yetkinizi değiştiremezsiniz (panelde yönetici kalmazdı).";
            return RedirectToAction(nameof(Kullanicilar));
        }

        var sonuc = ver ? await _kullanicilar.AddToRoleAsync(k, Tohum.Admin)
                        : await _kullanicilar.RemoveFromRoleAsync(k, Tohum.Admin);
        if (!sonuc.Succeeded)
        {
            TempData["Hata"] = string.Join(" ", sonuc.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Kullanicilar));
        }

        // Rol claim'leri cookie'ye GİRİŞTE yazılır; cookie, girişteki durumun fotoğrafıdır (Hafta 12 bölüm 2.3).
        // SecurityStamp'i değiştirmek, kullanıcının eski cookie'sini bir sonraki doğrulamada geçersiz kılar.
        await _kullanicilar.UpdateSecurityStampAsync(k);
        TempData["Mesaj"] = $"{k.Email}: yönetici yetkisi {(ver ? "verildi" : "alındı")}. Değişiklik kullanıcının bir sonraki girişinde geçerli olur.";
        return RedirectToAction(nameof(Kullanicilar));
    }

    // POST /Admin/Kilit — hesabı kilitle / kilidi aç (lockout, Hafta 12 bölüm 3.4)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Kilit(string id, bool kilitle)
    {
        var k = await _kullanicilar.FindByIdAsync(id);
        if (k is null)
            return NotFound();
        if (k.Id == User.Istekci().KullaniciId)
        {
            TempData["Hata"] = "Kendi hesabınızı kilitleyemezsiniz.";
            return RedirectToAction(nameof(Kullanicilar));
        }

        await _kullanicilar.SetLockoutEnabledAsync(k, true);
        await _kullanicilar.SetLockoutEndDateAsync(k, kilitle ? DateTimeOffset.MaxValue : null);
        if (kilitle)
            await _kullanicilar.UpdateSecurityStampAsync(k);   // açık oturumu da düşür
        TempData["Mesaj"] = $"{k.Email} hesabı {(kilitle ? "kilitlendi; giriş yapamaz" : "açıldı")}.";
        return RedirectToAction(nameof(Kullanicilar));
    }

    // GET /Admin/Rapor — sayfa boş gelir; tabloyu ve grafikleri tarayıcı REST API'den kurar
    public IActionResult Rapor() => View();

    // GET /Admin/RaporCsv?baslangic=…&bitis=… — aynı raporu Excel'de açılan CSV dosyası olarak indir.
    // Veri API ile AYNI servisten gelir (RaporServisi), yalnızca biçim farklı: JSON yerine CSV.
    public async Task<IActionResult> RaporCsv(DateOnly? baslangic, DateOnly? bitis, [FromServices] RaporServisi rapor)
    {
        var veri = await rapor.HizmetRaporuAsync(baslangic, bitis);
        var tr = new System.Globalization.CultureInfo("tr-TR");

        // Türkçe Excel ayırıcı olarak ";" bekler (ondalık ayırıcı "," olduğu için).
        // Metin alanları tırnak içinde; içindeki tırnak ikilenir (CSV kuralı).
        static string Alan(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Hizmet;Randevu;Tamamlanan;Ciro (TL)");
        foreach (var s in veri.Satirlar)
            sb.AppendLine($"{Alan(s.Hizmet)};{s.RandevuSayisi};{s.TamamlananSayisi};{s.Ciro.ToString("0.00", tr)}");
        sb.AppendLine($"{Alan("TOPLAM")};{veri.ToplamRandevu};;{veri.ToplamCiro.ToString("0.00", tr)}");

        // UTF-8 BOM: Excel "ş, ğ, İ" harflerini ancak bu ön ekle doğru okur.
        var bayt = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        var ad = $"hizmet-raporu-{baslangic?.ToString("yyyyMMdd") ?? "bas"}-{bitis?.ToString("yyyyMMdd") ?? "son"}.csv";
        return File(bayt, "text/csv; charset=utf-8", ad);
    }
}
