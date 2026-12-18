using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

/// <summary>
/// Uygulama açılırken çalışan tohum (Hafta 12 ders notu bölüm 5.2).
///
/// Neden HasData değil? Kullanıcı parolasının hash'i her seferinde farklı çıkar (salt);
/// onu UserManager üretir, migration'a sabit satır olarak yazılamaz. Hayvanlar ve randevular
/// da bir kullanıcıya (SahipId) bağlı olduğu için burada oluşur. Hepsi "yoksa ekle": ikinci
/// açılışta hiçbir şeye dokunmaz.
///
/// ⚠️ Parolalar appsettings.Development.json'dan gelir. Admin parolasını ("sau") ödev
///    metni belirliyor; gerçek bir uygulamada yönetici parolası depoya yazılmaz.
/// </summary>
public static class Tohum
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";
    public static readonly string[] Roller = [Admin, Veteriner, Uye];

    public static async Task TohumlaAsync(IServiceProvider servisler, IConfiguration ayarlar)
    {
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<VetKlinikContext>();

        // Migration hiç üretilmemişse ya da uygulanmamışsa AspNetRoles tablosu yoktur;
        // sorgular "no such table" ile düşerdi. Uyarı yazıp uygulamanın açılmasına izin veriyoruz.
        if (!db.Database.GetMigrations().Any())
        {
            Console.WriteLine("⚠ Projede migration yok: önce Add-Migration Ilk, sonra Update-Database çalıştırın.");
            return;
        }
        if ((await db.Database.GetPendingMigrationsAsync()).Any())
        {
            Console.WriteLine("⚠ Uygulanmamış migration var: roller ve demo veriler oluşturulmadı. Update-Database çalıştırın.");
            return;
        }

        var roller = kapsam.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in Roller)
            if (!await roller.RoleExistsAsync(rol))
                await roller.CreateAsync(new IdentityRole(rol));

        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();

        // ---- Admin (ödev: ogrencinumarasi@sakarya.edu.tr / sau) ----
        var adminEposta = ayarlar["Tohum:AdminEposta"];
        var adminParola = ayarlar["Tohum:AdminParola"];
        if (!string.IsNullOrEmpty(adminEposta) && !string.IsNullOrEmpty(adminParola))
            await KullaniciAsync(kullanicilar, adminEposta, "Klinik Yöneticisi", adminParola, Admin);

        // Demo hesaplar yalnızca parola tanımlıysa (Development) oluşur.
        var demoParola = ayarlar["Tohum:DemoParola"];
        if (string.IsNullOrEmpty(demoParola))
            return;

        // ---- Veteriner hesapları: HasData'daki hekim kayıtlarına bağlanır ----
        string[] vetEpostalari = ["elif.yildiz@vetklinik.test", "mehmet.kaya@vetklinik.test", "zeynep.arslan@vetklinik.test"];
        for (var i = 0; i < vetEpostalari.Length; i++)
        {
            var vet = await db.Veterinerler.FindAsync(i + 1);
            if (vet is null || vet.KullaniciId is not null)
                continue;
            var hesap = await KullaniciAsync(kullanicilar, vetEpostalari[i], vet.AdSoyad, demoParola, Veteriner);
            if (hesap is not null)
            {
                vet.KullaniciId = hesap.Id;
                await db.SaveChangesAsync();
            }
        }

        // ---- İki hayvan sahibi: IDOR denemesi için iki ayrı üye gerekir ----
        var ayse = await KullaniciAsync(kullanicilar, "ayse@vetklinik.test", "Ayşe Demir", demoParola, Uye);
        var can = await KullaniciAsync(kullanicilar, "can@vetklinik.test", "Can Öztürk", demoParola, Uye);
        if (ayse is null || can is null || await db.EvcilHayvanlar.AnyAsync())
            return;

        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var pamuk = new EvcilHayvan
        {
            Ad = "Pamuk", Tur = "Kedi", Irk = "Tekir", Kilo = 4.2m,
            DogumTarihi = bugun.AddYears(-3).AddMonths(-2), SahipId = ayse.Id,
            Asilar =
            [
                new AsiKaydi { AsiAdi = "Karma Aşı",          YapildigiTarih = bugun.AddMonths(-11), SonrakiDozTarihi = bugun.AddDays(20) },
                new AsiKaydi { AsiAdi = "Kuduz Aşısı",        YapildigiTarih = bugun.AddMonths(-5),  SonrakiDozTarihi = bugun.AddMonths(7) },
                new AsiKaydi { AsiAdi = "İç Parazit",         YapildigiTarih = bugun.AddMonths(-2),  SonrakiDozTarihi = bugun.AddMonths(1) },
                new AsiKaydi { AsiAdi = "Lösemi (FeLV)",      YapildigiTarih = bugun.AddYears(-2),   SonrakiDozTarihi = null, Not = "Tek doz" }
            ]
        };
        var karabas = new EvcilHayvan
        {
            Ad = "Karabaş", Tur = "Köpek", Irk = "Kangal", Kilo = 38.5m,
            DogumTarihi = bugun.AddYears(-5), SahipId = ayse.Id,
            Asilar =
            [
                new AsiKaydi { AsiAdi = "Karma Aşı (DHPPi+L)", YapildigiTarih = bugun.AddMonths(-13), SonrakiDozTarihi = bugun.AddMonths(-1), Not = "Gecikmiş doz" },
                new AsiKaydi { AsiAdi = "Kuduz Aşısı",         YapildigiTarih = bugun.AddMonths(-3),  SonrakiDozTarihi = bugun.AddMonths(9) }
            ]
        };
        var mavis = new EvcilHayvan
        {
            Ad = "Maviş", Tur = "Kuş", Irk = "Muhabbet Kuşu", Kilo = 0.04m,
            DogumTarihi = bugun.AddYears(-1), SahipId = can.Id
        };
        // Kilo geçmişi: grafikte eğri görünsün diye birkaç ölçüm
        decimal[] pamukKilo = [3.6m, 3.8m, 3.9m, 4.1m, 4.0m, 4.2m];
        for (var k = 0; k < pamukKilo.Length; k++)
            pamuk.KiloOlcumleri.Add(new KiloOlcumu { Tarih = bugun.AddMonths(-2 * (pamukKilo.Length - 1 - k)), Kilo = pamukKilo[k] });
        decimal[] karabasKilo = [41.0m, 40.2m, 39.5m, 38.5m];
        for (var k = 0; k < karabasKilo.Length; k++)
            karabas.KiloOlcumleri.Add(new KiloOlcumu { Tarih = bugun.AddMonths(-3 * (karabasKilo.Length - 1 - k)), Kilo = karabasKilo[k], Not = k == 3 ? "Diyet işe yarıyor" : null });
        mavis.KiloOlcumleri.Add(new KiloOlcumu { Tarih = bugun.AddMonths(-1), Kilo = 0.04m });

        db.EvcilHayvanlar.AddRange(pamuk, karabas, mavis);
        await db.SaveChangesAsync();

        // ---- Randevular: geçmiş (rapor için), bugün/yakın (onay ekranı için) ----
        var hizmetler = await db.Hizmetler.ToDictionaryAsync(h => h.Id);
        Randevu R(EvcilHayvan h, int vet, int hizmet, DateTime bas, RandevuDurumu durum, string? not = null) => new()
        {
            EvcilHayvanId = h.Id, VeterinerId = vet, HizmetId = hizmet, Baslangic = bas,
            SureDakika = hizmetler[hizmet].SureDakika, Ucret = hizmetler[hizmet].Ucret,
            Durum = durum, OlusturmaZamani = bas.AddDays(-3), MuayeneNotu = not
        };

        // Elif Yıldız hafta içi 09–12 / 13–17 çalışır; Mehmet Kaya Pzt-Çrş-Cum 10–18.
        var gecenPazartesi = OncekiGun(DayOfWeek.Monday, -7);
        var gecenCarsamba = gecenPazartesi.AddDays(2);
        var sonrakiSali = SonrakiGun(DayOfWeek.Tuesday);
        var sonrakiCuma = SonrakiGun(DayOfWeek.Friday);

        db.Randevular.AddRange(
            R(pamuk,   1, 1, gecenPazartesi.AddHours(9).AddMinutes(30), RandevuDurumu.Tamamlandi, "Genel durum iyi. Kilo ideal aralıkta."),
            R(pamuk,   1, 2, gecenPazartesi.AddHours(10),               RandevuDurumu.Tamamlandi, "Kuduz aşısı yapıldı."),
            R(karabas, 2, 6, gecenCarsamba.AddHours(11),                RandevuDurumu.Tamamlandi, "Kulak arkasında mantar. Krem verildi."),
            R(karabas, 2, 5, gecenCarsamba.AddHours(14),                RandevuDurumu.Onaylandi),   // geçmiş, notu bekliyor
            R(mavis,   3, 1, gecenPazartesi.AddDays(1).AddHours(9),     RandevuDurumu.Tamamlandi, "Tüy dökümü mevsimsel."),
            R(pamuk,   1, 3, sonrakiSali.AddHours(9),                   RandevuDurumu.Onaylandi),
            R(karabas, 2, 1, sonrakiCuma.AddHours(10),                  RandevuDurumu.Bekliyor),
            R(mavis,   3, 1, sonrakiSali.AddHours(14),                  RandevuDurumu.Bekliyor));
        await db.SaveChangesAsync();
    }

    private static DateTime SonrakiGun(DayOfWeek gun)
    {
        var t = DateTime.Today.AddDays(1);
        while (t.DayOfWeek != gun) t = t.AddDays(1);
        return t;
    }

    private static DateTime OncekiGun(DayOfWeek gun, int enAzGunOnce)
    {
        var t = DateTime.Today.AddDays(enAzGunOnce);
        while (t.DayOfWeek != gun) t = t.AddDays(-1);
        return t;
    }

    private static async Task<Kullanici?> KullaniciAsync(
        UserManager<Kullanici> kullanicilar, string eposta, string adSoyad, string parola, string rol)
    {
        var mevcut = await kullanicilar.FindByEmailAsync(eposta);
        if (mevcut is not null)
            return mevcut;

        var k = new Kullanici { UserName = eposta, Email = eposta, EmailConfirmed = true, AdSoyad = adSoyad };
        var sonuc = await kullanicilar.CreateAsync(k, parola);
        if (!sonuc.Succeeded)
        {
            Console.WriteLine($"⚠ {eposta} oluşturulamadı: {string.Join(" ", sonuc.Errors.Select(e => e.Description))}");
            return null;
        }
        await kullanicilar.AddToRoleAsync(k, rol);
        return k;
    }
}
