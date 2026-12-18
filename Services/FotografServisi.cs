namespace VetKlinik.Services;

/// <summary>
/// Evcil hayvan fotoğrafı yükleme (isteğe bağlı özellik).
///
/// Kullanıcıdan gelen dosyaya GÜVENMEYİZ (Hafta 4'ün ilkesi):
///   · Dosya adını kullanmayız → "../../Program.cs" gibi bir ad klasör dışına yazamasın; ad Guid'dir
///   · Uzantı beyaz listede olmalı → .exe, .html yüklenip sunulamasın
///   · Boyut sınırı → sunucunun diski doldurulamasın
/// Dosyalar wwwroot/uploads/hayvanlar/ altına yazılır ve depoya girmez (.gitignore).
/// </summary>
public class FotografServisi
{
    public const long EnBuyukBoyut = 2 * 1024 * 1024;   // 2 MB
    private static readonly string[] IzinliUzantilar = [".jpg", ".jpeg", ".png", ".webp"];

    private readonly IWebHostEnvironment _ortam;

    public FotografServisi(IWebHostEnvironment ortam)
    {
        _ortam = ortam;
    }

    /// <summary>Dosyayı denetler; geçersizse hata metni, geçerliyse null döner.</summary>
    public static string? Denetle(IFormFile? dosya)
    {
        if (dosya is null || dosya.Length == 0)
            return null;
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        if (!IzinliUzantilar.Contains(uzanti))
            return "Yalnızca JPG, PNG ya da WEBP fotoğraf yüklenebilir.";
        if (dosya.Length > EnBuyukBoyut)
            return "Fotoğraf en fazla 2 MB olabilir.";
        return null;
    }

    /// <summary>Kaydeder ve tarayıcının açacağı yolu döndürür: /uploads/hayvanlar/….jpg</summary>
    public async Task<string> KaydetAsync(IFormFile dosya)
    {
        var klasor = Path.Combine(_ortam.WebRootPath, "uploads", "hayvanlar");
        Directory.CreateDirectory(klasor);

        var ad = $"{Guid.NewGuid():N}{Path.GetExtension(dosya.FileName).ToLowerInvariant()}";
        await using var akis = File.Create(Path.Combine(klasor, ad));
        await dosya.CopyToAsync(akis);
        return $"/uploads/hayvanlar/{ad}";
    }

    public void Sil(string? yol)
    {
        if (string.IsNullOrEmpty(yol) || !yol.StartsWith("/uploads/hayvanlar/"))
            return;
        var tamYol = Path.Combine(_ortam.WebRootPath, "uploads", "hayvanlar", Path.GetFileName(yol));
        if (File.Exists(tamYol))
            File.Delete(tamYol);
    }
}
