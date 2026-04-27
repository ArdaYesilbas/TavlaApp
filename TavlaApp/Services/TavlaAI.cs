using TavlaApp.Models;

namespace TavlaApp.Services;

/// <summary>
/// Basit tavla yapay zekası.
/// Sıra robota geçtiğinde en mantıklı hamleyi seçer.
/// Strateji: ağırlıklı puanlama sistemi ile tüm olası hamle dizilerini değerlendirir.
/// </summary>
public sealed class TavlaAI(GameManager gameManager)
{
    // ═══════════════════════════════════════════════════════════════════════
    //  HAMLE AĞIRLIKLARI (Puanlama parametreleri)
    // ═══════════════════════════════════════════════════════════════════════

    private const int PuanRakipKirma       =  50;  // Rakibin tek pulunu kırmak
    private const int PuanHaneKapatma      =  30;  // Bir haneyi 2+ pulla güvence altına almak
    private const int PuanTekPulBirakma    = -40;  // Tek pul (blot) bırakmak → riskli
    private const int PuanIlerleme         =   5;  // Her adım ilerleme
    private const int PuanBearOff          =  80;  // Pul dışarı çıkarmak
    private const int PuanBarGiris         =  25;  // Bardan tahtaya dönmek
    private const int PuanEvBolgesine      =  15;  // Pulu ev bölgesine getirmek
    private const int PuanKapaliPrimBlok   =  20;  // Art arda kapalı hane (prime) oluşturmak

    // ═══════════════════════════════════════════════════════════════════════
    //  EN İYİ HAMLELERİ SEÇ
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Verilen tahta durumu için robotun yapacağı hamleleri seçer.
    /// Tüm kalan zarlar için en iyi hamle dizisini döndürür.
    /// </summary>
    public List<(int Nereden, int Nereye)> EnIyiHamleleriSec(TavlaTahtasi tahta, PulRenk renk)
    {
        var enIyiHamleler = new List<(int Nereden, int Nereye)>();
        var calismaTahta = tahta.DerinKopya();

        // Her zar için sırayla en iyi hamleyi seç (greedy yaklaşım)
        while (calismaTahta.KalanZarlar.Count > 0)
        {
            var gecerliHamleler = gameManager.GecerliHamleleriGetir(calismaTahta, renk);

            if (gecerliHamleler.Count == 0)
                break;

            // Tüm hamleleri puanla ve en iyisini seç
            var enIyiHamle = gecerliHamleler
                .Select(h => (Hamle: h, Puan: HamlePuanla(calismaTahta, h.Nereden, h.Nereye, renk)))
                .OrderByDescending(x => x.Puan)
                .First();

            // Hamleyi uygula
            gameManager.HamleUygula(
                calismaTahta,
                enIyiHamle.Hamle.Nereden,
                enIyiHamle.Hamle.Nereye,
                renk,
                enIyiHamle.Hamle.Zar);

            enIyiHamleler.Add((enIyiHamle.Hamle.Nereden, enIyiHamle.Hamle.Nereye));
        }

        return enIyiHamleler;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HAMLE PUANLAMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Tek bir hamleyi puanlar — yüksek puan daha iyi hamle demektir.</summary>
    private int HamlePuanla(TavlaTahtasi tahta, int nereden, int nereye, PulRenk renk)
    {
        int puan = 0;
        PulRenk rakip = renk == PulRenk.Beyaz ? PulRenk.Siyah : PulRenk.Beyaz;

        // ── Bardan giriş bonusu ─────────────────────────────────────────
        if (nereden == -1)
            puan += PuanBarGiris;

        // ── Bear-off bonusu ─────────────────────────────────────────────
        if (nereye == -1)
            return puan + PuanBearOff; // Bear-off her zaman yüksek öncelik

        var hedefHane = tahta.Haneler[nereye];

        // ── Rakip kırma bonusu ──────────────────────────────────────────
        if (hedefHane.Renk == rakip && hedefHane.Adet == 1)
            puan += PuanRakipKirma;

        // ── Hane kapatma bonusu (hedefe gidince 2+ pul olacaksa) ────────
        int yeniAdet = (hedefHane.Renk == renk ? hedefHane.Adet : 0) + 1;
        if (yeniAdet == 2)
            puan += PuanHaneKapatma;

        // ── Tek pul bırakma cezası (kaynakta tek pul kalıyorsa) ─────────
        if (nereden >= 0)
        {
            var kaynakHane = tahta.Haneler[nereden];
            if (kaynakHane.Adet == 2) // taşınca 1 kalacak → blot
            {
                // Blot'un ne kadar tehlikeli olduğunu değerlendir
                int tehlike = BlotTehlikeDegeri(tahta, nereden, renk);
                puan += PuanTekPulBirakma - tehlike;
            }
        }

        // ── İlerleme bonusu ─────────────────────────────────────────────
        int ilerleme = renk == PulRenk.Beyaz
            ? nereye - (nereden >= 0 ? nereden : -1)
            : (nereden >= 0 ? nereden : 24) - nereye;
        puan += ilerleme * PuanIlerleme;

        // ── Ev bölgesine getirme bonusu ─────────────────────────────────
        bool evde = renk == PulRenk.Beyaz ? nereye >= 18 : nereye <= 5;
        if (evde)
            puan += PuanEvBolgesine;

        // ── Art arda kapalı hane (prime) bonusu ─────────────────────────
        puan += PrimeBonus(tahta, nereye, renk);

        return puan;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  YARDIMCI METODLAR
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Tek kalan pulun tehlike seviyesini hesaplar.</summary>
    private static int BlotTehlikeDegeri(TavlaTahtasi tahta, int haneIndex, PulRenk renk)
    {
        int tehlike = 0;
        PulRenk rakip = renk == PulRenk.Beyaz ? PulRenk.Siyah : PulRenk.Beyaz;

        // Rakibin 6 hane mesafesindeki pullarını kontrol et
        for (int mesafe = 1; mesafe <= 6; mesafe++)
        {
            int rakipHane = renk == PulRenk.Beyaz ? haneIndex - mesafe : haneIndex + mesafe;
            if (rakipHane < 0 || rakipHane > 23) continue;

            if (tahta.Haneler[rakipHane].Renk == rakip && tahta.Haneler[rakipHane].Adet > 0)
                tehlike += 7 - mesafe; // Yakındaki rakip daha tehlikeli
        }

        return tehlike;
    }

    /// <summary>Art arda kapalı hane (prime) oluşturma bonusu.</summary>
    private static int PrimeBonus(TavlaTahtasi tahta, int haneIndex, PulRenk renk)
    {
        int ardisikKapali = 0;
        int maxArdisik = 0;

        // Komşu haneleri kontrol et (her iki yönde 5 hane)
        int baslangic = Math.Max(0, haneIndex - 5);
        int bitis = Math.Min(23, haneIndex + 5);

        for (int i = baslangic; i <= bitis; i++)
        {
            var hane = tahta.Haneler[i];
            bool kapali = hane.Renk == renk && hane.Adet >= 2;

            // Hedef haneyi de kapalı say (henüz hamle uygulanmadı)
            if (i == haneIndex)
                kapali = true;

            if (kapali)
            {
                ardisikKapali++;
                maxArdisik = Math.Max(maxArdisik, ardisikKapali);
            }
            else
            {
                ardisikKapali = 0;
            }
        }

        return maxArdisik >= 3 ? (maxArdisik - 2) * PuanKapaliPrimBlok : 0;
    }
}
