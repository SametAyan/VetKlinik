using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Kayıt, giriş, çıkış (Hafta 12 ders notu bölüm 4).
///   UserManager   → kullanıcı işleri (veritabanı): oluştur, role ekle
///   SignInManager → oturum işleri (cookie): parolayı dene, cookie ver/sil
/// </summary>
public class HesapController : Controller
{
    private readonly UserManager<Kullanici> _kullanicilar;
    private readonly SignInManager<Kullanici> _oturum;

    public HesapController(UserManager<Kullanici> kullanicilar, SignInManager<Kullanici> oturum)
    {
        _kullanicilar = kullanicilar;
        _oturum = oturum;
    }

    [HttpGet]
    public IActionResult Kayit() => View(new KayitVM());

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("giris")]
    public async Task<IActionResult> Kayit(KayitVM girdi)
    {
        if (!ModelState.IsValid)
            return View(girdi);

        var kullanici = new Kullanici { UserName = girdi.Eposta, Email = girdi.Eposta, AdSoyad = girdi.AdSoyad.Trim() };
        var sonuc = await _kullanicilar.CreateAsync(kullanici, girdi.Parola);   // hash + salt + INSERT
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError("", hata.Description);
            return View(girdi);
        }

        // Kayıt olan herkes ÜYE (hayvan sahibi) olur. Admin ve Veteriner rollerini yalnızca Admin verir.
        await _kullanicilar.AddToRoleAsync(kullanici, Tohum.Uye);
        await _oturum.SignInAsync(kullanici, isPersistent: false);
        TempData["Mesaj"] = "Hoş geldiniz! Şimdi evcil hayvanınızı ekleyebilirsiniz.";
        return RedirectToAction("Ekle", "Hayvan");
    }

    [HttpGet]
    public IActionResult Giris(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new GirisVM());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("giris")]   // dakikada 10 deneme / IP (Program.cs)
    public async Task<IActionResult> Giris(GirisVM girdi, string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(girdi);

        // lockoutOnFailure: true → 5 yanlış denemede hesap 5 dakika kilitlenir.
        var sonuc = await _oturum.PasswordSignInAsync(girdi.Eposta, girdi.Parola, girdi.BeniHatirla, lockoutOnFailure: true);
        if (sonuc.Succeeded)
        {
            // Open redirect'e karşı: yalnızca KENDİ sitemizin adresine dön (Hafta 12 bölüm 4.3).
            if (Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl!);
            return RedirectToAction("Index", "Home");
        }
        if (sonuc.IsLockedOut)
        {
            ModelState.AddModelError("", "Hesap kilitli. Çok sayıda yanlış deneme yaptıysanız birkaç dakika sonra yeniden deneyin; değilse klinikle iletişime geçin.");
            return View(girdi);
        }
        // Hangisinin yanlış olduğunu söylemeyiz: kayıtlı e-postalar denemeyle bulunamasın.
        ModelState.AddModelError("", "E-posta ya da parola yanlış.");
        return View(girdi);
    }

    // Çıkış POST'tur: GET olsaydı başka bir site <img src="/Hesap/Cikis"> ile kullanıcıyı çıkarabilirdi (CSRF).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cikis()
    {
        await _oturum.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    // ---------------------------------------------------------------
    // PROFİL ve PAROLA — kullanıcı yalnızca KENDİ hesabını değiştirir:
    // hesap GetUserAsync(User) ile cookie'den bulunur, formda Id YOK.
    // ---------------------------------------------------------------
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Profil()
    {
        var kullanici = await _kullanicilar.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();
        return View(await ProfilVMAsync(kullanici));
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Profil(ProfilVM girdi)
    {
        var kullanici = await _kullanicilar.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();
        if (!ModelState.IsValid)
        {
            var vm = await ProfilVMAsync(kullanici);
            vm.AdSoyad = girdi.AdSoyad;
            return View(vm);
        }

        kullanici.AdSoyad = girdi.AdSoyad.Trim();
        await _kullanicilar.UpdateAsync(kullanici);
        TempData["Mesaj"] = "Profil güncellendi.";
        return RedirectToAction(nameof(Profil));
    }

    [Authorize]
    [HttpGet]
    public IActionResult ParolaDegistir() => View(new ParolaVM());

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ParolaDegistir(ParolaVM girdi)
    {
        if (!ModelState.IsValid)
            return View(girdi);
        var kullanici = await _kullanicilar.GetUserAsync(User);
        if (kullanici is null)
            return NotFound();

        // Identity önce mevcut parolanın hash'ini doğrular, sonra yenisini hash'leyip yazar
        // ve SecurityStamp'i değiştirir: başka tarayıcılardaki eski oturumlar düşer.
        var sonuc = await _kullanicilar.ChangePasswordAsync(kullanici, girdi.MevcutParola, girdi.YeniParola);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(hata.Code == "PasswordMismatch" ? nameof(girdi.MevcutParola) : "", hata.Description);
            return View(girdi);
        }
        await _oturum.RefreshSignInAsync(kullanici);   // bu tarayıcının oturumu yeni damgayla devam etsin
        TempData["Mesaj"] = "Parolanız değiştirildi.";
        return RedirectToAction(nameof(Profil));
    }

    private async Task<ProfilVM> ProfilVMAsync(Kullanici k) => new()
    {
        AdSoyad = k.AdSoyad,
        Eposta = k.Email ?? "",
        Roller = string.Join(", ", await _kullanicilar.GetRolesAsync(k))
    };

    public IActionResult Yasak(string? returnUrl)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }
}
