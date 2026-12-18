using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Services;

/// <summary>
/// Identity'nin İngilizce hata mesajlarını Türkçeleştirir (Hafta 12 detay notu bölüm 4).
/// Code değişmez; yalnızca kullanıcıya görünen Description Türkçe olur.
/// </summary>
public class TurkceIdentityHatalari : IdentityErrorDescriber
{
    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = $"{userName} adresiyle zaten bir hesap var." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = $"{email} adresiyle zaten bir hesap var." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-posta adresi geçersiz." };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Parola en az {length} karakter olmalıdır." };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = "Parola yanlış." };
}
