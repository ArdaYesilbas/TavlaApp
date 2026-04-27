using System;
using System.Collections.Generic;

namespace TavlaApp.Models;

public partial class OyunHamleleri
{
    public int HamleId { get; set; }

    public int OyunId { get; set; }

    public int? OyuncuId { get; set; }

    public int Zar1 { get; set; }

    public int Zar2 { get; set; }

    public string? HamleDetay { get; set; }

    public DateTime? HamleZamani { get; set; }

    public virtual Oyunlar Oyun { get; set; } = null!;
}
