using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace TavlaApp.Models;

public partial class TavlaDbContext : DbContext
{
    public TavlaDbContext()
    {
    }

    public TavlaDbContext(DbContextOptions<TavlaDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Kullanicilar> Kullanicilars { get; set; }

    public virtual DbSet<OyunHamleleri> OyunHamleleris { get; set; }

    public virtual DbSet<Oyunlar> Oyunlars { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Server=A102-19\\TEW_SQLEXPRESS;Database=TavlaDB;Trusted_Connection=True;TrustServerCertificate=True");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Kullanicilar>(entity =>
        {
            entity.HasKey(e => e.KullaniciId).HasName("PK__Kullanic__E011F77BC8AA844C");

            entity.ToTable("Kullanicilar");

            entity.HasIndex(e => e.Eposta, "UQ__Kullanic__03ABA39177BA8D1D").IsUnique();

            entity.HasIndex(e => e.KullaniciAdi, "UQ__Kullanic__5BAE6A75E3DE02A0").IsUnique();

            entity.Property(e => e.Eposta).HasMaxLength(100);
            entity.Property(e => e.KayitTarihi)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.KullaniciAdi).HasMaxLength(50);
            entity.Property(e => e.ToplamKaybetme).HasDefaultValue(0);
            entity.Property(e => e.ToplamKazanma).HasDefaultValue(0);
        });

        modelBuilder.Entity<OyunHamleleri>(entity =>
        {
            entity.HasKey(e => e.HamleId).HasName("PK__OyunHaml__1BC43C2AB30A1AB4");

            entity.ToTable("OyunHamleleri");

            entity.Property(e => e.HamleZamani)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Oyun).WithMany(p => p.OyunHamleleris)
                .HasForeignKey(d => d.OyunId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_Hamle_Oyun");
        });

        modelBuilder.Entity<Oyunlar>(entity =>
        {
            entity.HasKey(e => e.OyunId).HasName("PK__Oyunlar__DAC298219989DA5A");

            entity.ToTable("Oyunlar");

            entity.Property(e => e.OlusturulmaTarihi)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");
            entity.Property(e => e.OyunDurumu).HasDefaultValue(0);
            entity.Property(e => e.RobotlaMi).HasDefaultValue(false);
            entity.Property(e => e.SonHamleTarihi)
                .HasDefaultValueSql("(getdate())")
                .HasColumnType("datetime");

            entity.HasOne(d => d.BeyazOyuncu).WithMany(p => p.OyunlarBeyazOyuncus)
                .HasForeignKey(d => d.BeyazOyuncuId)
                .HasConstraintName("FK_BeyazOyuncu");

            entity.HasOne(d => d.SiyahOyuncu).WithMany(p => p.OyunlarSiyahOyuncus)
                .HasForeignKey(d => d.SiyahOyuncuId)
                .HasConstraintName("FK_SiyahOyuncu");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
