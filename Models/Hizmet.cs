namespace VetKlinik.Models;

/// <summary>
/// Kliniğin sunduğu hizmet: muayene, aşı, kısırlaştırma, diş temizliği, tıraş ve bakım …
/// Süre randevu çakışma hesabında kullanılır; ücret randevuya KOPYALANIR (Randevu.Ucret):
/// hizmetin fiyatı sonradan değişse de geçmiş randevunun ücreti ve ciro raporu değişmez.
/// </summary>
public class Hizmet
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string? Aciklama { get; set; }
    public int SureDakika { get; set; }
    public decimal Ucret { get; set; }

    // Çoka-çok: bir hizmeti birden çok hekim verebilir, bir hekim birden çok hizmet verir.
    // Ara tabloyu (HizmetVeteriner) EF Core kendisi kurar (Hafta 11 ders notu bölüm 1.7).
    public List<Veteriner> Veterinerler { get; set; } = [];

    public List<Randevu> Randevular { get; set; } = [];
}
