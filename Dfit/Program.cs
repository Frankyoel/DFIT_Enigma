using Dfit.Models;
using Dfit.Models.Patterns.Singleton;
using Dfit.Models.Patterns.Proxy;
using Dfit.Models.Patterns.Strategy;
using Dfit.Models.Patterns.Observer;
using Dfit.Services;

using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Firestore;
using Microsoft.AspNetCore.Authentication.Cookies;

using Dfit.Utils;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.Kestrel.Core;

var builder = WebApplication.CreateBuilder(args);

// Cargar variables de entorno desde archivo .env (si existe)
EnvLoader.Load(builder.Environment.ContentRootPath);

// =========================================================================
// HARDENING DEL SERVIDOR KESTREL (Mitigación DoS / Slowloris - Semana 08)
// =========================================================================
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    // 1. Mitigación contra Slowloris: Timeout estricto para recepción de cabeceras HTTP.
    // Si un cliente retiene un socket enviando cabeceras lentamente (> 15s), Kestrel lo desconecta.
    serverOptions.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);

    // 2. Mitigación contra Slow HTTP POST / Body: Tasa mínima requerida de transferencia.
    serverOptions.Limits.MinRequestBodyDataRate = new MinDataRate(bytesPerSecond: 100, gracePeriod: TimeSpan.FromSeconds(10));

    // 3. Timeout de Keep-Alive: Libera conexiones inactivas tras 60 segundos de silencio.
    serverOptions.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(1);

    // 4. Límite máximo de conexiones concurrentes para proteger el pool de sockets.
    serverOptions.Limits.MaxConcurrentConnections = 1000;
});

// Soporte para Render y plataformas Cloud que asignan la variable PORT
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port))
{
    if (builder.Environment.IsDevelopment())
    {
        builder.WebHost.UseUrls($"http://localhost:{port}");
    }
    else
    {
        builder.WebHost.UseUrls($"http://*:{port}");
    }
}

builder.Services.AddControllersWithViews();

builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.Cookie.Name = "DFIT_AUTH_SESSION";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpClient();

// Configurar Firebase y Firestore mediante variables de entorno (.env / Render)
FirebaseConfig.Configure(builder);


builder.Services.AddSingleton<IQRTokenService, QRTokenManager>();
builder.Services.AddSingleton<IRateLimiter, RateLimiter>();
builder.Services.AddSingleton<IPasswordHasherService, PasswordHasherService>();
builder.Services.AddScoped<ICaptchaValidatorService, TurnstileCaptchaValidatorService>();
builder.Services.AddScoped<ITrustedDeviceService, TrustedDeviceService>();
builder.Services.AddScoped<RealGymAccess>();
builder.Services.AddScoped<IGymAccess, GymAccessProxy>();
builder.Services.AddScoped<PaymentContext>();

var registrationSubject = new UserRegistrationSubject();
registrationSubject.Attach(new EmailNotificationObserver());
registrationSubject.Attach(new LogNotificationObserver());
builder.Services.AddSingleton<ISubject>(registrationSubject);

var app = builder.Build();

// Configuración de proxies inversos para Cloud (Render, Cloudflare, Docker)
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
//forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    // Captura excepciones de código no controladas (Errores 500) y redirige
    app.UseExceptionHandler("/Error/500");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Middleware global de cabeceras de seguridad HTTP (Mitigación OWASP ZAP)
app.Use(async (context, next) =>
{
    // 1. Content Security Policy (CSP): lista blanca de orígenes para scripts, estilos y fuentes
    context.Response.Headers.Append("Content-Security-Policy",
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdnjs.cloudflare.com https://challenges.cloudflare.com; " +
        "frame-src https://challenges.cloudflare.com; " +
        "connect-src 'self' https://challenges.cloudflare.com; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com data:; " +
        "img-src 'self' data: https:; " +
        "frame-ancestors 'self';");

    // 2. Prevención de Clickjacking universal (incluye pantalla de Login y vistas administrativas)
    context.Response.Headers.Append("X-Frame-Options", "SAMEORIGIN");

    // 3. Buenas prácticas adicionales de seguridad recomendadas por ZAP
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");

    await next();
});

app.UseHttpsRedirection();

// Intercepta códigos de estado HTTP (401, 403, 404, etc.) y redirige pasando el código
app.UseStatusCodePagesWithReExecute("/Error/{0}");

app.UseStaticFiles();

app.UseRouting();

app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Login}/{id?}");

// Seed de datos eliminado (ahora en Firestore)

app.Run();
