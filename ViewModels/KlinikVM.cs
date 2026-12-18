using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.ViewModels;

/// <summary>
/// Hizmet ekleme/düzenleme formu. Entity (Hizmet) yerine ViewModel: formun değiştirebileceği
/// alanlar açıkça burada (over-posting'e karşı, Hafta 4 bölüm 4.4).
/// Sayılar nullable: boş kutu null bağlanır, [Required] bizim mesajımızla yakalar (Hafta 6).
/// </summary>
public class HizmetVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(60, MinimumLength = 2, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Hizmet adı")]
    public string Ad { get; set; } = "";

    [StringLength(300, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Range(5, 480, ErrorMessage = "{0} {1} ile {2} dakika arasında olmalıdır.")]
    [Display(Name = "Süre (dakika)")]
    public int? SureDakika { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Range(0.0, 100000.0, ErrorMessage = "{0} {1} ile {2} arasında olmalıdır.")]
    [Display(Name = "Ücret (TL)")]
    public decimal? Ucret { get; set; }
}

public class UzmanlikVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Uzmanlık adı")]
    public string Ad { get; set; } = "";
}

/// <summary>
/// Veteriner formu. Uzmanlık ve hizmetler çoka-çok: formdan seçilen Id listeleri gelir.
/// İsteğe bağlı olarak hekime giriş hesabı açılır (Veteriner rolü).
/// </summary>
public class VeterinerVM : IValidatableObject
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(40)]
    [Display(Name = "Unvan")]
    public string Unvan { get; set; } = "Vet. Hekim";

    [Phone(ErrorMessage = "Geçerli bir telefon numarası yazın.")]
    [StringLength(20)]
    [Display(Name = "Telefon")]
    public string? Telefon { get; set; }

    [StringLength(500, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Hakkında")]
    public string? Hakkinda { get; set; }

    [Display(Name = "Uzmanlık alanları")]
    public List<int> UzmanlikIdleri { get; set; } = [];

    [Display(Name = "Verebildiği hizmetler")]
    public List<int> HizmetIdleri { get; set; } = [];

    // Hesap (yalnızca hesabı olmayan hekim için doldurulur)
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    [Display(Name = "Giriş e-postası")]
    public string? HesapEposta { get; set; }

    [StringLength(100, MinimumLength = 6, ErrorMessage = "{0} en az {2} karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Giriş parolası")]
    public string? HesapParola { get; set; }

    // Formu çizmek için (POST'ta bağlanmaz, controller yeniden doldurur)
    public List<SelectListItem> TumUzmanliklar { get; set; } = [];
    public List<SelectListItem> TumHizmetler { get; set; } = [];
    public string? MevcutHesap { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HizmetIdleri.Count == 0)
            yield return new ValidationResult("En az bir hizmet seçin.", [nameof(HizmetIdleri)]);
        if (string.IsNullOrWhiteSpace(HesapEposta) != string.IsNullOrWhiteSpace(HesapParola))
            yield return new ValidationResult("Hesap açmak için e-posta ve parolanın ikisini de yazın.", [nameof(HesapEposta)]);
    }
}

/// <summary>Hekimin haftalık müsaitlik aralığı ekleme formu.</summary>
public class MusaitlikVM : IValidatableObject
{
    [Required(ErrorMessage = "Gün seçin.")]
    [Display(Name = "Gün")]
    public DayOfWeek? Gun { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Display(Name = "Başlangıç")]
    public TimeOnly? Baslangic { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Display(Name = "Bitiş")]
    public TimeOnly? Bitis { get; set; }

    // İki alana birden bakan kural: attribute'ler tek alanı görür (Hafta 6 bölüm 5.3).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Baslangic >= Bitis)
            yield return new ValidationResult("Bitiş saati başlangıçtan sonra olmalıdır.", [nameof(Bitis)]);
        if (Baslangic?.Minute % 15 != 0 || Bitis?.Minute % 15 != 0)
            yield return new ValidationResult("Saatler 15 dakikanın katı olmalıdır (09:00, 09:15 …).", [nameof(Baslangic)]);
    }
}

/// <summary>Kliniğin haftalık çalışma saatleri: 7 satır tek formda.</summary>
public class CalismaSaatiSatiriVM
{
    public int Id { get; set; }
    public DayOfWeek Gun { get; set; }
    public bool Kapali { get; set; }

    [Required(ErrorMessage = "Açılış saati zorunludur.")]
    public TimeOnly? Acilis { get; set; }

    [Required(ErrorMessage = "Kapanış saati zorunludur.")]
    public TimeOnly? Kapanis { get; set; }
}
