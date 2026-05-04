using TavlaApp.Hubs;
using TavlaApp.Services;

var builder = WebApplication.CreateBuilder(args);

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
    app.UseHsts();
}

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
    Console.WriteLine("Uygulama kapanıyor... Arka plan işlemleri temizleniyor.");
});

app.Run();

