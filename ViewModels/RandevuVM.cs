using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models;

namespace VetKlinik.ViewModels;

/// <summary>
/// Randevu alma formu. Durum, ücret, süre formda YOK: onları sunucu belirler.
/// Saat listesi tarayıcıda /api/musaitlik'ten (REST API) doldurulur; ama sunucu POST'ta
/// aynı kuralları YENİDEN denetler: tarayıcının gösterdiği liste bir kolaylıktır, güvence değil.
/// </summary>
public class RandevuAlVM
{
    [Required(ErrorMessage = "Bir evcil hayvan seçin.")]
    [Display(Name = "Evcil hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Bir hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Bir hekim ve saat seçin.")]
    [Display(Name = "Veteriner")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Bir hekim ve saat seçin.")]
    [RegularExpression(@"^([01]\d|2[0-3]):[0-5]\d$", ErrorMessage = "Saat SS:dd biçiminde olmalıdır.")]
    [Display(Name = "Saat")]
    public string? Saat { get; set; }

    [StringLength(500, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Şikâyet / not (isteğe bağlı)")]
    public string? SahipNotu { get; set; }

    public List<SelectListItem> Hayvanlar { get; set; } = [];
    public List<SelectListItem> Hizmetler { get; set; } = [];

    public DateTime? Baslangic() =>
        Tarih is not null && TimeOnly.TryParseExact(Saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var s)
            ? Tarih.Value.ToDateTime(s)
            : null;
}

/// <summary>Yöneticinin randevuyu düzenleme formu (hekim / hizmet / zaman).</summary>
public class RandevuDuzenleVM
{
    [Required(ErrorMessage = "Bir veteriner seçin.")]
    [Display(Name = "Veteriner")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Bir hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    public string Ozet { get; set; } = "";
    public List<SelectListItem> Veterinerler { get; set; } = [];
    public List<SelectListItem> Hizmetler { get; set; } = [];
}

public class MuayeneNotuVM
{
    [Required(ErrorMessage = "{0} boş bırakılamaz.")]
    [StringLength(2000, MinimumLength = 5, ErrorMessage = "{0} {2} ile {1} karakter arasında olmalıdır.")]
    [Display(Name = "Muayene notu")]
    public string MuayeneNotu { get; set; } = "";
}

/// <summary>Randevu listesi satırı (MVC). Select ile yalnızca gereken sütunlar gelir.</summary>
public class RandevuSatiriVM
{
    public int Id { get; set; }
    public DateTime Baslangic { get; set; }
    public int SureDakika { get; set; }
    public decimal Ucret { get; set; }
    public RandevuDurumu Durum { get; set; }
    public int HayvanId { get; set; }
    public string Hayvan { get; set; } = "";
    public string Tur { get; set; } = "";
    public string Sahip { get; set; } = "";
    public string Hizmet { get; set; } = "";
    public string Veteriner { get; set; } = "";
    public bool NotVar { get; set; }
}

public class RandevuListeVM
{
    public List<RandevuSatiriVM> Randevular { get; set; } = [];
    public RandevuDurumu? Durum { get; set; }
    public string Kapsam { get; set; } = "gelecek";   // gelecek | gecmis | hepsi
    public int Sayfa { get; set; }
    public int ToplamSayfa { get; set; }
    public int Toplam { get; set; }
    public int BekleyenSayisi { get; set; }
}

/// <summary>Hekimin haftalık takvimi: Pazartesi'den başlayan 7 gün, her gün müsaitlik aralıkları ve randevular.</summary>
public class TakvimVM
{
    public DateOnly HaftaBasi { get; set; }
    public int VeterinerId { get; set; }
    public string VeterinerAdi { get; set; } = "";
    public List<SelectListItem> Veterinerler { get; set; } = [];
    public List<TakvimGunuVM> Gunler { get; set; } = [];
}

public class TakvimGunuVM
{
    public DateOnly Tarih { get; set; }
    public bool KlinikKapali { get; set; }
    public List<string> Araliklar { get; set; } = [];
    public List<RandevuSatiriVM> Randevular { get; set; } = [];
}
