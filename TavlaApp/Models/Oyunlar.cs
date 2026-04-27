using System;
using System.Collections.Generic;

namespace TavlaApp.Models;

public partial class Oyunlar
{
    public int OyunId { get; set; }

    public int? BeyazOyuncuId { get; set; }

    public int? SiyahOyuncuId { get; set; }

    public bool? RobotlaMi { get; set; }

    public int? OyunDurumu { get; set; }

    public int? SiraKimdeId { get; set; }

    public string? TahtaDurumu { get; set; }

    public DateTime? SonHamleTarihi { get; set; }

    public DateTime? OlusturulmaTarihi { get; set; }

    public virtual Kullanicilar? BeyazOyuncu { get; set; }

    public virtual ICollection<OyunHamleleri> OyunHamleleris { get; set; } = new List<OyunHamleleri>();

    public virtual Kullanicilar? SiyahOyuncu { get; set; }
}
