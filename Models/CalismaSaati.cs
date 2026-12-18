namespace VetKlinik.Models;

/// <summary>
/// Kliniğin haftalık çalışma saatleri: haftanın her günü için bir satır (7 satır).
/// Proje tek klinik üzerine kurulu (ödevde açıkça kabul ediliyor); bu yüzden "Klinik" diye
/// ayrı bir tablo ve KlinikId yok. Kliniğin adı, adresi gibi sabit bilgiler appsettings.json'da.
///
/// Veteriner müsaitliği bu saatlerin DIŞINA taşamaz (RandevuServisi denetler).
/// </summary>
public class CalismaSaati
{
    public int Id { get; set; }

    // DayOfWeek: Sunday = 0, Monday = 1 … Saturday = 6 (.NET'in kendi enum'u)
    public DayOfWeek Gun { get; set; }

    public bool Kapali { get; set; }

    // TimeOnly: yalnızca saat (09:00). SQLite'ta "09:00:00" metni olarak saklanır.
    public TimeOnly Acilis { get; set; }
    public TimeOnly Kapanis { get; set; }
}
