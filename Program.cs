using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

// =================================================================
// 1) SERVİS KAYITLARI — hepsi builder.Build()'dan ÖNCE (Hafta 2)
// =================================================================

builder.Services.AddControllersWithViews();

// EF Core: context DI'ya Scoped kaydedilir → her request'e bir context (Hafta 10 bölüm 4.4).
// Bağlantı dizesi appsettings.json → ConnectionStrings:VetKlinik.
builder.Services.AddDbContext<VetKlinikContext>(o =>
    o.UseSqlite(builder.Configuration.GetConnectionString("VetKlinik")));

// ASP.NET Core Identity (Hafta 12 bölüm 3.3).
// AddDefaultIdentity yerine AddIdentity<Kullanici, IdentityRole>: hazır Identity.UI sayfalarını
// (/Identity/Account/Register …) İSTEMİYORUZ. O sayfadan kayıt olan kullanıcıya "Uye" rolü
// verilmezdi; kayıt TEK kapıdan, /Hesap/Kayit'tan yapılır. AddIdentity rol desteğini de içerir
// ve cookie şemasını (Identity.Application) kendisi kaydeder.
builder.Services.AddIdentity<Kullanici, IdentityRole>(o =>
    {
        // ⚠️ Ödev, admin parolasının "sau" olmasını istiyor: 3 karakter, rakamsız, büyük harfsiz.
        // Identity'nin varsayılan politikası bunu REDDEDER (en az 6 karakter + rakam + büyük harf…).
        // Bu yüzden Identity düzeyindeki politikayı gevşetiyoruz; YENİ üyelerin parola kuralı
        // kayıt formunun ViewModel'inde (KayitVM: en az 6 karakter, harf + rakam) denetleniyor.
        o.Password.RequiredLength = 3;
        o.Password.RequireDigit = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireNonAlphanumeric = false;

        o.User.RequireUniqueEmail = true;
        o.SignIn.RequireConfirmedAccount = false;   // onay e-postası gönderecek servis yok
    })
    .AddErrorDescriber<TurkceIdentityHatalari>()    // Identity mesajları Türkçe (Hafta 12 detay bölüm 4)
    .AddEntityFrameworkStores<VetKlinikContext>()
    .AddDefaultTokenProviders()
    .AddApiEndpoints();                             // /api/hesap/login … (Hafta 13 bölüm 4.2)

// API ve MCP için ikinci kimlik yolu: bearer TOKEN ("Identity.Bearer" şeması).
// Tarayıcı cookie ile, konsol istemcisi / MCP istemcisi token ile gelir.
builder.Services.AddAuthentication()
    .AddBearerToken(IdentityConstants.BearerScheme);

// Rol değişikliği ya da hesap kilitleme açık oturumlara ne kadar sürede yansısın?
// Identity cookie'deki SecurityStamp'i bu aralıkla veritabanındakiyle karşılaştırır (Hafta 12 detay bölüm 5).
// Varsayılan 30 dakika; demo için 1 dakika.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Hesap/Giris";          // challenge: kimsin?
    o.AccessDeniedPath = "/Hesap/Yasak";   // forbid: rolün yetmiyor
});

// SERVİS KATMANI — iş kuralları TEK yerde. MVC controller'ları, API controller'ları ve
// MCP araçları bu servisleri kullanır; çakışma hesabı, yetki süzgeci üç yerde ayrı yazılmaz.
// Scoped: context'i kullandıkları için onunla aynı ömür (her request'e bir tane).
builder.Services.AddScoped<RandevuServisi>();
builder.Services.AddScoped<HayvanServisi>();
builder.Services.AddScoped<RaporServisi>();
builder.Services.AddScoped<FotografServisi>();

// MCP araçları "şu an kim çağırıyor?" sorusunu HttpContext'teki User'dan cevaplar.
builder.Services.AddHttpContextAccessor();

// GİRİŞ DENEMESİ SINIRI (rate limiting) — kaba kuvvetle parola denemeye karşı.
// Aynı IP adresinden dakikada en fazla 10 giriş/kayıt isteği; fazlası 429 Too Many Requests.
// Hesap kilidi (lockout) tek bir HESABI korur; bu sınır, saldırganın çok sayıda hesabı denemesini yavaşlatır.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("giris", baglam => RateLimitPartition.GetFixedWindowLimiter(
        baglam.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Sağlık kontrolü: GET /saglik → "Healthy". Sunucuyu izleyen bir sistem (yük dengeleyici,
// Docker, Azure) uygulamanın ayakta olup olmadığını buradan anlar (Hafta 14: yayına alma).
builder.Services.AddHealthChecks();

// OpenAPI belgesi: /openapi/v1.json (Hafta 13 bölüm 2.7)
builder.Services.AddOpenApi();

// MCP sunucusu (Hafta 13 bölüm 5.4).
//   Stateless = true → sunucu oturum tutmaz; her POST /mcp kendi içinde tamamdır.
//   Bu sayede araç, çağrıyı yapan HTTP request'inin İÇİNDE çalışır ve
//   IHttpContextAccessor ile kullanıcının token'ından kurulan User'ı görebilir.
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithToolsFromAssembly();

var app = builder.Build();

// Roller, admin hesabı ve demo veriler (migration uygulanmamışsa yalnızca uyarı yazar).
await Tohum.TohumlaAsync(app.Services, app.Configuration);

// Kültür tr-TR: "1.250,50" her makinede aynı okunsun (Hafta 6 bölüm 4.4).
var trTR = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(trTR),
    SupportedCultures = [trTR],
    SupportedUICultures = [trTR]
});

// =================================================================
// 2) MIDDLEWARE PIPELINE — SIRA ÖNEMLİ (Hafta 2)
// =================================================================

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Hata");
    app.UseHsts();
}

// 404 gibi gövdesiz hata kodlarında kullanıcıya boş sayfa yerine dostça bir sayfa göster.
// Yalnızca MVC sayfaları için: /api ve /mcp istemcileri durum kodunu ve JSON'u görmeli.
app.UseWhen(
    c => !c.Request.Path.StartsWithSegments("/api") && !c.Request.Path.StartsWithSegments("/mcp"),
    dal => dal.UseStatusCodePagesWithReExecute("/Home/Durum/{0}"));

app.UseHttpsRedirection();

app.UseRouting();
app.UseRateLimiter();      // endpoint seçildikten SONRA: hangi uç hangi sınır politikasına bağlı, ancak o zaman bilinir
app.UseAuthentication();   // ÖNCE kimsin?
app.UseAuthorization();    // SONRA neye izinlisin? (ters sırada giriş yapan içeri alınmaz — Hafta 12)

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id:int?}")
    .WithStaticAssets();

// Token veren uçlar: POST /api/hesap/login, /api/hesap/refresh …
// MapIdentityApi bir de /register ucu açar; oradan kayıt olan kullanıcı ROLSÜZ kalırdı.
// Kayıt yalnızca /Hesap/Kayit'tan yapılsın diye o ucu bir endpoint filtresiyle kapatıyoruz.
app.MapGroup("/api/hesap")
    .MapIdentityApi<Kullanici>()
    .AddEndpointFilter(async (baglam, sonraki) =>
        baglam.HttpContext.Request.Path.Value!.EndsWith("/register", StringComparison.OrdinalIgnoreCase)
            ? Results.Problem("Kayıt yalnızca /Hesap/Kayit sayfasından yapılır.", statusCode: StatusCodes.Status404NotFound)
            : await sonraki(baglam))
    .RequireRateLimiting("giris");   // token alma ucu da giriştir: aynı sınır

app.MapHealthChecks("/saglik");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// MCP ucu YETKİYLE korunur (ödev şartı; Hafta 13 bölüm 5.6). Şemayı açıkça yazıyoruz:
// yazmazsak [Authorize] varsayılan şemaya (cookie) bakar ve token'ı görmez → hep 401.
app.MapMcp("/mcp").RequireAuthorization(new AuthorizeAttribute
{
    AuthenticationSchemes = IdentityConstants.BearerScheme
});

app.Run();
