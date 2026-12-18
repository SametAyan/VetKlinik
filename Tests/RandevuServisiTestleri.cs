using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;
using Xunit;
using static VetKlinik.Tests.TestVeritabani;

namespace VetKlinik.Tests;

/// <summary>
/// Randevu iş kurallarının testleri. Her test AAA düzenindedir:
///   Arrange (hazırla) → Act (çalıştır) → Assert (doğrula)
/// </summary>
public class RandevuServisiTestleri
{
    private static RandevuYazDto Istek(EvcilHayvan h, int vet, int hizmet, DateTime bas) =>
        new() { EvcilHayvanId = h.Id, VeterinerId = vet, HizmetId = hizmet, Baslangic = bas };

    // ---------------------------------------------------------------
    // Kesişme hesabı
    // ---------------------------------------------------------------

    [Fact]
    public void Kesisir_UcUcaDegenAraliklar_CakismaSayilmaz()
    {
        var on = new DateTime(2030, 1, 7, 10, 0, 0);
        // [10:00, 10:30) ile [10:30, 11:00) uç uca değer: çakışma DEĞİL
        Assert.False(RandevuServisi.Kesisir(on, on.AddMinutes(30), on.AddMinutes(30), on.AddMinutes(60)));
        // [10:00, 10:30) ile [10:15, 10:45) kesişir
        Assert.True(RandevuServisi.Kesisir(on, on.AddMinutes(30), on.AddMinutes(15), on.AddMinutes(45)));
        // Biri ötekinin içinde
        Assert.True(RandevuServisi.Kesisir(on, on.AddMinutes(120), on.AddMinutes(30), on.AddMinutes(45)));
    }

    // ---------------------------------------------------------------
    // Uygun saatler
    // ---------------------------------------------------------------

    [Fact]
    public async Task UygunSaatler_HizmetSuresiMusaitlikAraligininSonunaSigmali()
    {
        using var t = new TestVeritabani();
        var pazartesi = Sonraki(DayOfWeek.Monday);

        var sonuc = await t.RandevuServisi().UygunSaatlerAsync(GenelMuayene, pazartesi, Elif);

        Assert.True(sonuc.Basarili);
        var saatler = Assert.Single(sonuc.Deger!.Hekimler).Saatler;
        Assert.Contains("09:00", saatler);
        Assert.Contains("11:30", saatler);       // 11:30–12:00 sığar
        Assert.DoesNotContain("11:45", saatler); // 11:45–12:15, 12:00'de biten aralığa sığmaz
        Assert.DoesNotContain("12:30", saatler); // öğle arası
        Assert.Contains("16:30", saatler);
        Assert.DoesNotContain("16:45", saatler);
    }

    [Fact]
    public async Task UygunSaatler_DoluSaatVeKesisenSaatlerListedeCikmaz()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var pamuk = t.Hayvan(ayse, "Pamuk");
        var pazartesi = Sonraki(DayOfWeek.Monday);
        var servis = t.RandevuServisi();
        await servis.OlusturAsync(ayse, Istek(pamuk, Elif, GenelMuayene, Saat(pazartesi, 10)));   // 10:00–10:30 dolu

        var saatler = (await servis.UygunSaatlerAsync(GenelMuayene, pazartesi, Elif)).Deger!.Hekimler[0].Saatler;

        Assert.Contains("09:30", saatler);        // 09:30–10:00 uç uca, serbest
        Assert.DoesNotContain("09:45", saatler);  // 09:45–10:15 kesişir
        Assert.DoesNotContain("10:00", saatler);
        Assert.DoesNotContain("10:15", saatler);
        Assert.Contains("10:30", saatler);
    }

    [Fact]
    public async Task UygunSaatler_GecmisTarih_Reddedilir()
    {
        using var t = new TestVeritabani();
        var dun = DateOnly.FromDateTime(DateTime.Today).AddDays(-1);

        var sonuc = await t.RandevuServisi().UygunSaatlerAsync(GenelMuayene, dun);

        Assert.False(sonuc.Basarili);
    }

    // ---------------------------------------------------------------
    // Randevu oluşturma ve çakışma nedenleri
    // ---------------------------------------------------------------

    [Fact]
    public async Task Olustur_UygunSaat_BekliyorDurumundaOlusurVeUcretKopyalanir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var pamuk = t.Hayvan(ayse, "Pamuk");

        var sonuc = await t.RandevuServisi().OlusturAsync(ayse, Istek(pamuk, Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Monday), 9)));

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(RandevuDurumu.Bekliyor, sonuc.Deger!.Durum);
        Assert.Equal(30, sonuc.Deger.SureDakika);
        Assert.Equal(600m, sonuc.Deger.Ucret);

        // Hizmetin fiyatı sonradan değişse de randevunun ücreti DEĞİŞMEZ (kopyalandı)
        t.Db.Hizmetler.Find(GenelMuayene)!.Ucret = 999;
        await t.Db.SaveChangesAsync();
        Assert.Equal(600m, t.Db.Randevular.Find(sonuc.Deger.Id)!.Ucret);
    }

    [Fact]
    public async Task Olustur_HekiminDoluSaati_ReddedilirVeNedeniSoylenir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var can = t.Uye("can");
        var servis = t.RandevuServisi();
        var bas = Saat(Sonraki(DayOfWeek.Monday), 10);
        await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, bas));

        // Başka bir üye, aynı hekime 15 dakika sonrasına (kesişen) randevu istiyor
        var sonuc = await servis.OlusturAsync(can, Istek(t.Hayvan(can, "Maviş"), Elif, GenelMuayene, bas.AddMinutes(15)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("başka bir randevusu var", sonuc.Hata);
        Assert.Contains("10:00", sonuc.Hata);
    }

    [Fact]
    public async Task Olustur_HekimBuHizmetiVermiyor_Reddedilir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");

        // Zeynep Arslan kısırlaştırma yapmıyor
        var sonuc = await t.RandevuServisi().OlusturAsync(ayse,
            Istek(t.Hayvan(ayse, "Pamuk"), Zeynep, Kisirlastirma, Saat(Sonraki(DayOfWeek.Tuesday), 10)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("vermiyor", sonuc.Hata);
    }

    [Fact]
    public async Task Olustur_HizmetSuresiMusaitligeSigmiyor_Reddedilir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");

        // Zeynep Salı 09–17 çalışır; 60 dakikalık diş temizliği 16:30'da başlarsa 17:30'da biter
        var sonuc = await t.RandevuServisi().OlusturAsync(ayse,
            Istek(t.Hayvan(ayse, "Pamuk"), Zeynep, DisTemizligi, Saat(Sonraki(DayOfWeek.Tuesday), 16, 30)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("sığmıyor", sonuc.Hata);
    }

    [Fact]
    public async Task Olustur_KlinikKapaliGun_Reddedilir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");

        var sonuc = await t.RandevuServisi().OlusturAsync(ayse,
            Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Sunday), 11)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("kapalı", sonuc.Hata);
    }

    [Fact]
    public async Task Olustur_GecmisSaat_Reddedilir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");

        var sonuc = await t.RandevuServisi().OlusturAsync(ayse,
            Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, DateTime.Today.AddDays(-7).AddHours(10)));

        Assert.False(sonuc.Basarili);
        Assert.Contains("Geçmiş", sonuc.Hata);
    }

    // ---------------------------------------------------------------
    // Yetki: IDOR ve onay
    // ---------------------------------------------------------------

    [Fact]
    public async Task Olustur_BaskasininHayvani_BulunamadiDoner()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var can = t.Uye("can");
        var mavis = t.Hayvan(can, "Maviş");

        // Ayşe, Can'ın hayvanının Id'sini yazarak randevu almaya çalışıyor
        var sonuc = await t.RandevuServisi().OlusturAsync(ayse, Istek(mavis, Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Monday), 9)));

        Assert.False(sonuc.Basarili);
        Assert.Equal("Evcil hayvan bulunamadı.", sonuc.Hata);
    }

    [Fact]
    public async Task Erisilebilir_UyeYalnizcaKendiRandevulariniGorur()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var can = t.Uye("can");
        var servis = t.RandevuServisi();
        var pazartesi = Sonraki(DayOfWeek.Monday);
        var aysenin = (await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(pazartesi, 9)))).Deger!;
        var canin = (await servis.OlusturAsync(can, Istek(t.Hayvan(can, "Maviş"), Elif, GenelMuayene, Saat(pazartesi, 10)))).Deger!;

        var gorunen = servis.Erisilebilir(ayse).Select(r => r.Id).ToList();

        Assert.Contains(aysenin.Id, gorunen);
        Assert.DoesNotContain(canin.Id, gorunen);
        Assert.Null(await servis.DtoBulAsync(ayse, canin.Id));   // /api/randevular/{id} → 404
        Assert.Equal(2, servis.Erisilebilir(Admin()).Count());   // Admin hepsini görür
    }

    [Fact]
    public async Task Onayla_YalnizcaIlgiliVeterinerOnaylayabilir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var elif = t.VeterinerHesabi(Elif, "elif");
        var mehmet = t.VeterinerHesabi(Mehmet, "mehmet");
        var servis = t.RandevuServisi();
        var r = (await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Monday), 9)))).Deger!;

        var mehmetinDenemesi = await servis.OnaylaAsync(mehmet, r.Id);   // başka hekimin randevusu
        var uyeninDenemesi = await servis.OnaylaAsync(ayse, r.Id);       // üye onaylayamaz
        var elifinOnayi = await servis.OnaylaAsync(elif, r.Id);

        Assert.False(mehmetinDenemesi.Basarili);
        Assert.False(uyeninDenemesi.Basarili);
        Assert.True(elifinOnayi.Basarili, elifinOnayi.Hata);
        Assert.Equal(RandevuDurumu.Onaylandi, t.Db.Randevular.Find(r.Id)!.Durum);
    }

    [Fact]
    public async Task Reddet_ReddedilenRandevuSaatiYenidenBosalir()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var servis = t.RandevuServisi();
        var pazartesi = Sonraki(DayOfWeek.Monday);
        var r = (await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(pazartesi, 10)))).Deger!;

        var ret = await servis.ReddetAsync(Admin(), r.Id, "Hekim izinli");
        var saatler = (await servis.UygunSaatlerAsync(GenelMuayene, pazartesi, Elif)).Deger!.Hekimler[0].Saatler;

        Assert.True(ret.Basarili, ret.Hata);
        Assert.Contains("10:00", saatler);
    }

    [Fact]
    public async Task Reddet_NedenYazilmadan_Reddedilemez()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var servis = t.RandevuServisi();
        var r = (await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Monday), 10)))).Deger!;

        var sonuc = await servis.ReddetAsync(Admin(), r.Id, "  ");

        Assert.False(sonuc.Basarili);
        Assert.Equal(RandevuDurumu.Bekliyor, t.Db.Randevular.Find(r.Id)!.Durum);
    }

    [Fact]
    public async Task MuayeneNotu_SaatiGelmemisRandevuya_Yazilamaz()
    {
        using var t = new TestVeritabani();
        var ayse = t.Uye("ayse");
        var elif = t.VeterinerHesabi(Elif, "elif");
        var servis = t.RandevuServisi();
        var r = (await servis.OlusturAsync(ayse, Istek(t.Hayvan(ayse, "Pamuk"), Elif, GenelMuayene, Saat(Sonraki(DayOfWeek.Monday), 10)))).Deger!;
        await servis.OnaylaAsync(elif, r.Id);

        var sonuc = await servis.MuayeneNotuYazAsync(elif, r.Id, "Genel durum iyi.");

        Assert.False(sonuc.Basarili);
        Assert.Contains("saati gelmeden", sonuc.Hata);
    }
}
