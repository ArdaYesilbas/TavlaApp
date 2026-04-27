using System;
using System.Collections.Generic;

namespace TavlaApp.Models;

public partial class Kullanicilar
{
    public int KullaniciId { get; set; }

    public string KullaniciAdi { get; set; } = null!;

    public string Eposta { get; set; } = null!;

    public string SifreHash { get; set; } = null!;

    public DateTime? KayitTarihi { get; set; }

    public int? ToplamKazanma { get; set; }

    public int? ToplamKaybetme { get; set; }

    public virtual ICollection<Oyunlar> OyunlarBeyazOyuncus { get; set; } = new List<Oyunlar>();

    public virtual ICollection<Oyunlar> OyunlarSiyahOyuncus { get; set; } = new List<Oyunlar>();
}
