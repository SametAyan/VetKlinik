using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Models;

/// <summary>
/// Uygulamanın kullanıcısı. IdentityUser'ı genişletir (Hafta 12 detay notu bölüm 6):
/// AspNetUsers tablosuna "AdSoyad" sütunu eklenir. E-posta, parola özeti (hash), kilit
/// alanları gibi her şey IdentityUser'dan gelir.
///
/// Rolü (Admin / Veteriner / Uye) burada DEĞİL, AspNetUserRoles tablosunda durur.
/// </summary>
public class Kullanici : IdentityUser
{
    public string AdSoyad { get; set; } = "";

    // Bir üyenin birden fazla evcil hayvanı olabilir (bire-çok).
    public List<EvcilHayvan> Hayvanlar { get; set; } = [];
}
