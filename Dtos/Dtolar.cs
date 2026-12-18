using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Dtos;

// =================================================================
// DTO'lar (Hafta 13 ders notu bölüm 2.4) — API'nin ve MCP araçlarının DIŞARIYA verdiği şekiller.
//
// Entity'yi (Models/…) doğrudan döndürmeyiz:
//   · Döngü: Randevu.EvcilHayvan.Randevular.EvcilHayvan … → JSON'a yazarken 500
//   · Sızıntı: EvcilHayvan.SahipId, Kullanici.PasswordHash gibi alanlar istemciye gitmemeli
//   · Sözleşme: tabloya sütun eklenince API'nin şekli değişmemeli
// record: kurucu, eşitlik ve ToString hazır gelir; DTO için yeterli.
// =================================================================

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record VeterinerDto(
    int Id, string AdSoyad, string Unvan,
    List<string> Uzmanliklar, List<string> Hizmetler);

/// <summary>Bir hekimin seçilen gündeki boş başlangıç saatleri ("09:00", "09:15" …).</summary>
public record UygunHekimDto(int VeterinerId, string AdSoyad, List<string> Saatler);

public record UygunSaatlerDto(
    int HizmetId, string Hizmet, int SureDakika, decimal Ucret,
    string Tarih, List<UygunHekimDto> Hekimler, string? Bilgi);

public record EvcilHayvanDto(
    int Id, string Ad, string Tur, string? Irk, string DogumTarihi, int YasYil, decimal Kilo);

public record KiloDto(int Id, string Tarih, decimal Kilo, string? Not);

public record AsiDto(int Id, string AsiAdi, string YapildigiTarih, string? SonrakiDozTarihi, string? Not, string Durum);

/// <summary>Bir hayvanın aşı geçmişi ve yaklaşan dozları.</summary>
public record AsiTakvimiDto(int HayvanId, string HayvanAdi, List<AsiDto> Gecmis, List<AsiDto> Yaklasan, List<AsiDto> Geciken);

public record RandevuDto(
    int Id, string Hayvan, string Hizmet, string Veteriner,
    string Baslangic, string Bitis, int SureDakika, decimal Ucret, string Durum,
    string? MuayeneNotu, string? RedNedeni);

public record RandevuOlusturSonucDto(bool Basarili, string Mesaj, RandevuDto? Randevu);

public record HizmetRaporDto(int HizmetId, string Hizmet, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);

public record AylikRaporDto(int Ay, string AyAdi, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);

public record DurumSayisiDto(string Durum, int Sayi);

public record HekimRaporDto(int VeterinerId, string Veteriner, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);

/// <summary>Üyenin ana sayfasındaki hatırlatma: yaklaşan ya da geciken aşı dozu.</summary>
public record AsiHatirlatmaDto(int HayvanId, string HayvanAdi, string AsiAdi, string Tarih, string Durum, bool Gecikti);

public record HizmetRaporuDto(string? Baslangic, string? Bitis, int ToplamRandevu, decimal ToplamCiro, List<HizmetRaporDto> Satirlar);

/// <summary>
/// API'ye randevu yazarken gelen gövde. Durum, Ucret, SahipId YOK: bunları sunucu belirler
/// (over-posting'in API'deki karşılığı — Hafta 13 bölüm 2.4).
/// </summary>
public class RandevuYazDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Bir evcil hayvan seçin.")]
    public int EvcilHayvanId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir hizmet seçin.")]
    public int HizmetId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Bir veteriner seçin.")]
    public int VeterinerId { get; set; }

    [Required(ErrorMessage = "Randevu zamanı zorunludur.")]
    public DateTime? Baslangic { get; set; }

    [StringLength(500)]
    public string? SahipNotu { get; set; }
}
