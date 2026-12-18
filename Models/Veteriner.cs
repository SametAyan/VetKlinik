namespace VetKlinik.Models;

/// <summary>
/// Klinikte görev yapan veteriner hekim.
///
/// KullaniciId: hekimin giriş yaptığı hesap (Veteriner rolündeki bir Kullanici).
/// Bir hekim randevularını onaylamak ve muayene notu yazmak için giriş yapar; hangi hekim
/// olduğunu cookie'deki kullanıcı Id'sinden bu alanla buluruz. Optional (string?): hesabı
/// henüz açılmamış bir hekim de tanımlanabilir.
/// </summary>
public class Veteriner
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = "";
    public string Unvan { get; set; } = "Vet. Hekim";
    public string? Telefon { get; set; }
    public string? Hakkinda { get; set; }

    public string? KullaniciId { get; set; }
    public Kullanici? Kullanici { get; set; }

    // Çoka-çok: uzmanlık alanları ve verebildiği hizmetler
    public List<Uzmanlik> Uzmanliklar { get; set; } = [];
    public List<Hizmet> Hizmetler { get; set; } = [];

    // Bire-çok: haftalık müsaitlik aralıkları ve randevuları
    public List<Musaitlik> Musaitlikler { get; set; } = [];
    public List<Randevu> Randevular { get; set; } = [];
}

/// <summary>Uzmanlık alanı: küçük hayvan, egzotik hayvan, cerrahi, dermatoloji …</summary>
public class Uzmanlik
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public List<Veteriner> Veterinerler { get; set; } = [];
}

/// <summary>
/// Hekimin haftalık müsaitlik aralığı: "Pazartesi 09:00–13:00".
/// Bir hekimin aynı gün birden çok aralığı olabilir (öğle arası için ikiye bölmek gibi).
/// Hayvan sahipleri YALNIZCA bu aralıklara randevu alabilir.
/// </summary>
public class Musaitlik
{
    public int Id { get; set; }
    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    public DayOfWeek Gun { get; set; }
    public TimeOnly Baslangic { get; set; }
    public TimeOnly Bitis { get; set; }
}
