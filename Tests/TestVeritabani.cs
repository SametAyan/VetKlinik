using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Tests;

/// <summary>
/// Her test için BELLEKTE, temiz bir SQLite veritabanı.
///
/// ":memory:" veritabanı bağlantı açık kaldığı sürece yaşar; bu yüzden bağlantıyı biz açıp
/// context'e veriyoruz. EnsureCreated() şemayı kurar ve HasData seed'ini (hizmetler, hekimler,
/// müsaitlikler, çalışma saatleri) yazar. Test bitince Dispose → veritabanı yok olur.
///
/// Neden "InMemory" provider değil de SQLite? InMemory gerçek bir veritabanı değildir: SQL'e
/// çevrilemeyen sorguları ve foreign key kısıtlarını yakalamaz. SQLite, uygulamanın kendisiyle aynı.
/// </summary>
public sealed class TestVeritabani : IDisposable
{
    private readonly SqliteConnection _baglanti;
    public VetKlinikContext Db { get; }

    public TestVeritabani()
    {
        _baglanti = new SqliteConnection("DataSource=:memory:");
        _baglanti.Open();
        var ayarlar = new DbContextOptionsBuilder<VetKlinikContext>().UseSqlite(_baglanti).Options;
        Db = new VetKlinikContext(ayarlar);
        Db.Database.EnsureCreated();
    }

    public RandevuServisi RandevuServisi() => new(Db);
    public HayvanServisi HayvanServisi() => new(Db);

    // Seed'deki hekimler (VetKlinikContext.TohumVerisi):
    //   1 Elif Yıldız   — hafta içi 09–12 ve 13–17 · Genel Muayene, Aşı, Kısırlaştırma
    //   2 Mehmet Kaya   — Pzt/Çrş/Cum 10–18, Cmt 10–15 · Genel Muayene, Aşı, Tıraş, Dermatoloji
    //   3 Zeynep Arslan — Salı/Perşembe 09–17, Cmt 10–14 · Genel Muayene, Aşı, Diş Temizliği
    // Hizmetler: 1 Genel Muayene 30 dk 600 TL · 3 Kısırlaştırma 120 dk · 4 Diş Temizliği 60 dk
    public const int Elif = 1, Mehmet = 2, Zeynep = 3;
    public const int GenelMuayene = 1, Kisirlastirma = 3, DisTemizligi = 4;

    public Istekci Uye(string id)
    {
        if (Db.Users.Find(id) is null)
        {
            Db.Users.Add(new Kullanici { Id = id, UserName = id + "@test", Email = id + "@test", AdSoyad = id });
            Db.SaveChanges();
        }
        return new Istekci(id, Admin: false, Veteriner: false);
    }

    public static Istekci Admin() => new("admin", Admin: true, Veteriner: false);

    /// <summary>Seed'deki bir hekime giriş hesabı bağlar ve onun kimliğini döndürür.</summary>
    public Istekci VeterinerHesabi(int veterinerId, string kullaniciId)
    {
        Uye(kullaniciId);
        var vet = Db.Veterinerler.Find(veterinerId)!;
        vet.KullaniciId = kullaniciId;
        Db.SaveChanges();
        return new Istekci(kullaniciId, Admin: false, Veteriner: true);
    }

    public EvcilHayvan Hayvan(Istekci sahip, string ad)
    {
        var h = new EvcilHayvan { Ad = ad, Tur = "Kedi", DogumTarihi = new DateOnly(2022, 1, 1), Kilo = 4, SahipId = sahip.KullaniciId };
        Db.EvcilHayvanlar.Add(h);
        Db.SaveChanges();
        return h;
    }

    /// <summary>Yarından itibaren verilen günün ilk tarihi (geçmiş saat kuralına takılmamak için).</summary>
    public static DateOnly Sonraki(DayOfWeek gun)
    {
        var t = DateOnly.FromDateTime(DateTime.Today).AddDays(1);
        while (t.DayOfWeek != gun) t = t.AddDays(1);
        return t;
    }

    public static DateTime Saat(DateOnly gun, int saat, int dakika = 0) => gun.ToDateTime(new TimeOnly(saat, dakika));

    public void Dispose()
    {
        Db.Dispose();
        _baglanti.Dispose();
    }
}
