using TavlaApp.Models;

namespace TavlaApp.Services;

/// <summary>
/// Tavla oyun mantığını yöneten servis.
/// Hamle doğrulama, zar atma, taş taşıma ve oyun durumu kontrolü sağlar.
/// </summary>
public sealed class GameManager
{
    private static readonly Random _random = new();

    // ═══════════════════════════════════════════════════════════════════════
    //  ZAR
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>İki zar atar. Çift gelirse 4 hamle hakkı verir.</summary>
    public (int Zar1, int Zar2, List<int> KullanilabilirZarlar) ZarAt()
    {
        int z1 = _random.Next(1, 7);
        int z2 = _random.Next(1, 7);

        var zarlar = z1 == z2
            ? new List<int> { z1, z1, z1, z1 }   // Çift (dublör)
            : new List<int> { z1, z2 };

        return (z1, z2, zarlar);
    }

    /// <summary>Zarları tahtaya uygular.</summary>
    public void ZarlariUygula(TavlaTahtasi tahta, int zar1, int zar2)
    {
        var zarlar = zar1 == zar2
            ? new List<int> { zar1, zar1, zar1, zar1 }
            : new List<int> { zar1, zar2 };

        tahta.Zarlar = [zar1, zar2];
        tahta.KalanZarlar = zarlar;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HAMLE DOĞRULAMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Belirtilen hamlenin geçerli olup olmadığını kontrol eder.
    /// </summary>
    /// <param name="tahta">Tahtanın mevcut durumu.</param>
    /// <param name="nereden">Pulun bulunduğu hane (0-23) veya -1 (bardan giriş).</param>
    /// <param name="nereye">Hedef hane (0-23) veya -1 (bear-off / dışarı çıkarma).</param>
    /// <param name="renk">Hamle yapan oyuncunun pul rengi.</param>
    /// <returns>Doğrulama sonucu.</returns>
    public HamleDogrulama HamleGecerliMi(TavlaTahtasi tahta, int nereden, int nereye, PulRenk renk)
    {
        // ── 1) Sıra doğru oyuncuda mı? ─────────────────────────────────
        bool beklenenBeyaz = tahta.SiraBeyazda;
        if ((renk == PulRenk.Beyaz) != beklenenBeyaz)
            return HamleDogrulama.Basarisiz("Sıra sizde değil.");

        // ── 2) Kalan zar var mı? ───────────────────────────────────────
        if (tahta.KalanZarlar.Count == 0)
            return HamleDogrulama.Basarisiz("Kullanılabilir zar kalmadı.");

        // ── 3) Kırık pul kontrolü: barda taş varsa önce onu sokmalı ───
        int kirik = renk == PulRenk.Beyaz ? tahta.BeyazKirik : tahta.SiyahKirik;
        if (kirik > 0 && nereden != -1)
            return HamleDogrulama.Basarisiz("Barda kırık pulunuz var. Önce onu oyuna sokmalısınız.");

        // ── 4) Bardan giriş ────────────────────────────────────────────
        if (nereden == -1)
            return BarGirisDogrula(tahta, nereye, renk);

        // ── 5) Dışarı çıkarma (bear-off) ──────────────────────────────
        if (nereye == -1)
            return BearOffDogrula(tahta, nereden, renk);

        // ── 6) Normal hamle ────────────────────────────────────────────
        return NormalHamleDogrula(tahta, nereden, nereye, renk);
    }

    // ── Bardan Giriş ────────────────────────────────────────────────────

    private HamleDogrulama BarGirisDogrula(TavlaTahtasi tahta, int nereye, PulRenk renk)
    {
        // Beyaz: 0-5 (rakip ev bölgesi), Siyah: 18-23 (rakip ev bölgesi)
        int zarDeger;
        if (renk == PulRenk.Beyaz)
        {
            if (nereye < 0 || nereye > 5)
                return HamleDogrulama.Basarisiz("Beyaz barda iken sadece 0-5 arası hanelere girebilir.");
            zarDeger = nereye + 1; // hane 0 → zar 1, hane 5 → zar 6
        }
        else
        {
            if (nereye < 18 || nereye > 23)
                return HamleDogrulama.Basarisiz("Siyah barda iken sadece 18-23 arası hanelere girebilir.");
            zarDeger = 24 - nereye; // hane 23 → zar 1, hane 18 → zar 6
        }

        if (!tahta.KalanZarlar.Contains(zarDeger))
            return HamleDogrulama.Basarisiz($"Bu hamle için {zarDeger} zarına ihtiyacınız var, ama elinizde yok.");

        // Hedef hane kapalı mı?
        if (HaneKapaliMi(tahta, nereye, renk))
            return HamleDogrulama.Basarisiz("Hedef hane rakip tarafından kapatılmış (2+ pul).");

        return HamleDogrulama.Basarili(zarDeger);
    }

    // ── Dışarı Çıkarma (Bear-off) ───────────────────────────────────────

    private HamleDogrulama BearOffDogrula(TavlaTahtasi tahta, int nereden, PulRenk renk)
    {
        // Tüm pullar ev bölgesinde olmalı
        if (!tahta.TumPullarEvde(renk))
            return HamleDogrulama.Basarisiz("Tüm pullarınız ev bölgesine gelmeden dışarı çıkaramazsınız.");

        // Kaynak hanede pul var mı?
        if (tahta.Haneler[nereden].Renk != renk || tahta.Haneler[nereden].Adet <= 0)
            return HamleDogrulama.Basarisiz("Seçtiğiniz hanede pulunuz yok.");

        // Zar değeri hesapla
        int zarDeger;
        if (renk == PulRenk.Beyaz)
            zarDeger = 24 - nereden; // hane 23 → zar 1, hane 18 → zar 6
        else
            zarDeger = nereden + 1;  // hane 0 → zar 1, hane 5 → zar 6

        // Tam zar var mı?
        if (tahta.KalanZarlar.Contains(zarDeger))
            return HamleDogrulama.Basarili(zarDeger);

        // Tam zar yoksa, daha büyük zar ile en arkadaki pulu çıkarabilir
        int enBuyukZar = tahta.KalanZarlar.Max();
        if (enBuyukZar > zarDeger)
        {
            // Arkada daha uzak pul olmamalı
            bool arkadaPulVar = false;
            if (renk == PulRenk.Beyaz)
            {
                for (int i = 18; i < nereden; i++)
                    if (tahta.Haneler[i].Renk == PulRenk.Beyaz && tahta.Haneler[i].Adet > 0)
                    { arkadaPulVar = true; break; }
            }
            else
            {
                for (int i = nereden + 1; i <= 5; i++)
                    if (tahta.Haneler[i].Renk == PulRenk.Siyah && tahta.Haneler[i].Adet > 0)
                    { arkadaPulVar = true; break; }
            }

            if (!arkadaPulVar)
                return HamleDogrulama.Basarili(enBuyukZar);
        }

        return HamleDogrulama.Basarisiz("Bu hamle için uygun zar değeriniz yok.");
    }

    // ── Normal Hamle ────────────────────────────────────────────────────

    private HamleDogrulama NormalHamleDogrula(TavlaTahtasi tahta, int nereden, int nereye, PulRenk renk)
    {
        // Kaynak hanede pul var mı?
        if (tahta.Haneler[nereden].Renk != renk || tahta.Haneler[nereden].Adet <= 0)
            return HamleDogrulama.Basarisiz("Seçtiğiniz hanede pulunuz yok.");

        // Yön kontrolü: Beyaz ileri (artan), Siyah geri (azalan)
        int fark = renk == PulRenk.Beyaz ? nereye - nereden : nereden - nereye;
        if (fark <= 0)
            return HamleDogrulama.Basarisiz("Pul sadece ileri yönde hareket edebilir.");

        // Zar değeri uyuyor mu?
        if (!tahta.KalanZarlar.Contains(fark))
            return HamleDogrulama.Basarisiz($"Bu hamle için {fark} zarına ihtiyacınız var, ama elinizde yok.");

        // Hedef hane kapalı mı?
        if (HaneKapaliMi(tahta, nereye, renk))
            return HamleDogrulama.Basarisiz("Hedef hane rakip tarafından kapatılmış (2+ pul).");

        return HamleDogrulama.Basarili(fark);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HAMLE UYGULAMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Doğrulanmış hamleyi tahtaya uygular.
    /// Çağırmadan önce <see cref="HamleGecerliMi"/> ile doğrulayın.
    /// </summary>
    /// <returns>Rakip pul kırıldıysa <c>true</c>.</returns>
    public bool HamleUygula(TavlaTahtasi tahta, int nereden, int nereye, PulRenk renk, int kullanilanZar)
    {
        bool kirildi = false;

        // ── Kaynaktan pul çıkar ─────────────────────────────────────────
        if (nereden == -1)
        {
            // Bardan giriş
            if (renk == PulRenk.Beyaz)
                tahta.BeyazKirik--;
            else
                tahta.SiyahKirik--;
        }
        else
        {
            tahta.Haneler[nereden].Adet--;
            if (tahta.Haneler[nereden].Adet == 0)
                tahta.Haneler[nereden].Renk = null;
        }

        // ── Hedefe pul koy ──────────────────────────────────────────────
        if (nereye == -1)
        {
            // Bear-off (dışarı çıkarma)
            if (renk == PulRenk.Beyaz)
                tahta.BeyazDisari++;
            else
                tahta.SiyahDisari++;
        }
        else
        {
            var hedef = tahta.Haneler[nereye];

            // Rakip tek pul varsa → kırma (blot hit)
            PulRenk rakip = renk == PulRenk.Beyaz ? PulRenk.Siyah : PulRenk.Beyaz;
            if (hedef.Renk == rakip && hedef.Adet == 1)
            {
                hedef.Adet = 0;
                hedef.Renk = null;
                if (rakip == PulRenk.Beyaz)
                    tahta.BeyazKirik++;
                else
                    tahta.SiyahKirik++;
                kirildi = true;
            }

            // Pulu yerleştir
            hedef.Renk = renk;
            hedef.Adet++;
        }

        // ── Zar tüket ──────────────────────────────────────────────────
        tahta.KalanZarlar.Remove(kullanilanZar);

        // ── Oyun bitti mi? ──────────────────────────────────────────────
        int disari = renk == PulRenk.Beyaz ? tahta.BeyazDisari : tahta.SiyahDisari;
        if (disari >= 15)
        {
            tahta.OyunBittiMi = true;
            tahta.Kazanan = renk;
        }

        return kirildi;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  SIRA DEĞİŞTİRME
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Sırayı karşı tarafa geçirir ve zarları sıfırlar.</summary>
    public void SiraDegistir(TavlaTahtasi tahta)
    {
        tahta.SiraBeyazda = !tahta.SiraBeyazda;
        tahta.Zarlar.Clear();
        tahta.KalanZarlar.Clear();
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  GEÇERLİ HAMLE LİSTESİ
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Verilen renk için yapılabilecek tüm geçerli hamleleri döndürür.</summary>
    public List<(int Nereden, int Nereye, int Zar)> GecerliHamleleriGetir(TavlaTahtasi tahta, PulRenk renk)
    {
        var hamleler = new List<(int Nereden, int Nereye, int Zar)>();
        var uniqueZarlar = tahta.KalanZarlar.Distinct().ToList();

        foreach (int zar in uniqueZarlar)
        {
            int kirik = renk == PulRenk.Beyaz ? tahta.BeyazKirik : tahta.SiyahKirik;

            if (kirik > 0)
            {
                // Bardan giriş hamleleri
                int hedef = renk == PulRenk.Beyaz ? zar - 1 : 24 - zar;
                if (hedef >= 0 && hedef <= 23)
                {
                    var sonuc = HamleGecerliMi(tahta, -1, hedef, renk);
                    if (sonuc.Gecerli)
                        hamleler.Add((-1, hedef, zar));
                }
            }
            else
            {
                // Normal hamleler
                for (int i = 0; i < 24; i++)
                {
                    if (tahta.Haneler[i].Renk != renk || tahta.Haneler[i].Adet <= 0)
                        continue;

                    int hedef = renk == PulRenk.Beyaz ? i + zar : i - zar;

                    // Normal hamle
                    if (hedef >= 0 && hedef <= 23)
                    {
                        var sonuc = HamleGecerliMi(tahta, i, hedef, renk);
                        if (sonuc.Gecerli)
                            hamleler.Add((i, hedef, zar));
                    }

                    // Bear-off
                    if (tahta.TumPullarEvde(renk))
                    {
                        var sonuc = HamleGecerliMi(tahta, i, -1, renk);
                        if (sonuc.Gecerli)
                            hamleler.Add((i, -1, sonuc.KullanilanZar));
                    }
                }
            }
        }

        return hamleler;
    }

    /// <summary>Oyuncunun yapabileceği hamle var mı?</summary>
    public bool HamleYapilabilirMi(TavlaTahtasi tahta, PulRenk renk) =>
        GecerliHamleleriGetir(tahta, renk).Count > 0;

    // ═══════════════════════════════════════════════════════════════════════
    //  YARDIMCI
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Hedef hane rakip tarafından kapatılmış mı? (2+ pul)</summary>
    private static bool HaneKapaliMi(TavlaTahtasi tahta, int haneIndex, PulRenk oyuncu)
    {
        var hane = tahta.Haneler[haneIndex];
        if (hane.Renk == null || hane.Renk == oyuncu)
            return false;
        return hane.Adet >= 2; // Rakibin 2+ pulu → kapalı
    }
}

// ═══════════════════════════════════════════════════════════════════════════
//  HAMLE DOĞRULAMA SONUCU
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Hamle doğrulama sonucu.</summary>
public sealed class HamleDogrulama
{
    public bool Gecerli { get; init; }
    public string? Mesaj { get; init; }
    public int KullanilanZar { get; init; }

    public static HamleDogrulama Basarili(int zar) =>
        new() { Gecerli = true, KullanilanZar = zar };

    public static HamleDogrulama Basarisiz(string mesaj) =>
        new() { Gecerli = false, Mesaj = mesaj };
}
