using System.Net;
using System.Net.Sockets;
using TavlaApp.Hubs;
using TavlaApp.Services;

// ── OTOMATİK BOŞ PORT BULUCU ─────────────────────────────────────────────
// Belirtilen port doluysa bir sonrakini (5022, 5023...) dener.
static int GetAvailablePort(int startingPort)
{
    int port = startingPort;
    while (true)
    {
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            return port;
        }
        catch (SocketException)
        {
            port++; // Port doluysa bir sonrakini dene
        }
    }
}

var builder = WebApplication.CreateBuilder(args);

// Uygulamanın çalışacağı portu belirle ve ayarla
int availablePort = GetAvailablePort(5021);
builder.WebHost.UseUrls($"http://localhost:{availablePort}");

// Add services to the container.
builder.Services.AddControllersWithViews();

// ── SignalR ──────────────────────────────────────────────────────────────
builder.Services.AddSignalR();

// ── Oyun servisleri ──────────────────────────────────────────────────────
builder.Services.AddSingleton<GameManager>();
builder.Services.AddSingleton<TavlaAI>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Game}/{id?}");

// ── SignalR Hub endpoint ─────────────────────────────────────────────────
app.MapHub<TavlaHub>("/tavlaHub");

// ── YAŞAM DÖNGÜSÜ (LIFECYCLE) YÖNETİMİ ───────────────────────────────────
// Uygulama kapanırken askıda işlem (zombi process) kalmasını engellemek için.
var lifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();

lifetime.ApplicationStopping.Register(() =>
{
    // Uygulama durdurulma sinyali aldığında (Ctrl+C, Visual Studio Stop) çalışır.
    Console.WriteLine("Uygulama kapanıyor... Arka plan işlemleri temizleniyor.");
    // Örnek: Veritabanı bağlantılarını kapatma, bellek temizleme vs. burada yapılır.
});

app.Run();
