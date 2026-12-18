using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

// =================================================================
// VetKlinik API ve MCP istemcisi (Hafta 13 ders notu bölüm 3 ve 5.5)
//
// Bir mobil uygulamanın ya da yapay zekâ asistanının yapacağını yapar: adresleri bilir, JSON
// gönderir, durum kodlarına bakar; sonra MCP ile araçları keşfedip çağırır.
// Sunucu adresi: komut satırı argümanı ya da varsayılan http://localhost:5080/
// =================================================================

var adres = args.Length > 0 ? args[0] : "http://localhost:5080/";
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
using var http = new HttpClient { BaseAddress = new Uri(adres) };

try
{
    Baslik("1. Herkese açık: hizmetler — GET /api/hizmetler");
    var hizmetler = await http.GetFromJsonAsync<List<HizmetDto>>("api/hizmetler") ?? [];
    foreach (var h in hizmetler)
        Console.WriteLine($"  {h.Id,2}  {h.Ad,-22} {h.SureDakika,4} dk {h.Ucret,9:N2} TL");

    Baslik("2. LINQ ile süzme: dermatoloji uzmanı hekimler — GET /api/veterinerler?uzmanlikId=4");
    var hekimler = await http.GetFromJsonAsync<List<VeterinerDto>>("api/veterinerler?uzmanlikId=4") ?? [];
    foreach (var v in hekimler)
        Console.WriteLine($"  {v.Id,2}  {v.AdSoyad} · {string.Join(", ", v.Uzmanliklar)}");

    Baslik("3. Olmayan hizmet — GET /api/hizmetler/999");
    Yaz(await http.GetAsync("api/hizmetler/999"));

    Baslik("4. Token'sız: hayvanlarım — GET /api/hayvanlar");
    Yaz(await http.GetAsync("api/hayvanlar"));

    Baslik("5. Giriş — POST /api/hesap/login (ayse@vetklinik.test)");
    var cevap = await http.PostAsJsonAsync("api/hesap/login", new { email = "ayse@vetklinik.test", password = "Demo2026" });
    Yaz(cevap);
    var token = await cevap.Content.ReadFromJsonAsync<TokenCevabi>();
    Console.WriteLine($"  token: {token!.AccessToken[..24]}…  ({token.ExpiresIn} saniye geçerli)");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

    Baslik("6. Token'la: hayvanlarım ve Pamuk'un aşı takvimi");
    var hayvanlar = await http.GetFromJsonAsync<List<HayvanDto>>("api/hayvanlar") ?? [];
    foreach (var h in hayvanlar)
        Console.WriteLine($"  {h.Id,2}  {h.Ad} ({h.Tur}, {h.YasYil} yaş)");
    var pamuk = hayvanlar.FirstOrDefault(h => h.Ad == "Pamuk");
    if (pamuk is not null)
    {
        var takvim = await http.GetFromJsonAsync<AsiTakvimi>($"api/hayvanlar/{pamuk.Id}/asilar");
        foreach (var a in takvim!.Yaklasan)
            Console.WriteLine($"  yaklaşan: {a.AsiAdi} → {a.SonrakiDozTarihi} ({a.Durum})");
    }

    Baslik("7. Uygun saat bul ve randevu al — GET /api/musaitlik, POST /api/randevular");
    var gun = DateTime.Today.AddDays(1);
    while (gun.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) gun = gun.AddDays(1);
    var musait = await http.GetFromJsonAsync<UygunSaatler>($"api/musaitlik?hizmetId=1&tarih={gun:yyyy-MM-dd}");
    var ilk = musait!.Hekimler.FirstOrDefault();
    if (ilk is not null && pamuk is not null)
    {
        Console.WriteLine($"  {musait.Tarih}: {ilk.AdSoyad} → {string.Join(" ", ilk.Saatler.Take(6))} …");
        var istek = new { evcilHayvanId = pamuk.Id, hizmetId = 1, veterinerId = ilk.VeterinerId, baslangic = $"{musait.Tarih}T{ilk.Saatler[0]}" };
        cevap = await http.PostAsJsonAsync("api/randevular", istek);
        Yaz(cevap);
        Console.WriteLine($"  Location: {cevap.Headers.Location}");
        var randevu = await cevap.Content.ReadFromJsonAsync<RandevuDto>();
        Console.WriteLine($"  {randevu!.Hayvan} · {randevu.Hizmet} · {randevu.Veteriner} · {randevu.Baslangic} · {randevu.Durum}");

        Baslik("8. Aynı saate ikinci randevu — 400 ve NEDENİ");
        cevap = await http.PostAsJsonAsync("api/randevular", istek);
        Yaz(cevap);
        Console.WriteLine($"  {await cevap.Content.ReadAsStringAsync()}");

        Baslik("9. Randevuyu geri iptal et — POST /api/randevular/{id}/iptal");
        Yaz(await http.PostAsync($"api/randevular/{randevu.Id}/iptal", null));
    }

    Baslik("10. MCP — /mcp (token'la). Araçları keşfet, sonra çağır");
    var tasima = new HttpClientTransport(new HttpClientTransportOptions
    {
        Endpoint = new Uri(http.BaseAddress!, "mcp"),
        AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = $"Bearer {token.AccessToken}" }
    });
    await using var mcp = await McpClient.CreateAsync(tasima);

    var araclar = await mcp.ListToolsAsync();   // tools/list
    foreach (var arac in araclar)
        Console.WriteLine($"  araç: {arac.Name}");

    var sonuc = await mcp.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = "pamuk" });   // tools/call
    Console.WriteLine("  asi_takvimi(\"pamuk\") →");
    Console.WriteLine(Girintile(sonuc.Content.OfType<TextContentBlock>().First().Text));

    // IDOR denemesi: Maviş başka bir üyenin (can@) hayvanı. Ayşe'nin token'ıyla boş liste dönmeli.
    sonuc = await mcp.CallToolAsync("asi_takvimi", new Dictionary<string, object?> { ["hayvanAdi"] = "Maviş" });
    Console.WriteLine($"  asi_takvimi(\"Maviş\") → {sonuc.Content.OfType<TextContentBlock>().First().Text}   (başkasının hayvanı: boş)");
}
catch (HttpRequestException e)
{
    Console.WriteLine();
    Console.WriteLine(e.StatusCode is null
        ? $"✗ Bağlantı kurulamadı: {e.Message}\n  VetKlinik {adres} adresinde çalışıyor mu?"
        : $"✗ Sunucu {(int)e.StatusCode} {e.StatusCode} döndürdü: {e.Message}");
}

static void Baslik(string metin)
{
    Console.WriteLine();
    Console.WriteLine(metin);
}

static void Yaz(HttpResponseMessage cevap) => Console.WriteLine($"  {(int)cevap.StatusCode} {cevap.StatusCode}");

string Girintile(string metin)
{
    try { metin = JsonSerializer.Serialize(JsonDocument.Parse(metin), json); } catch (JsonException) { }
    return string.Join("\n", metin.Split('\n').Select(s => "    " + s));
}

// İstemcinin KENDİ sınıfları: sunucudakileri tanımaz, yalnızca JSON alan adları tutsun yeter.
record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);
record VeterinerDto(int Id, string AdSoyad, string Unvan, List<string> Uzmanliklar, List<string> Hizmetler);
record HayvanDto(int Id, string Ad, string Tur, string? Irk, string DogumTarihi, int YasYil, decimal Kilo);
record AsiDto(int Id, string AsiAdi, string YapildigiTarih, string? SonrakiDozTarihi, string? Not, string Durum);
record AsiTakvimi(int HayvanId, string HayvanAdi, List<AsiDto> Gecmis, List<AsiDto> Yaklasan, List<AsiDto> Geciken);
record UygunHekim(int VeterinerId, string AdSoyad, List<string> Saatler);
record UygunSaatler(int HizmetId, string Hizmet, int SureDakika, decimal Ucret, string Tarih, List<UygunHekim> Hekimler, string? Bilgi);
record RandevuDto(int Id, string Hayvan, string Hizmet, string Veteriner, string Baslangic, string Bitis, int SureDakika, decimal Ucret, string Durum, string? MuayeneNotu, string? RedNedeni);
record TokenCevabi(string AccessToken, int ExpiresIn);
