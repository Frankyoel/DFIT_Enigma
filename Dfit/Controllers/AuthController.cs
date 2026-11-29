using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Google.Cloud.Firestore;
using Dfit.Models;
using Dfit.Models.Patterns.Builder;
using Dfit.Models.Patterns.Observer;
using Dfit.Services;
using Dfit.Utils;

namespace Dfit.Controllers
{
    /// <summary>
    /// Controlador responsable exclusivo de la autenticación de usuarios y registro de nuevas cuentas.
    /// Desacopla la lógica de identidad de HomeController cumpliendo el Principio de Responsabilidad Única (SRP).
    /// </summary>
    public class AuthController : Controller
    {
        private readonly ILogger<AuthController> _logger;
        private readonly FirestoreDb _db;
        private readonly ISubject _userRegistrationSubject;
        private readonly IRateLimiter _rateLimiter;
        private readonly IPasswordHasherService _passwordHasher;
        private readonly ICaptchaValidatorService _captchaValidator;
        private readonly ITrustedDeviceService _trustedDeviceService;

        public AuthController(
            ILogger<AuthController> logger,
            FirestoreDb db,
            ISubject userRegistrationSubject,
            IPasswordHasherService passwordHasher,
            ICaptchaValidatorService captchaValidator,
            ITrustedDeviceService trustedDeviceService,
            IRateLimiter? rateLimiter = null)
        {
            _logger = logger;
            _db = db;
            _userRegistrationSubject = userRegistrationSubject;
            _passwordHasher = passwordHasher;
            _captchaValidator = captchaValidator;
            _trustedDeviceService = trustedDeviceService;
            _rateLimiter = rateLimiter ?? new RateLimiter();
        }

        private void PrepararViewDataCaptcha(bool requiereCaptcha)
        {
            ViewData["RequiereCaptcha"] = requiereCaptcha;
            ViewData["TurnstileSiteKey"] = _captchaValidator.SiteKey;
        }

        // =========================================================================
        // 1. INICIO DE SESIÓN (LOGIN)
        // =========================================================================

        [AllowAnonymous]
        [HttpGet]
        [Route("")]
        [Route("login")]
        [Route("Auth/Login")]
        public async Task<IActionResult> Login(string? returnUrl = null)
        {
            // Reverse Guard: Si el usuario ya está autenticado, redirigir al Dashboard
            if (User.Identity?.IsAuthenticated == true)
            {
                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && returnUrl != "/")
                {
                    return LocalRedirect(returnUrl);
                }

                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Home");
                }

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                return RedirectToAction("MiMembresia", "Home", new { id = userId });
            }

            ViewData["HideSidebar"] = true;
            ViewData["ReturnUrl"] = returnUrl;

            var ipCliente = ObtenerIpCliente();

            // Solo evaluar bloqueo previo por IP en GET si es una IP pública legítima
            // (evita que un loopback o IP interna de proxy de Render bloquee la pantalla para todos)
            if (IpHelper.EsIpPublica(ipCliente))
            {
                var estadoIp = _rateLimiter.Verificar("login", null, ipCliente);
                if (estadoIp.EstaBloqueado)
                {
                    Response.StatusCode = StatusCodes.Status423Locked;
                    ViewData["EstaBloqueado"] = true;
                    ViewData["SegundosRestantesBloqueo"] = (int)Math.Max(1, estadoIp.TiempoRestanteBloqueo.TotalSeconds);
                    ModelState.AddModelError("", estadoIp.MensajeBloqueo ?? "Acceso bloqueado temporalmente por exceso de intentos.");
                }
            }

            // Evaluar confianza de dispositivo para exigir o no el CAPTCHA
            var esConfiable = await _trustedDeviceService.EsDispositivoConfiableAsync(HttpContext);
            PrepararViewDataCaptcha(!esConfiable);

            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [Route("")]
        [Route("login")]
        [Route("Auth/Login")]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["HideSidebar"] = true;
            ViewData["ReturnUrl"] = returnUrl;

            // Sanitización proactiva (Obs. Semana 10): Normalizar correo desde el inicio
            model.Correo = model.Correo?.Trim().ToLowerInvariant() ?? string.Empty;

            // Evaluar estado previo de confianza del dispositivo
            var esDispositivoConfiable = await _trustedDeviceService.EsDispositivoConfiableAsync(HttpContext);
            var requiereCaptcha = !esDispositivoConfiable;
            PrepararViewDataCaptcha(requiereCaptcha);

            if (!ModelState.IsValid)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(model);
            }

            var ipCliente = ObtenerIpCliente();
            // Si la IP es loopback/privada (Render/Docker sin cabeceras), aislar el rate-limit por cuenta para no perjudicar a otros usuarios
            var ipParaRateLimit = IpHelper.EsIpPublica(ipCliente) ? ipCliente : null;

            // Reverse Guard de Seguridad: Si el usuario o la IP excedieron el límite, bloquear sin consultar Firestore
            var estadoAcceso = _rateLimiter.Verificar("login", model.Correo, ipParaRateLimit);
            if (estadoAcceso.EstaBloqueado)
            {
                _logger.LogWarning("Intento de login denegado por bloqueo temporal: Correo={Email}, IP={Ip}, TiempoRestante={Tiempo}",
                    model.Correo, ipCliente, estadoAcceso.TiempoRestanteBloqueo);

                // Obs. Semana 14: Los códigos de respuesta cuando bloquea la cuenta no deben ser 200, deben ser códigos de error
                Response.StatusCode = StatusCodes.Status423Locked;

                ViewData["EstaBloqueado"] = true;
                ViewData["SegundosRestantesBloqueo"] = (int)Math.Max(1, estadoAcceso.TiempoRestanteBloqueo.TotalSeconds);
                model.Password = string.Empty;
                ModelState.AddModelError("", estadoAcceso.MensajeBloqueo ?? "Acceso bloqueado temporalmente por exceso de intentos.");
                PrepararViewDataCaptcha(requiereCaptcha);
                return View(model);
            }

            // Reverse Guard de Seguridad: Si el dispositivo no es confiable, validar obligatoriamente el token CAPTCHA
            if (requiereCaptcha)
            {
                // Lectura explícita del token de Turnstile desde Request.Form para evitar pérdida por model binding
                var turnstileToken = Request.HasFormContentType && Request.Form.TryGetValue("cf-turnstile-response", out var tokenVal)
                    ? tokenVal.ToString()
                    : null;

                var captchaAprobado = await _captchaValidator.ValidarTokenAsync(turnstileToken, ipCliente);
                if (!captchaAprobado)
                {
                    _logger.LogWarning("Validación de Turnstile fallida o token ausente para {Email} desde IP {Ip}", model.Correo, ipCliente);
                    ModelState.AddModelError("", "Por favor completa la verificación de seguridad (CAPTCHA) para continuar.");
                    PrepararViewDataCaptcha(true);
                    return View(model);
                }
            }

            try
            {
                var correoNormalizado = model.Correo;

                // 1. Validar si el correo existe en el sistema (sin consumir intentos del RateLimiter)
                var query = _db.Collection("Usuarios")
                    .WhereEqualTo("Correo", correoNormalizado);

                var snapshot = await query.GetSnapshotAsync();

                if (snapshot.Documents.Count == 0)
                {
                    _logger.LogInformation("Intento de acceso con correo no registrado: {Email} desde IP {Ip}", correoNormalizado, ipCliente);
                    Response.StatusCode = StatusCodes.Status401Unauthorized;
                    ModelState.AddModelError("Correo", "El correo electrónico ingresado no se encuentra asociado a ninguna cuenta registrada.");
                    PrepararViewDataCaptcha(requiereCaptcha);
                    return View(model);
                }

                var userDoc = snapshot.Documents[0];
                var passwordAlmacenada = userDoc.ContainsField("PasswordHash") ? userDoc.GetValue<string>("PasswordHash") : null;

                // 2. Si el correo sí existe pero la contraseña es errónea, aplicar el RateLimiter específico de la cuenta
                if (string.IsNullOrEmpty(passwordAlmacenada) || !_passwordHasher.VerifyPassword(passwordAlmacenada, model.Password))
                {
                    var estadoFallo = _rateLimiter.RegistrarFallo("login", correoNormalizado, ipParaRateLimit);
                    _logger.LogWarning("Contraseña incorrecta para {Email} desde IP {Ip}. Intentos restantes: {Restantes}, Bloqueado: {Bloqueado}",
                        correoNormalizado, ipCliente, estadoFallo.IntentosRestantes, estadoFallo.EstaBloqueado);

                    // Protección adaptativa: Si se acumulan 3 o más fallos consecutivos (quedan <= 2 intentos sobre 5)
                    // o el acceso queda bloqueado, revocar de inmediato la confianza del dispositivo y activar CAPTCHA
                    var fallosAcumulados = RateLimiter.MaxIntentosPorDefecto - estadoFallo.IntentosRestantes;
                    if (fallosAcumulados >= 3 || estadoFallo.EstaBloqueado)
                    {
                        _logger.LogWarning("[Seguridad] Umbral de 3 fallos alcanzado para {Email}. Revocando confianza de dispositivo.", correoNormalizado);
                        await _trustedDeviceService.RevocarDispositivoActualAsync(HttpContext);
                        requiereCaptcha = true;
                    }

                    if (estadoFallo.EstaBloqueado)
                    {
                        // Obs. Semana 14: Código de error HTTP 423 al bloquear
                        Response.StatusCode = StatusCodes.Status423Locked;
                        ViewData["EstaBloqueado"] = true;
                        ViewData["SegundosRestantesBloqueo"] = (int)Math.Max(1, estadoFallo.TiempoRestanteBloqueo.TotalSeconds);
                        model.Password = string.Empty;
                    }
                    else
                    {
                        // Si aún tiene intentos disponibles, responder 401 Unauthorized
                        Response.StatusCode = StatusCodes.Status401Unauthorized;
                    }

                    ModelState.AddModelError("Password", estadoFallo.MensajeBloqueo ?? "Contraseña incorrecta.");
                    PrepararViewDataCaptcha(requiereCaptcha);
                    return View(model);
                }

                if (!IsUserActive(userDoc))
                {
                    Response.StatusCode = StatusCodes.Status403Forbidden;
                    ModelState.AddModelError("", "Tu cuenta ha sido desactivada. Contacta al administrador.");
                    PrepararViewDataCaptcha(requiereCaptcha);
                    return View(model);
                }

                // Autenticación exitosa: restablecer el contador de intentos fallidos
                _rateLimiter.RegistrarExito("login", correoNormalizado, ipParaRateLimit);

                // Gestión de Dispositivo Confiable:
                // Si el dispositivo ya era confiable y no requirió CAPTCHA, renovar su vigencia (Sliding Expiration de 60 días)
                // Si requería CAPTCHA (primer login o tras revocación por fallos) y se autenticó exitosamente, registrarlo
                if (esDispositivoConfiable && !requiereCaptcha)
                {
                    await _trustedDeviceService.RenovarAccesoDispositivoAsync(HttpContext);
                }
                else
                {
                    await _trustedDeviceService.RegistrarDispositivoConfiableAsync(HttpContext, userDoc.Id);
                }

                // Migración transparente: si la contraseña estaba almacenada en texto plano,
                // rehashearla automáticamente para cumplir con OWASP A02:2021 sin afectar al usuario.
                if (!_passwordHasher.IsHashed(passwordAlmacenada!))
                {
                    var nuevoHash = _passwordHasher.HashPassword(model.Password);
                    await userDoc.Reference.UpdateAsync("PasswordHash", nuevoHash);
                    _logger.LogInformation("Contraseña migrada a hash seguro para {Email}.", correoNormalizado);
                }

                var nombre = userDoc.ContainsField("Nombres") ? userDoc.GetValue<string>("Nombres") : model.Correo;
                var rol = userDoc.ContainsField("Rol") ? userDoc.GetValue<string>("Rol") : "Usuario";

                // Limpiar cualquier credencial residual previa antes de emitir la nueva identidad
                await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                HttpContext.Session.Clear();

                // Emitir Claims y Cookie de Autenticación oficial de ASP.NET Core
                var claims = new List<Claim>
                {
                    new Claim(ClaimTypes.NameIdentifier, userDoc.Id),
                    new Claim(ClaimTypes.Name, nombre),
                    new Claim(ClaimTypes.Email, model.Correo),
                    new Claim(ClaimTypes.Role, rol)
                };

                var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
                var authProperties = new AuthenticationProperties
                {
                    IsPersistent = true,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                };

                await HttpContext.SignInAsync(
                    CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(claimsIdentity),
                    authProperties);

                // Respaldar sesión en memoria para compatibilidad retroactiva
                HttpContext.Session.SetString("UserId", userDoc.Id);
                HttpContext.Session.SetString("UserEmail", model.Correo);
                HttpContext.Session.SetString("UserName", nombre);
                HttpContext.Session.SetString("UserRole", rol);

                _logger.LogInformation("Usuario {Email} autenticado correctamente con rol {Rol}.", model.Correo, rol);

                if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && returnUrl != "/")
                {
                    return LocalRedirect(returnUrl);
                }

                if (rol == "Admin")
                {
                    return RedirectToAction("Dashboard", "Home");
                }

                if (rol == "Recepcionista")
                {
                    return RedirectToAction("Recepcion", "Home");
                }

                if (rol == "Entrenador")
                {
                    return RedirectToAction("Rutinas", "Home");
                }

                return RedirectToAction("MiMembresia", "Home", new { id = userDoc.Id });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al autenticar usuario {Email}", model.Correo);
                ModelState.AddModelError("", "Ocurrió un error inesperado al procesar el ingreso. Intente nuevamente.");
                PrepararViewDataCaptcha(requiereCaptcha);
                return View(model);
            }
        }

        // =========================================================================
        // 2. CIERRE DE SESIÓN (LOGOUT)
        // =========================================================================

        [HttpGet]
        [Route("logout")]
        [Route("Auth/Logout")]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            _logger.LogInformation("Usuario cerró sesión y credenciales destruidas correctamente.");
            return RedirectToAction("Login");
        }

        // =========================================================================
        // 3. REGISTRO DE USUARIOS (REGISTER)
        // =========================================================================

        [AllowAnonymous]
        [HttpGet]
        [Route("registro")]
        [Route("Auth/Register")]
        public IActionResult Register()
        {
            // Reverse Guard: Si el usuario ya está autenticado, redirigir según su rol
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Home");
                }

                var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                return RedirectToAction("MiMembresia", "Home", new { id = userId });
            }

            ViewData["HideSidebar"] = true;
            return View();
        }

        [AllowAnonymous]
        [HttpPost]
        [IgnoreAntiforgeryToken]
        [Route("registro")]
        [Route("Auth/Register")]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            ViewData["HideSidebar"] = true;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            try
            {
                // Validación de unicidad obligatoria en campos clave (Correo, DNI, Celular)
                var correoTask = _db.Collection("Usuarios").WhereEqualTo("Correo", model.Correo).GetSnapshotAsync();
                var dniTask = _db.Collection("Usuarios").WhereEqualTo("DNI", model.DNI).GetSnapshotAsync();
                var celularTask = _db.Collection("Usuarios").WhereEqualTo("Celular", model.Celular).GetSnapshotAsync();

                await Task.WhenAll(correoTask, dniTask, celularTask);

                var correoSnap = await correoTask;
                var dniSnap = await dniTask;
                var celularSnap = await celularTask;

                if (correoSnap.Documents.Count > 0)
                {
                    ModelState.AddModelError("Correo", "Este correo ya está registrado.");
                }

                if (dniSnap.Documents.Count > 0)
                {
                    ModelState.AddModelError("DNI", "Este DNI ya se encuentra registrado.");
                }

                if (celularSnap.Documents.Count > 0)
                {
                    ModelState.AddModelError("Celular", "Este número de celular ya se encuentra registrado.");
                }

                if (!ModelState.IsValid)
                {
                    return View(model);
                }

                var docRef = _db.Collection("Usuarios").Document();
                var nuevoUsuario = BuildNewUser(model, docRef.Id, _passwordHasher);

                await docRef.SetAsync(new
                {
                    Nombres = nuevoUsuario.Nombres,
                    Apellidos = nuevoUsuario.Apellidos,
                    Correo = nuevoUsuario.Correo,
                    DNI = nuevoUsuario.DNI ?? "",
                    Celular = nuevoUsuario.Celular ?? "",
                    PasswordHash = nuevoUsuario.PasswordHash,
                    Rol = nuevoUsuario.Rol,
                    FechaRegistro = DateTime.UtcNow,
                    Activo = nuevoUsuario.Activo
                });

                _userRegistrationSubject.Notify(nuevoUsuario);
                _logger.LogInformation("Nuevo usuario registrado con ID {UserId}", docRef.Id);

                TempData["SuccessMessage"] = "Cuenta creada con éxito. Inicia sesión con tus credenciales.";
                return RedirectToAction("Login");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al registrar cuenta para {Email}", model.Correo);
                ModelState.AddModelError("", "Ocurrió un error al registrar la cuenta. Intente nuevamente.");
                return View(model);
            }
        }

        // =========================================================================
        // 4. ACCESO DENEGADO (ACCESS DENIED)
        // =========================================================================

        [AllowAnonymous]
        [HttpGet]
        [Route("access-denied")]
        [Route("Auth/AccessDenied")]
        public IActionResult AccessDenied()
        {
            ViewData["HideSidebar"] = true;
            return View();
        }

        // =========================================================================
        // MÉTODOS AUXILIARES DE SOPORTE (Step-Down Rule)
        // =========================================================================

        private static bool IsUserActive(DocumentSnapshot userDoc)
        {
            return !userDoc.ContainsField("Activo") || userDoc.GetValue<bool>("Activo");
        }

        private static Usuario BuildNewUser(RegisterViewModel model, string documentId, IPasswordHasherService passwordHasher)
        {
            var builder = new UsuarioBuilder();
            var usuario = builder
                .WithPasswordHasher(passwordHasher)
                .SetDatosBasicos(model.Nombres, model.Apellidos, model.Correo)
                .SetDatosIdentidad(model.DNI, model.Celular)
                .SetPassword(model.Password)
                .SetRol("Usuario")
                .SetDefaults()
                .Build();

            usuario.Id = documentId;
            return usuario;
        }

        private string ObtenerIpCliente()
        {
            return IpHelper.ObtenerIpCliente(HttpContext);
        }
    }
}
