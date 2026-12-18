namespace VetKlinik.Models;

/// <summary>
/// Hayvan sahibinin evcil hayvanı. SahipId cookie'deki kullanıcı Id'sinden yazılır,
/// formdan ya da URL'den ASLA alınmaz (Hafta 12 ders notu bölüm 5.3).
/// </summary>
public class EvcilHayvan
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string Tur { get; set; } = "";       // Kedi, Köpek, Kuş …
    public string? Irk { get; set; }
    public DateOnly DogumTarihi { get; set; }
    public decimal Kilo { get; set; }           // SON ölçüm (KiloOlcumleri'nden güncellenir)
    public string? FotografYolu { get; set; }   // /uploads/hayvanlar/….jpg (isteğe bağlı)

    public string SahipId { get; set; } = "";
    public Kullanici? Sahip { get; set; }

    public List<AsiKaydi> Asilar { get; set; } = [];
    public List<Randevu> Randevular { get; set; } = [];
    public List<KiloOlcumu> KiloOlcumleri { get; set; } = [];
}

/// <summary>
/// Kilo geçmişi: her tartı bir satır. Hayvanın kilo eğrisi (grafik) buradan çizilir.
/// EvcilHayvan.Kilo alanı her zaman EN YENİ ölçümü tutar: listelerde her seferinde
/// alt sorgu atmamak için bilinçli bir kopya (denormalizasyon).
/// </summary>
public class KiloOlcumu
{
    public int Id { get; set; }
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public DateOnly Tarih { get; set; }
    public decimal Kilo { get; set; }
    public string? Not { get; set; }
}

/// <summary>
/// Aşı kaydı: hangi aşı, ne zaman yapıldı, bir sonraki doz ne zaman.
/// SonrakiDozTarihi boş olabilir (tek dozluk aşı).
/// </summary>
public class AsiKaydi
{
    public int Id { get; set; }
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    public string AsiAdi { get; set; } = "";
    public DateOnly YapildigiTarih { get; set; }
    public DateOnly? SonrakiDozTarihi { get; set; }
    public string? Not { get; set; }
}
