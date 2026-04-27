-- 1. Veritabanını Oluştur
CREATE DATABASE TavlaDB;
GO

-- 2. Yeni oluşturulan veritabanını kullan
USE TavlaDB;
GO

-- 3. Kullanıcılar Tablosu
CREATE TABLE Kullanicilar (
    KullaniciId INT PRIMARY KEY IDENTITY(1,1),
    KullaniciAdi NVARCHAR(50) NOT NULL UNIQUE,
    Eposta NVARCHAR(100) NOT NULL UNIQUE,
    SifreHash NVARCHAR(MAX) NOT NULL,
    KayitTarihi DATETIME DEFAULT GETDATE(),
    ToplamKazanma INT DEFAULT 0,
    ToplamKaybetme INT DEFAULT 0
);

-- 4. Oyunlar Tablosu (SignalR ile senkronize edilecek ana tablo)
CREATE TABLE Oyunlar (
    OyunId INT PRIMARY KEY IDENTITY(1,1),
    BeyazOyuncuId INT NULL, 
    SiyahOyuncuId INT NULL, 
    RobotlaMi BIT DEFAULT 0, 
    OyunDurumu INT DEFAULT 0, -- 0: Bekliyor, 1: Devam Ediyor, 2: Tamamlandı
    SiraKimdeId INT NULL, 
    TahtaDurumu NVARCHAR(MAX), -- JSON: Puların hangi hanede kaç tane olduğunu tutar
    SonHamleTarihi DATETIME DEFAULT GETDATE(),
    OlusturulmaTarihi DATETIME DEFAULT GETDATE(),
    
    CONSTRAINT FK_BeyazOyuncu FOREIGN KEY (BeyazOyuncuId) REFERENCES Kullanicilar(KullaniciId),
    CONSTRAINT FK_SiyahOyuncu FOREIGN KEY (SiyahOyuncuId) REFERENCES Kullanicilar(KullaniciId)
);

-- 5. Oyun Hamleleri Tablosu (Log tutmak ve geri sarma işlemleri için)
CREATE TABLE OyunHamleleri (
    HamleId INT PRIMARY KEY IDENTITY(1,1),
    OyunId INT NOT NULL,
    OyuncuId INT NULL, -- NULL ise hamleyi Robot/AI yapmıştır
    Zar1 INT NOT NULL, 
    Zar2 INT NOT NULL,
    HamleDetay NVARCHAR(MAX), -- JSON: "12. haneden 15. haneye" gibi
    HamleZamani DATETIME DEFAULT GETDATE(),

    CONSTRAINT FK_Hamle_Oyun FOREIGN KEY (OyunId) REFERENCES Oyunlar(OyunId)
);
GO