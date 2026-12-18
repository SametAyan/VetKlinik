using VetKlinik.Models;
using VetKlinik.Services;
using Xunit;

namespace VetKlinik.Tests;

public class HayvanServisiTestleri
{
    private static readonly DateOnly Bugun = DateOnly.FromDateTime(DateTime.Today);

    [Fact]
    public void Takvim_HerAsininYalnizcaEnSonKaydinaBakar()
    {
        // Kuduz geçen yıl yapılmış (sonraki doz GEÇMİŞTE), bu yıl TEKRAR yapılmış (sonraki doz ileride).
        // Eski kayıt "gecikmiş" sayılmamalı: aşı zaten yenilenmiş.
        var asilar = new List<AsiKaydi>
        {
            new() { Id = 1, AsiAdi = "Kuduz Aşısı", YapildigiTarih = Bugun.AddYears(-1), SonrakiDozTarihi = Bugun.AddDays(-10) },
            new() { Id = 2, AsiAdi = "kuduz aşısı", YapildigiTarih = Bugun.AddDays(-10), SonrakiDozTarihi = Bugun.AddYears(1) },
            new() { Id = 3, AsiAdi = "Karma Aşı",   YapildigiTarih = Bugun.AddMonths(-13), SonrakiDozTarihi = Bugun.AddMonths(-1) },
            new() { Id = 4, AsiAdi = "Lösemi",      YapildigiTarih = Bugun.AddYears(-2), SonrakiDozTarihi = null }
        };

        var takvim = HayvanServisi.Takvim(1, "Pamuk", asilar);

        Assert.Equal(4, takvim.Gecmis.Count);                         // geçmişte HEPSİ görünür
        var yaklasan = Assert.Single(takvim.Yaklasan);                // yalnızca yenilenmiş kuduz
        Assert.Equal(2, yaklasan.Id);
        var geciken = Assert.Single(takvim.Geciken);                  // yalnızca karma aşı
        Assert.Equal("Karma Aşı", geciken.AsiAdi);
    }

    [Theory]
    [InlineData(null, "Tek doz")]
    [InlineData(0, "Bugün")]
    [InlineData(5, "5 gün kaldı")]
    [InlineData(-3, "3 gün gecikti")]
    public void AsiDurumu_KalanGuneGoreMetin(int? kalanGun, string beklenen)
    {
        DateOnly? sonraki = kalanGun is null ? null : Bugun.AddDays(kalanGun.Value);
        Assert.Equal(beklenen, HayvanServisi.AsiDurumu(sonraki, Bugun));
    }

    [Fact]
    public async Task AsiTakvimiAdIle_TurkceHarfDuyarsizVeYalnizcaKendiHayvani()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var can = t.Uye("can");
        t.Hayvan(ayse, "İnci");
        t.Hayvan(can, "Maviş");
        var servis = t.HayvanServisi();

        var kendi = await servis.AsiTakvimiAdIleAsync(ayse, "inci");       // İ/i Türkçe eşleşmeli
        var baskasinin = await servis.AsiTakvimiAdIleAsync(ayse, "Maviş");  // Can'ın hayvanı

        Assert.Single(kendi);
        Assert.Empty(baskasinin);   // MCP asi_takvimi aracı da bu metodu kullanır
    }

    [Fact]
    public async Task Erisilebilir_VeterinerYalnizcaKendisineRandevuAlinmisHayvanlariGorur()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var elif = t.VeterinerHesabi(TestVeritabani.Elif, "elif");
        var pamuk = t.Hayvan(ayse, "Pamuk");
        var karabas = t.Hayvan(ayse, "Karabaş");
        await t.RandevuServisi().OlusturAsync(ayse, new()
        {
            EvcilHayvanId = pamuk.Id, VeterinerId = TestVeritabani.Elif, HizmetId = TestVeritabani.GenelMuayene,
            Baslangic = TestVeritabani.Saat(TestVeritabani.Sonraki(DayOfWeek.Monday), 9)
        });

        var gorunen = t.HayvanServisi().Erisilebilir(elif).Select(h => h.Id).ToList();

        Assert.Contains(pamuk.Id, gorunen);
        Assert.DoesNotContain(karabas.Id, gorunen);
    }

    [Fact]
    public async Task SonKiloyuGuncelle_EnYeniTarihliOlcumuAlir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var pamuk = t.Hayvan(ayse, "Pamuk");
        t.Db.KiloOlcumleri.AddRange(
            new KiloOlcumu { EvcilHayvanId = pamuk.Id, Tarih = Bugun.AddMonths(-2), Kilo = 3.8m },
            new KiloOlcumu { EvcilHayvanId = pamuk.Id, Tarih = Bugun, Kilo = 4.3m },
            new KiloOlcumu { EvcilHayvanId = pamuk.Id, Tarih = Bugun.AddMonths(-1), Kilo = 4.0m });   // sonradan girilmiş eski ölçüm
        await t.Db.SaveChangesAsync();

        await t.HayvanServisi().SonKiloyuGuncelleAsync(pamuk);

        Assert.Equal(4.3m, pamuk.Kilo);   // en son EKLENEN değil, en son TARİHLİ ölçüm
    }

    [Fact]
    public async Task KiloGecmisi_BaskasininHayvani_NullDoner()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var can = t.Uye("can");
        var mavis = t.Hayvan(can, "Maviş");

        var sonuc = await t.HayvanServisi().KiloGecmisiAsync(ayse, mavis.Id);

        Assert.Null(sonuc);   // API: GET /api/hayvanlar/{id}/kilolar → 404
    }
}
