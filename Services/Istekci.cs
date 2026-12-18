using System.Security.Claims;
using VetKlinik.Data;

namespace VetKlinik.Services;

/// <summary>
/// "Bu işlemi KİM istiyor?" — servis katmanına geçen kimlik.
///
/// Servisler HttpContext'i bilmez (MCP aracı, API, MVC hepsi aynı servisi çağırır).
/// Kimliği her çağıran kendi User'ından (ClaimsPrincipal) üretip verir. Kullanıcı Id'si
/// cookie'deki ya da token'daki NameIdentifier claim'inden gelir: sunucunun şifreleyip
/// imzaladığı yerden. Formdan ya da URL'den ASLA (Hafta 12 bölüm 5.3).
/// </summary>
public record Istekci(string KullaniciId, bool Admin, bool Veteriner)
{
    public bool Uye => !Admin && !Veteriner;
}

public static class IstekciUzantilari
{
    // Hafta 9'daki extension method: User.Istekci() diye çağrılır.
    public static Istekci Istekci(this ClaimsPrincipal user) => new(
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "",
        user.IsInRole(Tohum.Admin),
        user.IsInRole(Tohum.Veteriner));
}

/// <summary>Bir işlemin sonucu: başarılı mı, değilse NEDEN (kullanıcıya gösterilecek metin).</summary>
public record IslemSonucu(bool Basarili, string? Hata = null)
{
    public static IslemSonucu Tamam() => new(true);
    public static IslemSonucu Hatali(string hata) => new(false, hata);
}

public record IslemSonucu<T>(bool Basarili, T? Deger, string? Hata = null)
{
    public static IslemSonucu<T> Tamam(T deger) => new(true, deger);
    public static IslemSonucu<T> Hatali(string hata) => new(false, default, hata);
}
