using System.ComponentModel.DataAnnotations;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

/// <summary>
/// Evcil hayvan formu. SahipId YOK: sahibi cookie'deki kullanıcıdır; formdan gelseydi kullanıcı
/// başkasının adına hayvan ekleyebilirdi (over-posting + IDOR).
/// </summary>
public class HayvanVM : IValidatableObject
{
    public static readonly string[] Turler = ["Kedi", "Köpek", "Kuş", "Tavşan", "Hamster", "Balık", "Sürüngen", "Diğer"];

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(40, MinimumLength = 2, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Tür seçin.")]
    [Display(Name = "Türü")]
    public string Tur { get; set; } = "";

    [StringLength(40, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Irkı")]
    public string? Irk { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Range(0.01, 150.0, ErrorMessage = "{0} {1} ile {2} kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    [Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Fotograf { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool FotografKaldir { get; set; }

    public string? MevcutFotograf { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        if (DogumTarihi > bugun)
            yield return new ValidationResult("Doğum tarihi ileri bir tarih olamaz.", [nameof(DogumTarihi)]);
        if (DogumTarihi < bugun.AddYears(-50))
            yield return new ValidationResult("Doğum tarihi 50 yıldan eski olamaz.", [nameof(DogumTarihi)]);
        if (!Turler.Contains(Tur))
            yield return new ValidationResult("Listeden bir tür seçin.", [nameof(Tur)]);
    }

    public static HayvanVM Kimden(EvcilHayvan h) => new()
    {
        Ad = h.Ad, Tur = h.Tur, Irk = h.Irk, DogumTarihi = h.DogumTarihi, Kilo = h.Kilo, MevcutFotograf = h.FotografYolu
    };
}

/// <summary>Kilo ölçümü ekleme formu (hayvan detay sayfasında).</summary>
public class KiloVM : IValidatableObject
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Range(0.01, 150.0, ErrorMessage = "{0} {1} ile {2} kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    [StringLength(100, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Not")]
    public string? Not { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Tarih > DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("Ölçüm tarihi ileri bir tarih olamaz.", [nameof(Tarih)]);
    }
}

public class AsiVM : IValidatableObject
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Aşı adı")]
    public string AsiAdi { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Yapıldığı tarih")]
    public DateOnly? YapildigiTarih { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Sonraki doz tarihi")]
    public DateOnly? SonrakiDozTarihi { get; set; }

    [StringLength(200, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Not")]
    public string? Not { get; set; }

    // Formu çizmek için
    public int HayvanId { get; set; }
    public string HayvanAdi { get; set; } = "";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (YapildigiTarih > DateOnly.FromDateTime(DateTime.Today))
            yield return new ValidationResult("Aşının yapıldığı tarih ileri bir tarih olamaz.", [nameof(YapildigiTarih)]);
        if (SonrakiDozTarihi is not null && SonrakiDozTarihi <= YapildigiTarih)
            yield return new ValidationResult("Sonraki doz, yapıldığı tarihten sonra olmalıdır.", [nameof(SonrakiDozTarihi)]);
    }
}
