using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using TavlaApp.Models;
using TavlaApp.Services;

namespace TavlaApp.Hubs;

/// <summary>
/// Tavla oyunu SignalR Hub'ı.
/// Oyuncuların odaya katılması, zar atması, taş hareket ettirmesi ve
/// robot ile oynama işlemlerini gerçek zamanlı olarak yönetir.
/// </summary>
public sealed class TavlaHub(GameManager gameManager, TavlaAI tavlaAI) : Hub
{
    // ── Aktif oyun durumlarını bellekte tutan thread-safe sözlük ─────────
    private static readonly ConcurrentDictionary<string, OyunOdasi> _odalar = new();

    // ═══════════════════════════════════════════════════════════════════════
    //  ODAYA KATILMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Oyuncuyu belirtilen oyun odasına ekler.
    /// </summary>
    /// <param name="gameId">Oyun odası kimliği.</param>
    /// <param name="oyuncuAdi">Katılan oyuncunun adı.</param>
    /// <param name="oyunModu">0 = Robota karşı, 1 = Kendine karşı (tek kişi iki taraf), 2 = Online (iki farklı kişi)</param>
    public async Task JoinGame(string gameId, string oyuncuAdi, bool robotlaMi)
    {
        var oda = _odalar.GetOrAdd(gameId, _ => new OyunOdasi
        {
            GameId = gameId,
            Tahta = TavlaTahtasi.YeniOyunOlustur(),
            RobotlaMi = robotlaMi
        });

        // SignalR grubuna ekle
        await Groups.AddToGroupAsync(Context.ConnectionId, gameId);

        // ── Oyuncu ataması ──────────────────────────────────────────────
        if (oda.BeyazConnectionId == null)
        {
            oda.BeyazConnectionId = Context.ConnectionId;
            oda.BeyazOyuncuAdi = oyuncuAdi;

            await Clients.Caller.SendAsync("RenkAtandi", "Beyaz", oyuncuAdi);
            await Clients.Caller.SendAsync("BilgiMesaji", "Odaya katıldınız. Beyaz olarak oynuyorsunuz.");

            if (robotlaMi)
            {
                // Robot modu — siyah otomatik atanır
                oda.SiyahConnectionId = "ROBOT";
                oda.SiyahOyuncuAdi = "🤖 Robot";
                oda.OyunBasladiMi = true;

                await OyunBaslat(oda, true);
            }
            else
            {
                // Online modu — oyun ekranına geç ama bekleme modunda
                await Clients.Caller.SendAsync("BeklemeModuBaslat", new
                {
                    GameId = gameId,
                    Tahta = oda.Tahta,
                    OyuncuAdi = oyuncuAdi,
                    Renk = "Beyaz"
                });
                await Clients.Caller.SendAsync("BilgiMesaji", "Rakip bekleniyor...");
            }
        }
        else if (oda.SiyahConnectionId == null)
        {
            oda.SiyahConnectionId = Context.ConnectionId;
            oda.SiyahOyuncuAdi = oyuncuAdi;
            oda.OyunBasladiMi = true;

            await Clients.Caller.SendAsync("RenkAtandi", "Siyah", oyuncuAdi);

            // Beyaz oyuncuya rakibin geldiğini bildir
            if (oda.BeyazConnectionId != null)
            {
                await Clients.Client(oda.BeyazConnectionId).SendAsync("RakipKatildi", oyuncuAdi);
            }

            // Siyah oyuncuya da beyazın adını bildir
            await Clients.Caller.SendAsync("RakipKatildi", oda.BeyazOyuncuAdi);

            await OyunBaslat(oda, false);
        }
        else
        {
            await Clients.Caller.SendAsync("Hata", "Bu oda dolu. Başka bir oda deneyin.");
        }
    }

    /// <summary>Oyun başlangıç bildirimi gönderir.</summary>
    private async Task OyunBaslat(OyunOdasi oda, bool robotlaMi)
    {
        await Clients.Group(oda.GameId).SendAsync("OyunBasladi", new
        {
            Beyaz = oda.BeyazOyuncuAdi,
            Siyah = oda.SiyahOyuncuAdi,
            Tahta = oda.Tahta,
            RobotlaMi = robotlaMi
        });
        await Clients.Group(oda.GameId).SendAsync("BilgiMesaji",
            "Oyun başladı! Sıra Beyaz'da. Zar atın.");
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ZAR ATMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Sırası gelen oyuncu zar atar.</summary>
    public async Task RollDice(string gameId)
    {
        if (!_odalar.TryGetValue(gameId, out var oda))
        {
            await Clients.Caller.SendAsync("Hata", "Oyun bulunamadı.");
            return;
        }

        if (!oda.OyunBasladiMi)
        {
            await Clients.Caller.SendAsync("Hata", "Oyun henüz başlamadı.");
            return;
        }

        if (oda.Tahta.OyunBittiMi)
        {
            await Clients.Caller.SendAsync("Hata", "Oyun zaten bitti.");
            return;
        }

        // Sıra kontrolü
        string? beklenenConnection = oda.Tahta.SiraBeyazda
            ? oda.BeyazConnectionId
            : oda.SiyahConnectionId;

        if (Context.ConnectionId != beklenenConnection)
        {
            await Clients.Caller.SendAsync("Hata", "Sıra sizde değil.");
            return;
        }

        // Zarlar zaten atılmışsa tekrar atılamaz
        if (oda.Tahta.KalanZarlar.Count > 0)
        {
            await Clients.Caller.SendAsync("Hata", "Zarlar zaten atıldı. Hamlelerinizi yapın.");
            return;
        }

        PulRenk aktifRenk = oda.Tahta.SiraBeyazda ? PulRenk.Beyaz : PulRenk.Siyah;

        // Zar at
        var (zar1, zar2, zarlar) = gameManager.ZarAt();
        gameManager.ZarlariUygula(oda.Tahta, zar1, zar2);

        string renkStr = aktifRenk == PulRenk.Beyaz ? "Beyaz" : "Siyah";
        string zarMesaj = zar1 == zar2
            ? $"🎲 {renkStr} çift {zar1} attı! (4 hamle hakkı)"
            : $"🎲 {renkStr} {zar1} ve {zar2} attı.";

        await Clients.Group(gameId).SendAsync("ZarAtildi", new
        {
            Zar1 = zar1,
            Zar2 = zar2,
            KalanZarlar = zarlar,
            AktifRenk = renkStr
        });
        await Clients.Group(gameId).SendAsync("BilgiMesaji", zarMesaj);

        // Hamle yapılamıyorsa sırayı otomatik geçir
        if (!gameManager.HamleYapilabilirMi(oda.Tahta, aktifRenk))
        {
            await Clients.Group(gameId).SendAsync("BilgiMesaji",
                $"⚠️ {renkStr} hamle yapamıyor. Sıra karşı tarafa geçiyor.");
            gameManager.SiraDegistir(oda.Tahta);

            await Clients.Group(gameId).SendAsync("TahtaGuncellendi", oda.Tahta);
            await SiraBildirimi(oda);

            // Robot sırası geldiyse otomatik oyna
            if (oda.RobotlaMi && !oda.Tahta.SiraBeyazda)
                await RobotOyna(oda);
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  TAŞ HAREKET ETTİRME
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Oyuncunun taş hareketi.
    /// </summary>
    public async Task MovePiece(string gameId, int nereden, int nereye)
    {
        if (!_odalar.TryGetValue(gameId, out var oda))
        {
            await Clients.Caller.SendAsync("Hata", "Oyun bulunamadı.");
            return;
        }

        if (!oda.OyunBasladiMi || oda.Tahta.OyunBittiMi)
        {
            await Clients.Caller.SendAsync("Hata", "Oyun aktif değil.");
            return;
        }

        // Sıra kontrolü
        string? beklenenConnection = oda.Tahta.SiraBeyazda
            ? oda.BeyazConnectionId
            : oda.SiyahConnectionId;

        if (Context.ConnectionId != beklenenConnection)
        {
            await Clients.Caller.SendAsync("Hata", "Sıra sizde değil.");
            return;
        }

        PulRenk aktifRenk = oda.Tahta.SiraBeyazda ? PulRenk.Beyaz : PulRenk.Siyah;

        // Hamle doğrula
        var dogrulama = gameManager.HamleGecerliMi(oda.Tahta, nereden, nereye, aktifRenk);
        if (!dogrulama.Gecerli)
        {
            await Clients.Caller.SendAsync("Hata", dogrulama.Mesaj);
            return;
        }

        // Hamleyi uygula
        bool kirildi = gameManager.HamleUygula(oda.Tahta, nereden, nereye, aktifRenk, dogrulama.KullanilanZar);

        string renkStr = aktifRenk == PulRenk.Beyaz ? "Beyaz" : "Siyah";

        // Hamle bildirimini gönder
        await Clients.Group(gameId).SendAsync("HamleYapildi", new
        {
            Oyuncu = renkStr,
            Nereden = nereden,
            Nereye = nereye,
            KullanilanZar = dogrulama.KullanilanZar,
            KalanZarlar = oda.Tahta.KalanZarlar,
            RakipKirildi = kirildi
        });

        if (kirildi)
        {
            string rakipStr = aktifRenk == PulRenk.Beyaz ? "Siyah" : "Beyaz";
            await Clients.Group(gameId).SendAsync("BilgiMesaji",
                $"💥 {renkStr}, {rakipStr}'ın pulunu kırdı!");
        }

        // Tahta güncelle
        await Clients.Group(gameId).SendAsync("TahtaGuncellendi", oda.Tahta);

        // ── Oyun bitti mi? ──────────────────────────────────────────────
        if (oda.Tahta.OyunBittiMi)
        {
            await Clients.Group(gameId).SendAsync("OyunBitti", new
            {
                Kazanan = renkStr,
                KazananOyuncu = aktifRenk == PulRenk.Beyaz
                    ? oda.BeyazOyuncuAdi
                    : oda.SiyahOyuncuAdi
            });
            await Clients.Group(gameId).SendAsync("BilgiMesaji",
                $"🏆 {renkStr} ({(aktifRenk == PulRenk.Beyaz ? oda.BeyazOyuncuAdi : oda.SiyahOyuncuAdi)}) kazandı!");
            return;
        }

        // ── Kalan zar yoksa sırayı geçir ────────────────────────────────
        if (oda.Tahta.KalanZarlar.Count == 0)
        {
            gameManager.SiraDegistir(oda.Tahta);
            await Clients.Group(gameId).SendAsync("TahtaGuncellendi", oda.Tahta);
            await SiraBildirimi(oda);

            // Robot sırası geldiyse otomatik oyna
            if (oda.RobotlaMi && !oda.Tahta.SiraBeyazda)
                await RobotOyna(oda);
        }
        else
        {
            // Kalan zarlarla hamle yapılabilir mi kontrol et
            if (!gameManager.HamleYapilabilirMi(oda.Tahta, aktifRenk))
            {
                await Clients.Group(gameId).SendAsync("BilgiMesaji",
                    $"⚠️ Kalan zarlarla hamle yapılamıyor. Sıra geçiyor.");
                gameManager.SiraDegistir(oda.Tahta);
                await Clients.Group(gameId).SendAsync("TahtaGuncellendi", oda.Tahta);
                await SiraBildirimi(oda);

                if (oda.RobotlaMi && !oda.Tahta.SiraBeyazda)
                    await RobotOyna(oda);
            }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  SIRA GEÇİRME (Manuel)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Oyuncu sırasını manuel olarak geçirmek isterse.</summary>
    public async Task EndTurn(string gameId)
    {
        if (!_odalar.TryGetValue(gameId, out var oda))
            return;

        string? beklenenConnection = oda.Tahta.SiraBeyazda
            ? oda.BeyazConnectionId
            : oda.SiyahConnectionId;

        if (Context.ConnectionId != beklenenConnection)
        {
            await Clients.Caller.SendAsync("Hata", "Sıra sizde değil.");
            return;
        }

        PulRenk aktifRenk = oda.Tahta.SiraBeyazda ? PulRenk.Beyaz : PulRenk.Siyah;

        // Yapılabilecek hamle varsa sıra geçilemez
        if (gameManager.HamleYapilabilirMi(oda.Tahta, aktifRenk))
        {
            await Clients.Caller.SendAsync("Hata", "Yapılabilecek hamleleriniz var. Sırayı geçemezsiniz.");
            return;
        }

        gameManager.SiraDegistir(oda.Tahta);
        await Clients.Group(gameId).SendAsync("TahtaGuncellendi", oda.Tahta);
        await SiraBildirimi(oda);

        if (oda.RobotlaMi && !oda.Tahta.SiraBeyazda)
            await RobotOyna(oda);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ROBOT OYNATMA
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Robotun sırasını otomatik oynatır: zar atar, en iyi hamleleri seçer.</summary>
    private async Task RobotOyna(OyunOdasi oda)
    {
        // Kısa bir gecikme — gerçekçi hissetsin
        await Task.Delay(800);

        // Zar at
        var (zar1, zar2, zarlar) = gameManager.ZarAt();
        gameManager.ZarlariUygula(oda.Tahta, zar1, zar2);

        string zarMesaj = zar1 == zar2
            ? $"🤖🎲 Robot çift {zar1} attı! (4 hamle)"
            : $"🤖🎲 Robot {zar1} ve {zar2} attı.";

        await Clients.Group(oda.GameId).SendAsync("ZarAtildi", new
        {
            Zar1 = zar1,
            Zar2 = zar2,
            KalanZarlar = zarlar,
            AktifRenk = "Siyah"
        });
        await Clients.Group(oda.GameId).SendAsync("BilgiMesaji", zarMesaj);

        // Hamle yapılabilir mi?
        if (!gameManager.HamleYapilabilirMi(oda.Tahta, PulRenk.Siyah))
        {
            await Clients.Group(oda.GameId).SendAsync("BilgiMesaji",
                "🤖 Robot hamle yapamıyor. Sıra size geçiyor.");
            gameManager.SiraDegistir(oda.Tahta);
            await Clients.Group(oda.GameId).SendAsync("TahtaGuncellendi", oda.Tahta);
            await SiraBildirimi(oda);
            return;
        }

        // AI en iyi hamleleri seç ve uygula
        var hamleler = tavlaAI.EnIyiHamleleriSec(oda.Tahta, PulRenk.Siyah);

        foreach (var (nereden, nereye) in hamleler)
        {
            await Task.Delay(500); // Her hamle arası bekleme

            var dogrulama = gameManager.HamleGecerliMi(oda.Tahta, nereden, nereye, PulRenk.Siyah);
            if (!dogrulama.Gecerli)
                continue; // Tahta değişmiş olabilir, güvenlik kontrolü

            bool kirildi = gameManager.HamleUygula(oda.Tahta, nereden, nereye, PulRenk.Siyah, dogrulama.KullanilanZar);

            await Clients.Group(oda.GameId).SendAsync("HamleYapildi", new
            {
                Oyuncu = "Siyah (Robot)",
                Nereden = nereden,
                Nereye = nereye,
                KullanilanZar = dogrulama.KullanilanZar,
                KalanZarlar = oda.Tahta.KalanZarlar,
                RakipKirildi = kirildi
            });

            if (kirildi)
                await Clients.Group(oda.GameId).SendAsync("BilgiMesaji",
                    "🤖💥 Robot pulunuzu kırdı!");

            await Clients.Group(oda.GameId).SendAsync("TahtaGuncellendi", oda.Tahta);

            // Oyun bitti mi?
            if (oda.Tahta.OyunBittiMi)
            {
                await Clients.Group(oda.GameId).SendAsync("OyunBitti", new
                {
                    Kazanan = "Siyah",
                    KazananOyuncu = oda.SiyahOyuncuAdi
                });
                await Clients.Group(oda.GameId).SendAsync("BilgiMesaji",
                    "🤖🏆 Robot kazandı!");
                return;
            }
        }

        // Sırayı beyaza geçir
        gameManager.SiraDegistir(oda.Tahta);
        await Clients.Group(oda.GameId).SendAsync("TahtaGuncellendi", oda.Tahta);
        await SiraBildirimi(oda);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  BAĞLANTI YÖNETİMİ
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Oyuncu bağlantısı koptuğunda çağrılır.</summary>
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        // Kopan oyuncunun odasını bul
        foreach (var (gameId, oda) in _odalar)
        {
            string? kopanOyuncu = null;

            if (oda.BeyazConnectionId == Context.ConnectionId)
                kopanOyuncu = oda.BeyazOyuncuAdi;
            else if (oda.SiyahConnectionId == Context.ConnectionId)
                kopanOyuncu = oda.SiyahOyuncuAdi;

            if (kopanOyuncu != null)
            {
                await Clients.Group(gameId).SendAsync("BilgiMesaji",
                    $"⚠️ {kopanOyuncu} bağlantısı koptu.");
                await Clients.Group(gameId).SendAsync("OyuncuAyrildi", kopanOyuncu);
                break;
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  YARDIMCI
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Sıranın kimde olduğunu tüm oyunculara bildirir.</summary>
    private async Task SiraBildirimi(OyunOdasi oda)
    {
        string sira = oda.Tahta.SiraBeyazda ? "Beyaz" : "Siyah";
        string oyuncuAdi = oda.Tahta.SiraBeyazda
            ? oda.BeyazOyuncuAdi ?? "Beyaz"
            : oda.SiyahOyuncuAdi ?? "Siyah";

        await Clients.Group(oda.GameId).SendAsync("SiraDegisti", new
        {
            SiraKimde = sira,
            OyuncuAdi = oyuncuAdi
        });
        await Clients.Group(oda.GameId).SendAsync("BilgiMesaji",
            $"▶️ Sıra {sira} ({oyuncuAdi})'da. Zar atın.");
    }

    /// <summary>Aktif oda bilgisini temizler.</summary>
    public static void OdaTemizle(string gameId) => _odalar.TryRemove(gameId, out _);
}

// ═══════════════════════════════════════════════════════════════════════════
//  OYUN ODASI — Bellekte tutulan oda durumu
// ═══════════════════════════════════════════════════════════════════════════

/// <summary>Bir oyun odasının anlık durumunu temsil eder (in-memory).</summary>
public sealed class OyunOdasi
{
    public required string GameId { get; init; }
    public required TavlaTahtasi Tahta { get; set; }
    public bool RobotlaMi { get; set; }
    public bool OyunBasladiMi { get; set; }

    public string? BeyazConnectionId { get; set; }
    public string? BeyazOyuncuAdi { get; set; }

    public string? SiyahConnectionId { get; set; }
    public string? SiyahOyuncuAdi { get; set; }
}
