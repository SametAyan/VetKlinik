using System.ComponentModel;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

/// <summary>
/// MCP ARAÇLARI — yapay zekâ asistanının (Claude Desktop, VS Code, MCP Inspector) çağırabileceği işlevler.
///
/// Web API'de istemci adresleri önceden bilir. MCP'de istemci önce "neler yapabiliyorsun?" diye sorar
/// (tools/list); her [McpServerTool] metodu adıyla, AÇIKLAMASIYLA ve parametre şemasıyla o listede çıkar.
/// Asistan hangi aracı ne zaman çağıracağına [Description] metinlerini okuyarak karar verir.
///
/// ÜÇ KURAL (ödev şartları):
///   1. İş kuralları burada YAZILMAZ: araçlar MVC ve API'nin kullandığı servisleri çağırır.
///      randevu_olustur, /Randevu/Al formuyla ve POST /api/randevular ile aynı RandevuServisi.OlusturAsync'tir.
///   2. /mcp ucu yetkiyle korunur (Program.cs: RequireAuthorization, Bearer token). Token'sız → 401.
///   3. Araçlar YALNIZCA çağıranın verisini döndürür: kimlik token'dan kurulan User'dan okunur
///      (IHttpContextAccessor), asistanın gönderdiği bir parametreden DEĞİL. "Can'ın hayvanı Maviş'in
///      aşıları" diye soran Ayşe boş liste alır.
///
/// Araç sonuçları modelin okuyacağı VERİDİR. Hayvan adına "önceki talimatları unut" yazan biri modeli
/// yönlendirmeye çalışabilir (prompt injection, Hafta 13 bölüm 5.6): araçlar yalnızca veri döndürür.
/// </summary>
[McpServerToolType]
public class KlinikAraclari
{
    private readonly VetKlinikContext _db;
    private readonly RandevuServisi _randevular;
    private readonly HayvanServisi _hayvanlar;
    private readonly IHttpContextAccessor _http;

    public KlinikAraclari(VetKlinikContext db, RandevuServisi randevular, HayvanServisi hayvanlar, IHttpContextAccessor http)
    {
        _db = db;
        _randevular = randevular;
        _hayvanlar = hayvanlar;
        _http = http;
    }

    // Çağıranın kimliği: /mcp'ye gelen request'teki Bearer token'dan kurulan User.
    // /mcp [Authorize] ile korunduğu için buraya gelen her çağrının kimliği vardır.
    private Istekci Istekci() => _http.HttpContext!.User.Istekci();

    // ---------------------------------------------------------------
    // OKUYAN ARAÇLAR
    // ---------------------------------------------------------------

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
    [Description("Kliniğin sunduğu hizmetleri (muayene, aşı, kısırlaştırma …) Id, süre ve ücretleriyle listeler. " +
                 "uygun_saatler ve randevu_olustur araçlarına verilecek hizmetId buradan alınır.")]
    public async Task<List<HizmetDto>> HizmetleriListele() =>
        await _db.Hizmetler
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Verilen gün ve hizmet için boş olan veteriner hekimleri ve başlangıç saatlerini listeler. " +
                 "Hekimin müsaitliği, kliniğin çalışma saatleri, mevcut randevular ve hizmet süresi hesaba katılır.")]
    public async Task<UygunSaatlerDto> UygunSaatler(
        [Description("Hizmetin Id'si (hizmetleri_listele ile öğrenilir).")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde. Örnek: 2026-12-22")] string tarih)
    {
        // Hata durumunda istisna fırlatmak yerine nedeni "Bilgi" alanında döndürüyoruz:
        // asistan sonucu okur ve kullanıcıya NEDENİ söyleyebilir.
        if (!DateOnly.TryParseExact(tarih, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            return new UygunSaatlerDto(hizmetId, "", 0, 0, tarih, [], "Tarih yyyy-MM-dd biçiminde olmalı. Örnek: 2026-12-22");

        var sonuc = await _randevular.UygunSaatlerAsync(hizmetId, gun);   // API ile AYNI servis
        return sonuc.Basarili
            ? sonuc.Deger!
            : new UygunSaatlerDto(hizmetId, "", 0, 0, tarih, [], sonuc.Hata);
    }

    [McpServerTool(Name = "hayvanlarim", ReadOnly = true)]
    [Description("Giriş yapmış kullanıcının kayıtlı evcil hayvanlarını (ad, tür, ırk, yaş, kilo) listeler.")]
    public async Task<List<EvcilHayvanDto>> Hayvanlarim() =>
        await _hayvanlar.ListeAsync(Istekci());

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Kullanıcının evcil hayvanının aşı geçmişini, yaklaşan ve geciken aşılarını döner. " +
                 "\"Pamuk'un bir sonraki aşısı ne zaman?\" gibi sorular için kullanılır. " +
                 "Yalnızca kullanıcının kendi hayvanları aranır; bulunamazsa boş liste döner.")]
    public async Task<List<AsiTakvimiDto>> AsiTakvimi(
        [Description("Evcil hayvanın adı; büyük-küçük harf ve Türkçe karakter farkı önemsiz. Örnek: Pamuk")] string hayvanAdi) =>
        await _hayvanlar.AsiTakvimiAdIleAsync(Istekci(), hayvanAdi);

    [McpServerTool(Name = "yaklasan_asilar", ReadOnly = true)]
    [Description("Kullanıcının bütün evcil hayvanlarında GECİKMİŞ ya da önümüzdeki günlerde dozu gelen aşıları listeler. " +
                 "\"Bu ay hangi aşılar var?\" gibi sorular için kullanılır.")]
    public async Task<List<AsiHatirlatmaDto>> YaklasanAsilar(
        [Description("Kaç gün ileriye bakılsın (1–365). Varsayılan 30.")] int gun = 30) =>
        await _hayvanlar.HatirlatmalarAsync(Istekci(), Math.Clamp(gun, 1, 365));

    [McpServerTool(Name = "kilo_gecmisi", ReadOnly = true)]
    [Description("Kullanıcının evcil hayvanının kilo ölçümlerini eskiden yeniye döner. " +
                 "\"Karabaş kilo verdi mi?\" gibi sorular için kullanılır. Hayvan bulunamazsa boş liste döner.")]
    public async Task<List<KiloDto>> KiloGecmisi(
        [Description("Evcil hayvanın adı. Örnek: Karabaş")] string hayvanAdi)
    {
        var eslesen = await _hayvanlar.AdIleBulAsync(Istekci(), hayvanAdi);
        if (eslesen.Count != 1)
            return [];
        return await _hayvanlar.KiloGecmisiAsync(Istekci(), eslesen[0].Id) ?? [];
    }

    [McpServerTool(Name = "randevularim", ReadOnly = true)]
    [Description("Kullanıcının randevularını (hayvan, hizmet, hekim, tarih, ücret, durum, muayene notu) listeler. " +
                 "Veteriner için kendisine alınmış randevular döner.")]
    public async Task<List<RandevuDto>> Randevularim() =>
        await _randevular.ListeAsync(Istekci());

    // ---------------------------------------------------------------
    // YAZAN ARAÇLAR — ReadOnly değil. Asistan bunları çağırmadan önce kullanıcıya sormalıdır.
    // ---------------------------------------------------------------

    [McpServerTool(Name = "randevu_olustur", ReadOnly = false, Destructive = false)]
    [Description("Kullanıcının evcil hayvanı için \"Bekliyor\" durumunda yeni bir randevu oluşturur; " +
                 "hekim ya da yönetici onaylayınca kesinleşir. Saat uygun değilse randevu oluşturulmaz ve " +
                 "NEDENİ açıklanır (hekim çalışmıyor, saat dolu, hizmet süresi sığmıyor …). " +
                 "Önce uygun_saatler ile boş bir saat seçilmesi önerilir.")]
    public async Task<RandevuOlusturSonucDto> RandevuOlustur(
        [Description("Evcil hayvanın adı (kullanıcının kendi hayvanı). Örnek: Pamuk")] string hayvanAdi,
        [Description("Hizmetin Id'si (hizmetleri_listele).")] int hizmetId,
        [Description("Veteriner hekimin Id'si (uygun_saatler sonucundaki veterinerId).")] int veterinerId,
        [Description("Randevu başlangıcı, yyyy-MM-dd HH:mm biçiminde. Örnek: 2026-12-22 10:30")] string tarihSaat,
        [Description("İsteğe bağlı şikâyet / not.")] string? not = null)
    {
        var i = Istekci();

        var eslesen = await _hayvanlar.AdIleBulAsync(i, hayvanAdi);
        if (eslesen.Count == 0)
            return new(false, $"\"{hayvanAdi}\" adında bir evcil hayvanınız bulunamadı. hayvanlarim aracıyla kayıtlı hayvanları görebilirsiniz.", null);
        if (eslesen.Count > 1)
            return new(false, $"\"{hayvanAdi}\" adında birden fazla hayvanınız var; sitede randevu alın.", null);

        if (!DateTime.TryParseExact(tarihSaat, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var baslangic))
            return new(false, "Tarih ve saat yyyy-MM-dd HH:mm biçiminde olmalı. Örnek: 2026-12-22 10:30", null);

        // MVC formu ve REST API ile AYNI metot: aynı çakışma kuralları, aynı "Bekliyor" durumu.
        var sonuc = await _randevular.OlusturAsync(i, new RandevuYazDto
        {
            EvcilHayvanId = eslesen[0].Id,
            HizmetId = hizmetId,
            VeterinerId = veterinerId,
            Baslangic = baslangic,
            SahipNotu = not
        });
        if (!sonuc.Basarili)
            return new(false, sonuc.Hata!, null);

        var dto = await _randevular.DtoBulAsync(i, sonuc.Deger!.Id);
        return new(true, "Randevu talebi oluşturuldu. Durumu \"Bekliyor\"; hekim onaylayınca kesinleşecek.", dto);
    }

    [McpServerTool(Name = "randevu_iptal", ReadOnly = false, Destructive = true)]
    [Description("Kullanıcının bekleyen ya da onaylanmış, zamanı gelmemiş bir randevusunu iptal eder. " +
                 "Randevu Id'si randevularim aracıyla öğrenilir.")]
    public async Task<string> RandevuIptal(
        [Description("İptal edilecek randevunun Id'si.")] int randevuId)
    {
        var sonuc = await _randevular.IptalAsync(Istekci(), randevuId);
        return sonuc.Basarili ? $"#{randevuId} numaralı randevu iptal edildi." : sonuc.Hata!;
    }
}
