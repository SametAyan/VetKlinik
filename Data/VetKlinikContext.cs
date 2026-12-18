using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;

namespace VetKlinik.Data;

/// <summary>
/// Uygulamanın veritabanına açılan tek kapı (Hafta 10 ders notu bölüm 4.3).
///
/// Taban sınıf IdentityDbContext&lt;Kullanici&gt;: Identity'nin yedi AspNet… tablosunu getirir
/// (Hafta 12 bölüm 3.2). Kullanıcı sınıfı IdentityUser değil, onu genişleten Kullanici.
/// Bizim tablolarımız aynı veritabanında, aynı context'te durur.
/// </summary>
public class VetKlinikContext : IdentityDbContext<Kullanici>
{
    public VetKlinikContext(DbContextOptions<VetKlinikContext> options) : base(options) { }

    public DbSet<CalismaSaati> CalismaSaatleri { get; set; }
    public DbSet<Hizmet> Hizmetler { get; set; }
    public DbSet<Uzmanlik> Uzmanliklar { get; set; }
    public DbSet<Veteriner> Veterinerler { get; set; }
    public DbSet<Musaitlik> Musaitlikler { get; set; }
    public DbSet<EvcilHayvan> EvcilHayvanlar { get; set; }
    public DbSet<AsiKaydi> AsiKayitlari { get; set; }
    public DbSet<KiloOlcumu> KiloOlcumleri { get; set; }
    public DbSet<Randevu> Randevular { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // İLK SATIR: Identity tablolarının anahtarları ve index'leri taban sınıftadır.
        // Silinirse Add-Migration durur: "IdentityPasskeyData requires a primary key" (Hafta 12).
        base.OnModelCreating(modelBuilder);

        // ---------------------------------------------------------------
        // İLİŞKİLER (Hafta 11 ders notu bölüm 1.8 — Fluent API)
        // Convention ilişkilerin çoğunu adlardan bulur (VeterinerId → Veteriner).
        // Burada yalnızca SİLME DAVRANIŞINI değiştirdiklerimiz yazılı.
        // ---------------------------------------------------------------

        // Randevusu olan hekim ve hizmet SİLİNEMEZ (Restrict). Cascade olsaydı bir hizmeti
        // silmek geçmiş randevuları ve ciro raporunu da silerdi.
        modelBuilder.Entity<Randevu>()
            .HasOne(r => r.Veteriner).WithMany(v => v.Randevular)
            .HasForeignKey(r => r.VeterinerId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Randevu>()
            .HasOne(r => r.Hizmet).WithMany(h => h.Randevular)
            .HasForeignKey(r => r.HizmetId)
            .OnDelete(DeleteBehavior.Restrict);

        // Hayvan silinince randevuları ve aşı kayıtları da silinir (Cascade, required ilişkide varsayılan).

        // Hekimin hesabı silinirse hekim kaydı kalır, yalnızca bağlantı kopar (SetNull).
        modelBuilder.Entity<Veteriner>()
            .HasOne(v => v.Kullanici).WithMany()
            .HasForeignKey(v => v.KullaniciId)
            .OnDelete(DeleteBehavior.SetNull);

        // Enum'u sayı yerine METİN olarak sakla: veritabanında "Bekliyor" okunur, 0 değil.
        modelBuilder.Entity<Randevu>()
            .Property(r => r.Durum)
            .HasConversion<string>();

        // Çakışma sorgusu "bu hekimin bu günkü randevuları" diye sorar: index'i ona göre.
        modelBuilder.Entity<Randevu>()
            .HasIndex(r => new { r.VeterinerId, r.Baslangic });

        // Aynı ada sahip iki hizmet ya da uzmanlık olmasın: veritabanı da korusun.
        modelBuilder.Entity<Hizmet>().HasIndex(h => h.Ad).IsUnique();
        modelBuilder.Entity<Uzmanlik>().HasIndex(u => u.Ad).IsUnique();

        TohumVerisi(modelBuilder);
    }

    // ---------------------------------------------------------------
    // SEEDING (Hafta 10 ders notu bölüm 5.5): sabit başlangıç verisi migration'a yazılır.
    // Kullanıcılar, hayvanlar ve randevular burada DEĞİL: kullanıcı parolası her seferinde farklı
    // hash'lenir, migration'a yazılamaz. Onlar uygulama açılırken Data/Tohum.cs'te oluşur.
    // ---------------------------------------------------------------
    private static void TohumVerisi(ModelBuilder mb)
    {
        TimeOnly S(int saat, int dakika = 0) => new(saat, dakika);

        mb.Entity<CalismaSaati>().HasData(
            new CalismaSaati { Id = 1, Gun = DayOfWeek.Monday,    Acilis = S(9),  Kapanis = S(18) },
            new CalismaSaati { Id = 2, Gun = DayOfWeek.Tuesday,   Acilis = S(9),  Kapanis = S(18) },
            new CalismaSaati { Id = 3, Gun = DayOfWeek.Wednesday, Acilis = S(9),  Kapanis = S(18) },
            new CalismaSaati { Id = 4, Gun = DayOfWeek.Thursday,  Acilis = S(9),  Kapanis = S(18) },
            new CalismaSaati { Id = 5, Gun = DayOfWeek.Friday,    Acilis = S(9),  Kapanis = S(18) },
            new CalismaSaati { Id = 6, Gun = DayOfWeek.Saturday,  Acilis = S(10), Kapanis = S(15) },
            new CalismaSaati { Id = 7, Gun = DayOfWeek.Sunday,    Acilis = S(10), Kapanis = S(15), Kapali = true });

        mb.Entity<Hizmet>().HasData(
            new Hizmet { Id = 1, Ad = "Genel Muayene",        SureDakika = 30,  Ucret = 600,  Aciklama = "Genel sağlık kontrolü, kilo ve ateş ölçümü." },
            new Hizmet { Id = 2, Ad = "Aşı Uygulaması",       SureDakika = 15,  Ucret = 450,  Aciklama = "Karma, kuduz, iç-dış parazit ve diğer aşılar." },
            new Hizmet { Id = 3, Ad = "Kısırlaştırma",        SureDakika = 120, Ucret = 4500, Aciklama = "Genel anestezi altında cerrahi operasyon." },
            new Hizmet { Id = 4, Ad = "Diş Temizliği",        SureDakika = 60,  Ucret = 2000, Aciklama = "Ultrasonik diş taşı temizliği." },
            new Hizmet { Id = 5, Ad = "Tıraş ve Bakım",       SureDakika = 90,  Ucret = 1200, Aciklama = "Tüy tıraşı, banyo, tırnak kesimi." },
            new Hizmet { Id = 6, Ad = "Dermatolojik Muayene", SureDakika = 45,  Ucret = 900,  Aciklama = "Deri ve tüy hastalıklarının tanısı." });

        mb.Entity<Uzmanlik>().HasData(
            new Uzmanlik { Id = 1, Ad = "Küçük Hayvan" },
            new Uzmanlik { Id = 2, Ad = "Egzotik Hayvan" },
            new Uzmanlik { Id = 3, Ad = "Cerrahi" },
            new Uzmanlik { Id = 4, Ad = "Dermatoloji" },
            new Uzmanlik { Id = 5, Ad = "Diş Sağlığı" });

        mb.Entity<Veteriner>().HasData(
            new Veteriner { Id = 1, AdSoyad = "Elif Yıldız",   Unvan = "Uzm. Vet. Hekim", Telefon = "0264 000 00 01", Hakkinda = "Kedi ve köpek cerrahisi." },
            new Veteriner { Id = 2, AdSoyad = "Mehmet Kaya",   Unvan = "Vet. Hekim",      Telefon = "0264 000 00 02", Hakkinda = "Deri hastalıkları ve bakım." },
            new Veteriner { Id = 3, AdSoyad = "Zeynep Arslan", Unvan = "Vet. Hekim",      Telefon = "0264 000 00 03", Hakkinda = "Kuş, tavşan ve sürüngenler." });

        // Çoka-çok ara tabloların seed'i anonim nesneyle (Hafta 11 detay notu bölüm 1).
        // Sütun adları convention'dan: <navigation adı>Id → UzmanliklarId, VeterinerlerId.
        mb.Entity<Veteriner>().HasMany(v => v.Uzmanliklar).WithMany(u => u.Veterinerler)
            .UsingEntity(j => j.HasData(
                new { VeterinerlerId = 1, UzmanliklarId = 1 },
                new { VeterinerlerId = 1, UzmanliklarId = 3 },
                new { VeterinerlerId = 2, UzmanliklarId = 1 },
                new { VeterinerlerId = 2, UzmanliklarId = 4 },
                new { VeterinerlerId = 3, UzmanliklarId = 2 },
                new { VeterinerlerId = 3, UzmanliklarId = 5 }));

        mb.Entity<Veteriner>().HasMany(v => v.Hizmetler).WithMany(h => h.Veterinerler)
            .UsingEntity(j => j.HasData(
                new { VeterinerlerId = 1, HizmetlerId = 1 },
                new { VeterinerlerId = 1, HizmetlerId = 2 },
                new { VeterinerlerId = 1, HizmetlerId = 3 },
                new { VeterinerlerId = 2, HizmetlerId = 1 },
                new { VeterinerlerId = 2, HizmetlerId = 2 },
                new { VeterinerlerId = 2, HizmetlerId = 5 },
                new { VeterinerlerId = 2, HizmetlerId = 6 },
                new { VeterinerlerId = 3, HizmetlerId = 1 },
                new { VeterinerlerId = 3, HizmetlerId = 2 },
                new { VeterinerlerId = 3, HizmetlerId = 4 }));

        var id = 1;
        var musaitlikler = new List<Musaitlik>();
        void Ekle(int vet, DayOfWeek gun, TimeOnly bas, TimeOnly bit) =>
            musaitlikler.Add(new Musaitlik { Id = id++, VeterinerId = vet, Gun = gun, Baslangic = bas, Bitis = bit });

        // Elif Yıldız: hafta içi, öğle arası ile
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            Ekle(1, gun, S(9), S(12));
            Ekle(1, gun, S(13), S(17));
        }
        // Mehmet Kaya: Pzt-Çrş-Cum ve Cumartesi
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday })
            Ekle(2, gun, S(10), S(18));
        Ekle(2, DayOfWeek.Saturday, S(10), S(15));
        // Zeynep Arslan: Salı-Perşembe ve Cumartesi
        foreach (var gun in new[] { DayOfWeek.Tuesday, DayOfWeek.Thursday })
            Ekle(3, gun, S(9), S(17));
        Ekle(3, DayOfWeek.Saturday, S(10), S(14));

        mb.Entity<Musaitlik>().HasData(musaitlikler);
    }
}
