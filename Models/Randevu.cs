namespace VetKlinik.Models;

/// <summary>
/// Randevunun yaşam döngüsü:
///
///   Bekliyor ──onay──▶ Onaylandi ──muayene notu──▶ Tamamlandi
///      │                   │
///      └──ret──▶ Reddedildi └──sahip iptal──▶ IptalEdildi
///
/// Randevu her zaman "Bekliyor" olarak oluşur; Admin ya da ilgili veteriner onaylar/reddeder.
/// </summary>
public enum RandevuDurumu
{
    Bekliyor,
    Onaylandi,
    Reddedildi,
    Tamamlandi,
    IptalEdildi
}

public class Randevu
{
    public int Id { get; set; }

    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    public int HizmetId { get; set; }
    public Hizmet? Hizmet { get; set; }

    public DateTime Baslangic { get; set; }

    // Hizmetin o anki süresi ve ücreti randevuya KOPYALANIR. Hizmetin fiyatı sonradan
    // değişirse geçmiş randevuların ücreti, dolayısıyla ciro raporu değişmemeli.
    public int SureDakika { get; set; }
    public decimal Ucret { get; set; }

    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;
    public DateTime OlusturmaZamani { get; set; }

    public string? SahipNotu { get; set; }     // sahibin randevu alırken yazdığı şikâyet
    public string? RedNedeni { get; set; }     // reddedilirse hekim/admin yazar
    public string? MuayeneNotu { get; set; }   // tamamlanınca hekim yazar

    // Hesaplanan özellik: setter'ı yok, tabloya sütun olarak GİRMEZ (Hafta 10 bölüm 5.6).
    public DateTime Bitis => Baslangic.AddMinutes(SureDakika);
}
