using System.ComponentModel.DataAnnotations;

namespace VetKlinik.ViewModels;

/// <summary>
/// Kayıt formu. Parola kuralı BURADA: Identity'nin politikası, ödevin istediği "sau" admin
/// parolası için gevşetildi (Program.cs). Yeni üyeler için daha sıkı kural formun kuralıdır.
/// Aynı attribute'ler tarayıcıya data-val-* olarak da gider: istemci + sunucu doğrulaması (Hafta 6).
/// </summary>
public class KayitVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    [Display(Name = "E-posta")]
    public string Eposta { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "{0} en az {2} karakter olmalıdır.")]
    [RegularExpression(@"^(?=.*[A-Za-zÇĞİÖŞÜçğıöşü])(?=.*\d).+$", ErrorMessage = "Parola en az bir harf ve bir rakam içermelidir.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola")]
    public string Parola { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Compare(nameof(Parola), ErrorMessage = "Parolalar aynı değil.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola (tekrar)")]
    public string ParolaTekrar { get; set; } = "";
}

public class GirisVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi yazın.")]
    [Display(Name = "E-posta")]
    public string Eposta { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola")]
    public string Parola { get; set; } = "";

    [Display(Name = "Beni hatırla")]
    public bool BeniHatirla { get; set; }
}

/// <summary>Profil formu: yalnızca ad soyad değişir. E-posta giriş adıdır, burada değişmez.</summary>
public class ProfilVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Ad Soyad")]
    public string AdSoyad { get; set; } = "";

    // Gösterim için (POST'ta bağlansa da kullanılmaz: e-posta ve roller veritabanından okunur)
    public string Eposta { get; set; } = "";
    public string Roller { get; set; } = "";
}

public class ParolaVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Password)]
    [Display(Name = "Mevcut parola")]
    public string MevcutParola { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "{0} en az {2} karakter olmalıdır.")]
    [RegularExpression(@"^(?=.*[A-Za-zÇĞİÖŞÜçğıöşü])(?=.*\d).+$", ErrorMessage = "Parola en az bir harf ve bir rakam içermelidir.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni parola")]
    public string YeniParola { get; set; } = "";

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Compare(nameof(YeniParola), ErrorMessage = "Parolalar aynı değil.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni parola (tekrar)")]
    public string YeniParolaTekrar { get; set; } = "";
}
