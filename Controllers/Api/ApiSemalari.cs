namespace VetKlinik.Controllers.Api;

/// <summary>
/// API'de hangi kimlik şemaları kabul edilir?
///
///   Okuma uçları (GET)  → token VEYA cookie. Böylece hem konsol istemcisi / MCP Inspector
///                         (Authorization: Bearer …) hem de sitedeki fetch() çağrıları (cookie) çalışır.
///   Yazma uçları (POST) → YALNIZCA token. Cookie'yi tarayıcı kendiliğinden gönderir; cookie kabul
///                         eden bir yazma ucu CSRF'e açık olurdu (Hafta 13 bölüm 4.1). Token'ı ise
///                         başka bir site ekleyemez.
///
/// Şema adı yazılmazsa [Authorize] varsayılan şemaya (cookie) bakar ve token'ı GÖRMEZ → 401.
/// </summary>
public static class ApiSemalari
{
    // Attribute argümanı DERLEME ANINDA sabit olmalı. IdentityConstants.BearerScheme bir const değil
    // (static readonly) — attribute'te kullanılamaz; bu yüzden değerleri metin olarak yazıyoruz:
    //   IdentityConstants.BearerScheme      = "Identity.Bearer"
    //   IdentityConstants.ApplicationScheme = "Identity.Application"  (cookie)
    public const string Token = "Identity.Bearer";
    public const string Cookie = "Identity.Application";

    public const string Okuma = Token + "," + Cookie;
    public const string Yazma = Token;
}
