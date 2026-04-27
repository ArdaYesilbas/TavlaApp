using System.Text.Json;
using System.Text.Json.Serialization;

namespace TavlaApp.Models;

/// <summary>
/// Tavla tahtasının anlık durumunu temsil eder.
/// JSON olarak serileştirilip DB'de <see cref="Oyunlar.TahtaDurumu"/> alanına kaydedilebilir.
/// Haneler 0-23 indekslidir.  Beyaz: 0→23 yönünde, Siyah: 23→0 yönünde ilerler.
/// </summary>
public sealed class TavlaTahtasi
{
    // ── Haneler ──────────────────────────────────────────────────────────
    /// <summary>24 haneden oluşan tahta. Her hane pul rengi ve sayısı tutar.</summary>
    public Hane[] Haneler { get; set; } = new Hane[24];

    // ── Kırık (Bar) ──────────────────────────────────────────────────────
    /// <summary>Beyazın barda (kırıkta) bekleyen pul sayısı.</summary>
    public int BeyazKirik { get; set; }

    /// <summary>Siyahın barda (kırıkta) bekleyen pul sayısı.</summary>
    public int SiyahKirik { get; set; }

    // ── Dışarı Çıkarılan (Bear-off) ────────────────────────────────────
    /// <summary>Beyazın tahtadan çıkardığı pul sayısı.</summary>
    public int BeyazDisari { get; set; }

    /// <summary>Siyahın tahtadan çıkardığı pul sayısı.</summary>
    public int SiyahDisari { get; set; }

    // ── Zar ──────────────────────────────────────────────────────────────
    /// <summary>Atılan zarların değerleri (2 veya 4 eleman — çift gelirse 4 hamle).</summary>
    public List<int> Zarlar { get; set; } = [];

    /// <summary>Henüz kullanılmamış zar değerleri.</summary>
    public List<int> KalanZarlar { get; set; } = [];

    // ── Sıra / Durum ────────────────────────────────────────────────────
    /// <summary>Sıra kimde? <c>true</c> = Beyaz, <c>false</c> = Siyah.</summary>
    public bool SiraBeyazda { get; set; } = true;

    /// <summary>Oyun bitti mi?</summary>
    public bool OyunBittiMi { get; set; }

    /// <summary>Kazanan renk. Oyun devam ediyorsa <c>null</c>.</summary>
    public PulRenk? Kazanan { get; set; }

    // ── Fabrika / Yardımcılar ───────────────────────────────────────────

    /// <summary>Standart tavla başlangıç dizilimini oluşturur.</summary>
    public static TavlaTahtasi YeniOyunOlustur()
    {
        var tahta = new TavlaTahtasi();

        // Boş hanelerle başlat
        for (int i = 0; i < 24; i++)
            tahta.Haneler[i] = new Hane();

        // ── Beyaz taşlar (0 → 23 yönünde ilerler) ──
        tahta.Haneler[0] = new Hane { Renk = PulRenk.Beyaz, Adet = 2 };
        tahta.Haneler[11] = new Hane { Renk = PulRenk.Beyaz, Adet = 5 };
        tahta.Haneler[16] = new Hane { Renk = PulRenk.Beyaz, Adet = 3 };
        tahta.Haneler[18] = new Hane { Renk = PulRenk.Beyaz, Adet = 5 };

        // ── Siyah taşlar (23 → 0 yönünde ilerler) ──
        tahta.Haneler[23] = new Hane { Renk = PulRenk.Siyah, Adet = 2 };
        tahta.Haneler[12] = new Hane { Renk = PulRenk.Siyah, Adet = 5 };
        tahta.Haneler[7] = new Hane { Renk = PulRenk.Siyah, Adet = 3 };
        tahta.Haneler[5] = new Hane { Renk = PulRenk.Siyah, Adet = 5 };

        return tahta;
    }

    /// <summary>JSON'a serileştirir (DB'ye kaydetmek için).</summary>
    public string ToJson() =>
        JsonSerializer.Serialize(this, JsonSecenekler);

    /// <summary>JSON'dan geri yükler.</summary>
    public static TavlaTahtasi? FromJson(string json) =>
        JsonSerializer.Deserialize<TavlaTahtasi>(json, JsonSecenekler);

    private static readonly JsonSerializerOptions JsonSecenekler = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
        WriteIndented = false
    };

    // ── Sorgu Yardımcıları ──────────────────────────────────────────────

    /// <summary>Belirtilen rengin tüm pulları ev bölgesinde mi? (Bear-off kontrolü)</summary>
    public bool TumPullarEvde(PulRenk renk)
    {
        if (renk == PulRenk.Beyaz)
        {
            if (BeyazKirik > 0) return false;
            for (int i = 0; i < 18; i++) // 0-17 arası ev dışı
                if (Haneler[i].Renk == PulRenk.Beyaz && Haneler[i].Adet > 0)
                    return false;
            return true;
        }
        else
        {
            if (SiyahKirik > 0) return false;
            for (int i = 6; i < 24; i++) // 6-23 arası ev dışı
                if (Haneler[i].Renk == PulRenk.Siyah && Haneler[i].Adet > 0)
                    return false;
            return true;
        }
    }

    /// <summary>Verilen rengin tahtadaki toplam pul sayısını döndürür.</summary>
    public int ToplamPulSayisi(PulRenk renk)
    {
        int toplam = renk == PulRenk.Beyaz ? BeyazKirik : SiyahKirik;
        for (int i = 0; i < 24; i++)
            if (Haneler[i].Renk == renk)
                toplam += Haneler[i].Adet;
        return toplam;
    }

    /// <summary>Tahtanın derin kopyasını oluşturur (simülasyon için).</summary>
    public TavlaTahtasi DerinKopya() =>
        FromJson(ToJson())!;
}

/// <summary>Tek bir haneyi temsil eder.</summary>
public sealed class Hane
{
    /// <summary>Bu hanedeki pulların rengi. Boşsa <c>null</c>.</summary>
    public PulRenk? Renk { get; set; }

    /// <summary>Hanedeki pul sayısı.</summary>
    public int Adet { get; set; }
}

/// <summary>Pul rengi: Beyaz veya Siyah.</summary>
public enum PulRenk
{
    Beyaz = 0,
    Siyah = 1
}
