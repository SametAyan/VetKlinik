using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;
using VetKlinik.ViewModels;

namespace VetKlinik.Controllers;

/// <summary>
/// Randevu sayfaları. İş kurallarının hiçbiri burada değil: hepsi RandevuServisi'nde.
/// Bu controller yalnızca formu okur, servisi çağırır, sonucu gösterir (Hafta 2: ince controller).
///
///   Üye       → randevu al, kendi randevularını gör, iptal et
///   Veteriner → kendi randevularını gör, onayla / reddet, muayene notu yaz
///   Admin     → hepsini gör, onayla / reddet, düzenle, sil
/// </summary>
[Authorize]
public class RandevuController : Controller
{
    private const int SayfaBoyu = 10;

    private readonly VetKlinikContext _db;
    private readonly RandevuServisi _randevular;

    public RandevuController(VetKlinikContext db, RandevuServisi randevular)
    {
        _db = db;
        _randevular = randevular;
    }

    // GET /Randevu?kapsam=gelecek&durum=Bekliyor&sayfa=2
    public async Task<IActionResult> Index(RandevuDurumu? durum, string kapsam = "gelecek", int sayfa = 1)
    {
        var i = User.Istekci();
        var sorgu = _randevular.Erisilebilir(i);   // ← yetki süzgeci; aşağıdaki her şey bunun üstüne

        var bugun = DateTime.Today;
        sorgu = kapsam switch
        {
            "gecmis" => sorgu.Where(r => r.Baslangic < bugun),
            "hepsi" => sorgu,
            _ => sorgu.Where(r => r.Baslangic >= bugun)
        };
        if (durum is not null)
            sorgu = sorgu.Where(r => r.Durum == durum);

        // Geleceği en yakından, geçmişi en yeniden sırala. Sayfalama VERİTABANINDA (Skip/Take → LIMIT/OFFSET).
        sorgu = kapsam == "gelecek" ? sorgu.OrderBy(r => r.Baslangic) : sorgu.OrderByDescending(r => r.Baslangic);

        var vm = new RandevuListeVM { Durum = durum, Kapsam = kapsam };
        vm.Toplam = await sorgu.CountAsync();
        vm.ToplamSayfa = Math.Max(1, (int)Math.Ceiling(vm.Toplam / (double)SayfaBoyu));
        vm.Sayfa = Math.Clamp(sayfa, 1, vm.ToplamSayfa);
        vm.BekleyenSayisi = await _randevular.Erisilebilir(i).CountAsync(r => r.Durum == RandevuDurumu.Bekliyor);

        // Projeksiyon: yalnızca tablonun göstereceği alanlar; JOIN'leri EF Core kurar, N+1 yok.
        vm.Randevular = await sorgu
            .Skip((vm.Sayfa - 1) * SayfaBoyu)
            .Take(SayfaBoyu)
            .Select(r => new RandevuSatiriVM
            {
                Id = r.Id, Baslangic = r.Baslangic, SureDakika = r.SureDakika, Ucret = r.Ucret, Durum = r.Durum,
                HayvanId = r.EvcilHayvanId, Hayvan = r.EvcilHayvan!.Ad, Tur = r.EvcilHayvan.Tur,
                Sahip = r.EvcilHayvan.Sahip!.AdSoyad, Hizmet = r.Hizmet!.Ad, Veteriner = r.Veteriner!.AdSoyad,
                NotVar = r.MuayeneNotu != null
            })
            .ToListAsync();
        return View(vm);
    }

    public async Task<IActionResult> Detay(int id)
    {
        var r = await _randevular.Erisilebilir(User.Istekci())
            .Include(x => x.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(x => x.Hizmet)
            .Include(x => x.Veteriner)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();   // başkasının randevusu da 404
        return View(r);
    }

    // ---------------------------------------------------------------
    // TAKVİM — hekimin haftalık görünümü. Veteriner yalnızca KENDİ takvimini görür;
    // Admin hekim seçebilir. GET /Randevu/Takvim?hafta=2026-12-21&veterinerId=2
    // ---------------------------------------------------------------
    [Authorize(Roles = $"{Tohum.Veteriner},{Tohum.Admin}")]
    public async Task<IActionResult> Takvim(DateOnly? hafta, int? veterinerId)
    {
        var i = User.Istekci();

        // Veteriner için veterinerId parametresi YOK SAYILIR: hekim kimliği cookie'den bulunur.
        // Böylece hekim adres çubuğuna başka bir Id yazarak meslektaşının takvimini açamaz.
        int? vetId = i.Admin
            ? veterinerId ?? await _db.Veterinerler.OrderBy(v => v.AdSoyad).Select(v => (int?)v.Id).FirstOrDefaultAsync()
            : await _db.Veterinerler.Where(v => v.KullaniciId == i.KullaniciId).Select(v => (int?)v.Id).FirstOrDefaultAsync();
        if (vetId is null)
            return NotFound();
        var vet = await _db.Veterinerler.Include(v => v.Musaitlikler).FirstOrDefaultAsync(v => v.Id == vetId);
        if (vet is null)
            return NotFound();

        // Haftanın Pazartesi'si: DayOfWeek'te Pazar = 0, bu yüzden (gün + 6) % 7 geri git
        var gun = hafta ?? DateOnly.FromDateTime(DateTime.Today);
        var pazartesi = gun.AddDays(-(((int)gun.DayOfWeek + 6) % 7));
        var bas = pazartesi.ToDateTime(TimeOnly.MinValue);
        var son = bas.AddDays(7);

        // Haftanın bütün randevuları TEK sorguda (her gün için ayrı sorgu = N+1)
        var randevular = await _db.Randevular
            .Where(r => r.VeterinerId == vet.Id && r.Baslangic >= bas && r.Baslangic < son && r.Durum != RandevuDurumu.IptalEdildi)
            .OrderBy(r => r.Baslangic)
            .Select(r => new RandevuSatiriVM
            {
                Id = r.Id, Baslangic = r.Baslangic, SureDakika = r.SureDakika, Ucret = r.Ucret, Durum = r.Durum,
                HayvanId = r.EvcilHayvanId, Hayvan = r.EvcilHayvan!.Ad, Tur = r.EvcilHayvan.Tur,
                Sahip = r.EvcilHayvan.Sahip!.AdSoyad, Hizmet = r.Hizmet!.Ad, Veteriner = vet.AdSoyad,
                NotVar = r.MuayeneNotu != null
            })
            .ToListAsync();
        var klinik = await _db.CalismaSaatleri.ToListAsync();

        var vm = new TakvimVM { HaftaBasi = pazartesi, VeterinerId = vet.Id, VeterinerAdi = vet.AdSoyad };
        for (var g = 0; g < 7; g++)
        {
            var tarih = pazartesi.AddDays(g);
            vm.Gunler.Add(new TakvimGunuVM
            {
                Tarih = tarih,
                KlinikKapali = klinik.FirstOrDefault(c => c.Gun == tarih.DayOfWeek)?.Kapali ?? true,
                Araliklar = vet.Musaitlikler.Where(m => m.Gun == tarih.DayOfWeek).OrderBy(m => m.Baslangic)
                    .Select(m => $"{m.Baslangic:HH\\:mm}–{m.Bitis:HH\\:mm}").ToList(),
                Randevular = randevular.Where(r => DateOnly.FromDateTime(r.Baslangic) == tarih).ToList()
            });
        }
        if (i.Admin)
            vm.Veterinerler = await _db.Veterinerler.OrderBy(v => v.AdSoyad)
                .Select(v => new SelectListItem(v.AdSoyad, v.Id.ToString(), v.Id == vet.Id)).ToListAsync();
        return View(vm);
    }

    // ---------------------------------------------------------------
    // RANDEVU AL — saat listesi tarayıcıda /api/musaitlik'ten (REST API) gelir
    // ---------------------------------------------------------------
    [Authorize(Roles = $"{Tohum.Uye},{Tohum.Admin}")]
    [HttpGet]
    public async Task<IActionResult> Al(int? hayvanId, int? hizmetId)
    {
        var vm = new RandevuAlVM { EvcilHayvanId = hayvanId, HizmetId = hizmetId, Tarih = SonrakiAcikGun() };
        await SecenekleriDoldur(vm);
        if (vm.Hayvanlar.Count == 0)
        {
            TempData["Hata"] = "Randevu almak için önce bir evcil hayvan ekleyin.";
            return RedirectToAction("Ekle", "Hayvan");
        }
        return View(vm);
    }

    [Authorize(Roles = $"{Tohum.Uye},{Tohum.Admin}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Al(RandevuAlVM girdi)
    {
        if (ModelState.IsValid)
        {
            // Tarayıcıda seçilen saat bir KOLAYLIKTI. Sunucu aynı kuralları baştan denetler.
            var sonuc = await _randevular.OlusturAsync(User.Istekci(), new RandevuYazDto
            {
                EvcilHayvanId = girdi.EvcilHayvanId!.Value,
                HizmetId = girdi.HizmetId!.Value,
                VeterinerId = girdi.VeterinerId!.Value,
                Baslangic = girdi.Baslangic(),
                SahipNotu = girdi.SahipNotu
            });
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Randevu talebiniz alındı. Durumu: Bekliyor — hekim onayladığında burada göreceksiniz.";
                return RedirectToAction(nameof(Detay), new { id = sonuc.Deger!.Id });
            }
            // Çakışma: kullanıcıyı NEDENİYLE uyar (ödev şartı)
            ModelState.AddModelError("", sonuc.Hata!);
        }
        await SecenekleriDoldur(girdi);
        return View(girdi);
    }

    // GET /Randevu/TakvimeEkle/5 — randevuyu .ics dosyası olarak indir (telefon, Outlook, Google Takvim açar).
    // iCalendar (RFC 5545) düz metin bir biçimdir. Yetki süzgeci burada da: başkasının randevusu 404.
    public async Task<IActionResult> TakvimeEkle(int id)
    {
        var r = await _randevular.Erisilebilir(User.Istekci())
            .Include(x => x.EvcilHayvan).Include(x => x.Hizmet).Include(x => x.Veteriner)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();

        // ICS'te virgül, noktalı virgül ve ters bölü kaçışlanır; satırlar CRLF ile biter.
        static string K(string? s) => (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");
        const string Bicim = "yyyyMMdd'T'HHmmss";   // yerel saat (Türkiye)
        var satirlar = new[]
        {
            "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//VetKlinik//TR", "CALSCALE:GREGORIAN",
            "BEGIN:VEVENT",
            $"UID:randevu-{r.Id}@vetklinik",
            $"DTSTAMP:{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}",
            $"DTSTART:{r.Baslangic.ToString(Bicim)}",
            $"DTEND:{r.Bitis.ToString(Bicim)}",
            $"SUMMARY:{K($"{r.EvcilHayvan?.Ad} — {r.Hizmet?.Ad}")}",
            $"DESCRIPTION:{K($"Veteriner: {r.Veteriner?.AdSoyad}. Durum: {r.Durum}. Ücret: {r.Ucret:N2} TL")}",
            "BEGIN:VALARM", "TRIGGER:-PT1H", "ACTION:DISPLAY", "DESCRIPTION:Veteriner randevusu", "END:VALARM",
            "END:VEVENT", "END:VCALENDAR"
        };
        var metin = string.Join("\r\n", satirlar) + "\r\n";
        return File(System.Text.Encoding.UTF8.GetBytes(metin), "text/calendar; charset=utf-8", $"randevu-{r.Id}.ics");
    }

    // ---------------------------------------------------------------
    // ONAY / RET / NOT / İPTAL — servis "kim, hangi durumda" kurallarını uygular
    // ---------------------------------------------------------------
    [Authorize(Roles = $"{Tohum.Veteriner},{Tohum.Admin}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Onayla(int id, string? donus)
    {
        Bildir(await _randevular.OnaylaAsync(User.Istekci(), id), "Randevu onaylandı.");
        return Geri(donus, id);
    }

    [Authorize(Roles = $"{Tohum.Veteriner},{Tohum.Admin}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reddet(int id, string? neden, string? donus)
    {
        Bildir(await _randevular.ReddetAsync(User.Istekci(), id, neden), "Randevu reddedildi.");
        return Geri(donus, id);
    }

    [Authorize(Roles = $"{Tohum.Veteriner},{Tohum.Admin}")]
    [HttpGet]
    public async Task<IActionResult> Not(int id)
    {
        var r = await _randevular.Erisilebilir(User.Istekci())
            .Include(x => x.EvcilHayvan).Include(x => x.Hizmet).Include(x => x.Veteriner)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        ViewData["Randevu"] = r;
        return View(new MuayeneNotuVM { MuayeneNotu = r.MuayeneNotu ?? "" });
    }

    [Authorize(Roles = $"{Tohum.Veteriner},{Tohum.Admin}")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Not(int id, MuayeneNotuVM girdi)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.MuayeneNotuYazAsync(User.Istekci(), id, girdi.MuayeneNotu);
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Muayene notu kaydedildi; randevu tamamlandı.";
                return RedirectToAction(nameof(Detay), new { id });
            }
            ModelState.AddModelError("", sonuc.Hata!);
        }
        var r = await _randevular.Erisilebilir(User.Istekci())
            .Include(x => x.EvcilHayvan).Include(x => x.Hizmet).Include(x => x.Veteriner)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        ViewData["Randevu"] = r;
        return View(girdi);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Iptal(int id)
    {
        Bildir(await _randevular.IptalAsync(User.Istekci(), id), "Randevu iptal edildi.");
        return RedirectToAction(nameof(Detay), new { id });
    }

    // ---------------------------------------------------------------
    // DÜZENLE / SİL — yalnızca Admin
    // ---------------------------------------------------------------
    [Authorize(Roles = Tohum.Admin)]
    [HttpGet]
    public async Task<IActionResult> Duzenle(int id)
    {
        var r = await _db.Randevular.Include(x => x.EvcilHayvan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        var vm = new RandevuDuzenleVM
        {
            VeterinerId = r.VeterinerId, HizmetId = r.HizmetId,
            Tarih = DateOnly.FromDateTime(r.Baslangic), Saat = TimeOnly.FromDateTime(r.Baslangic)
        };
        await DuzenleSecenekleri(vm, r);
        return View(vm);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Duzenle(int id, RandevuDuzenleVM girdi)
    {
        var r = await _db.Randevular.Include(x => x.EvcilHayvan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.GuncelleAsync(User.Istekci(), id,
                girdi.VeterinerId!.Value, girdi.HizmetId!.Value, girdi.Tarih!.Value.ToDateTime(girdi.Saat!.Value));
            if (sonuc.Basarili)
            {
                TempData["Mesaj"] = "Randevu güncellendi.";
                return RedirectToAction(nameof(Detay), new { id });
            }
            ModelState.AddModelError("", sonuc.Hata!);
        }
        await DuzenleSecenekleri(girdi, r);
        return View(girdi);
    }

    [Authorize(Roles = Tohum.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Sil(int id)
    {
        var sonuc = await _randevular.SilAsync(User.Istekci(), id);
        Bildir(sonuc, "Randevu silindi.");
        return sonuc.Basarili ? RedirectToAction(nameof(Index), new { kapsam = "hepsi" }) : RedirectToAction(nameof(Detay), new { id });
    }

    // ---------------------------------------------------------------
    private void Bildir(IslemSonucu sonuc, string basariMesaji)
    {
        if (sonuc.Basarili) TempData["Mesaj"] = basariMesaji;
        else TempData["Hata"] = sonuc.Hata;
    }

    // Listeden yapılan onay listeye, detaydan yapılan detaya döner. Yalnızca yerel adres (open redirect'e karşı).
    private IActionResult Geri(string? donus, int id) =>
        Url.IsLocalUrl(donus) ? LocalRedirect(donus!) : RedirectToAction(nameof(Detay), new { id });

    private async Task SecenekleriDoldur(RandevuAlVM vm)
    {
        var i = User.Istekci();
        // Üye YALNIZCA kendi hayvanlarını seçebilir; Admin herkesinkini (sahibiyle birlikte).
        vm.Hayvanlar = await _db.EvcilHayvanlar
            .Where(h => i.Admin || h.SahipId == i.KullaniciId)
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(i.Admin ? h.Ad + " (" + h.Sahip!.AdSoyad + ")" : h.Ad + " · " + h.Tur, h.Id.ToString()))
            .ToListAsync();
        vm.Hizmetler = await _db.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad + " — " + h.SureDakika + " dk", h.Id.ToString()))
            .ToListAsync();
    }

    private async Task DuzenleSecenekleri(RandevuDuzenleVM vm, Randevu r)
    {
        vm.Ozet = $"#{r.Id} · {r.EvcilHayvan?.Ad} · şu an: {r.Baslangic:dd.MM.yyyy HH:mm} · {r.Durum}";
        vm.Veterinerler = await _db.Veterinerler.OrderBy(v => v.AdSoyad)
            .Select(v => new SelectListItem(v.AdSoyad, v.Id.ToString())).ToListAsync();
        vm.Hizmetler = await _db.Hizmetler.OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad + " — " + h.SureDakika + " dk", h.Id.ToString())).ToListAsync();
    }

    private static DateOnly SonrakiAcikGun()
    {
        var t = DateTime.Today.AddDays(1);
        if (t.DayOfWeek == DayOfWeek.Sunday) t = t.AddDays(1);
        return DateOnly.FromDateTime(t);
    }
}
