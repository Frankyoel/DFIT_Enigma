# 🏋️ Análisis Técnico Completo — DFIT Power

> Sistema de gestión para gimnasios. Web App construida con ASP.NET Core MVC + Google Firestore.

---

## 1. Stack Tecnológico y Frameworks

| Capa | Tecnología | Versión |
|---|---|---|
| **Lenguaje** | C# | .NET 9.0 (`net9.0`, `RollForward: LatestMajor`) |
| **Framework Web** | ASP.NET Core MVC | 9.0 |
| **Base de Datos** | Google Cloud Firestore | SDK 4.3.0 |
| **SDK Firebase** | FirebaseAdmin | 3.5.0 |
| **ORM (legado)** | Entity Framework Core SqlServer | 8.0.0 (paquete presente pero NO usado activamente — migrado a Firestore) |
| **Frontend** | Razor Views (.cshtml) + Bootstrap 5 + jQuery + Sincronización multi-pestaña (`BroadcastChannel`) + Atajos dinámicos | — |
| **Estilos** | CSS propio (`site.css` con menú drawer responsivo) + `dfit-login.css` (autenticación y accesibilidad) + Bootstrap 5 | — |
| **Contenedorización** | Docker (imagen `dotnet/aspnet:10.0`) | — |
| **Autenticación** | ASP.NET Core Cookie Authentication (`DFIT_AUTH_SESSION`) + Claims + Dispositivos Confiables (`TrustedDeviceService`) + Sincronización multi-pestaña | — |
| **Criptografía / Contraseñas** | `Microsoft.AspNetCore.Identity.PasswordHasher<T>` (PBKDF2 con HMAC-SHA256/512, sal aleatoria de 128 bits, 100k+ iteraciones) + Migración transparente de contraseñas legadas | OWASP A02:2021 |
| **Seguridad Web (OWASP ZAP)** | Rate Limiting (códigos HTTP `401`/`423`), CAPTCHA adaptativo (Cloudflare Turnstile), `IpHelper`, CSP, `X-Frame-Options`, `X-Content-Type-Options` | OWASP Top 10 |
| **Manejo de Errores HTTP** | `ErrorController` + vistas personalizadas (`401`, `403`, `404`, `423`, `500`) | — |
| **Autenticación QR** | Sistema propio con tokens GUID (`QRTokenManager`, expiración 1 min + 30s de gracia) | — |
| **Pruebas Unitarias** | MSTest v4 (SDK `MSTest.Sdk/4.0.2`) — **100 tests** (100% aprobados) en 13 suites | 4.0.2 |

> [!NOTE]
> El `.csproj` apunta a `.NET 9.0` (`net9.0`) con `RollForward: LatestMajor`, lo que permite compilar y ejecutar tanto en .NET 9 como en .NET 10.

> [!NOTE]
> EF Core SqlServer aparece en el `.csproj` como dependencia residual de una migración anterior a Firestore. No se usa en el código activo — la línea `AddDbContext` está comentada en `Program.cs`.

---

## 2. Estructura de Carpetas

```
Dfit/                               ← Raíz de la solución
├── Dfit.sln                        ← Solución con 2 proyectos (App + Tests)
├── .env.example                    ← Plantilla de variables de entorno
├── .gitignore                      ← Filtra temporales, keys y artefactos de compilación
│
├── Dfit/                           ← Proyecto principal (Web App ASP.NET Core)
│   ├── Controllers/
│   │   ├── AuthController.cs       ← Controlador de autenticación (Login, Registro, Rate Limiter, Turnstile, Dispositivos Confiables)
│   │   ├── ErrorController.cs      ← 🆕 Controlador centralizado de errores HTTP (401, 403, 404, 423, 500)
│   │   └── HomeController.cs       ← Controlador de negocio (RBAC: Admin, Recepcionista, Entrenador, Usuario)
│   │
│   ├── Models/
│   │   ├── Asistencia.cs
│   │   ├── DispositivoConfiable.cs ← 🆕 Registro de dispositivos confiables para omitir CAPTCHA
│   │   ├── EditUserViewModel.cs
│   │   ├── ErrorViewModel.cs
│   │   ├── EvaluacionFisica.cs     ← 🆕 Métricas físicas y seguimiento de socios (Entrenador)
│   │   ├── Horario.cs
│   │   ├── LoginViewModel.cs
│   │   ├── Membresia.cs
│   │   ├── MembresiaUsuario.cs
│   │   ├── Pago.cs
│   │   ├── ProfileViewModel.cs
│   │   ├── RecepcionViewModel.cs   ← Modelo de soporte para la consola de recepción
│   │   ├── RegisterViewModel.cs
│   │   ├── ReglasMembresia.cs      ← Reglas de vigencia y acceso (funciones puras, testables)
│   │   ├── Rutina.cs
│   │   ├── RutinaUsuario.cs        ← 🆕 Asignación de rutinas personalizadas a socios (Entrenador)
│   │   ├── Usuario.cs
│   │   └── Patterns/
│   │       ├── Builder/
│   │       │   └── UsuarioBuilder.cs ← Builder con inyección de Hasher para contraseñas
│   │       ├── Observer/
│   │       │   └── UserRegistrationObserver.cs
│   │       ├── Proxy/
│   │       │   └── GymAccessProxy.cs
│   │       ├── Singleton/
│   │       │   └── QRTokenManager.cs ← Token QR con expiración 60s + 30s de gracia
│   │       └── Strategy/
│   │           └── PaymentStrategy.cs
│   │
│   ├── Services/                    ← Servicios del núcleo de seguridad y control
│   │   ├── ICaptchaValidatorService.cs       ← 🆕 Abstracción de validación anti-bot
│   │   ├── TurnstileCaptchaValidatorService.cs ← 🆕 Integración con Cloudflare Turnstile
│   │   ├── ITrustedDeviceService.cs          ← 🆕 Abstracción de dispositivos confiables
│   │   ├── TrustedDeviceService.cs           ← 🆕 Persistencia y revocación de dispositivos confiables
│   │   ├── IPasswordHasherService.cs         ← Interfaz de hasheo PBKDF2 y verificación
│   │   ├── PasswordHasherService.cs          ← Implementación segura + migración transparente de texto plano
│   │   ├── IRateLimiter.cs                   ← Abstracción para limitación de tasa e intentos
│   │   └── RateLimiter.cs                    ← Implementación de bloqueo por cuenta e IP (OWASP)
│   │
│   ├── Utils/                       ← Utilidades transversales
│   │   ├── EnvLoader.cs             ← Carga de variables .env (no sobrescribe las del sistema)
│   │   ├── FirebaseConfig.cs        ← Configuración Firebase con complejidad condicional <= 2
│   │   ├── IpHelper.cs              ← Detección de IP cliente y discriminación pública vs privada
│   │   └── PermisosHelper.cs        ← Extensiones de ClaimsPrincipal para roles (Admin, Recepcionista, Entrenador)
│   │
│   ├── Views/
│   │   ├── Auth/                    ← Vistas de autenticación
│   │   │   ├── Login.cshtml         ← Login moderno con Turnstile CAPTCHA, drawer de soporte y remember email
│   │   │   ├── Register.cshtml      ← Registro con validaciones en tiempo real (OWASP)
│   │   │   └── AccessDenied.cshtml  ← Página 403 de acceso denegado
│   │   ├── Home/                    ← 25 vistas Razor de negocio
│   │   │   ├── Dashboard.cshtml
│   │   │   ├── Recepcion.cshtml     ← Consola operativa del recepcionista (monitoreo y cobro ágil)
│   │   │   ├── ClaseRoster.cshtml   ← 🆕 Lista de inscritos y asistencia de clases (Entrenador)
│   │   │   ├── Profile.cshtml       ← Perfil, cambio de clave, rutinas asignadas y evaluaciones físicas
│   │   │   ├── CreateUser.cshtml / EditUser.cshtml
│   │   │   ├── Membresias.cshtml / CreateMembresia.cshtml / EditMembresia.cshtml
│   │   │   ├── AssignMembresia.cshtml / MiMembresia.cshtml
│   │   │   ├── RegistrarPago.cshtml / PagosUsuario.cshtml / ReporteFinanciero.cshtml
│   │   │   ├── Asistencia.cshtml / CheckInResult.cshtml / PantallaQR.cshtml
│   │   │   ├── Rutinas.cshtml / CreateRutina.cshtml / EditRutina.cshtml
│   │   │   └── Horarios.cshtml / CreateHorario.cshtml / EditHorario.cshtml
│   │   └── Shared/
│   │       ├── _Layout.cshtml       ← Menú drawer responsivo por rol, data-usuario-id y logout sync
│   │       ├── _Layout.cshtml.css
│   │       ├── _AssistanceDrawer.cshtml ← Drawer lateral con atajo dinámico de teclado (accesibilidad)
│   │       ├── _ValidationScriptsPartial.cshtml
│   │       ├── 401.cshtml / 403.cshtml / 404.cshtml / 423.cshtml / 500.cshtml ← 🆕 Páginas de error HTTP
│   │       └── Error.cshtml
│   │
│   ├── wwwroot/
│   │   ├── css/
│   │   │   ├── site.css             ← Estilos globales y menú responsivo móvil/tablet
│   │   │   └── dfit-login.css       ← Estilos para login, registro y drawer
│   │   ├── images/logo.png
│   │   ├── js/
│   │   │   ├── site.js
│   │   │   └── dfit-sincronizacion-sesion.js ← Sincronización multi-pestaña (BroadcastChannel)
│   │   └── lib/                     ← Bootstrap 5 + jQuery
│   │
│   ├── Program.cs                   ← Pipeline, DI, StatusCodePagesWithReExecute, Headers OWASP
│   ├── Dfit.csproj
│   ├── appsettings.json
│   └── Dockerfile
│
├── PruebasUnitarias/                ← Proyecto de pruebas unitarias (MSTest v4 - 100 tests)
│   ├── PruebasUnitarias.csproj      ← MSTest SDK 4.0.2, referencia a Dfit.csproj
│   ├── MSTestSettings.cs            ← Configuración: ejecución paralela a nivel método
│   ├── PruebaDocumentada.cs         ← Clase base con helper Comprobar<T> (logging TRX)
│   ├── AuthTrimAndStatusTests.cs    ← 🆕 3 tests: normalización de correo y códigos HTTP
│   ├── DispositivoConfiableTests.cs ← 🆕 5 tests: confianza de dispositivo y revocación
│   ├── EntrenadorFuncionesAvanzadasTests.cs ← 🆕 12 tests: evaluaciones físicas y rutinas de entrenador
│   ├── ErrorControllerTests.cs      ← 🆕 6 tests: códigos HTTP 401, 403, 404, 423, 500
│   ├── RolEntrenadorPermisosTests.cs ← 🆕 10 tests: permisos del rol Entrenador
│   ├── TurnstileCaptchaValidatorTests.cs ← 🆕 6 tests: validación de tokens Cloudflare Turnstile
│   ├── PasswordHasherTests.cs       ← 8 tests: hashing PBKDF2, sal aleatoria y migración transparente
│   ├── RateLimiterTests.cs          ← 12 tests: bloqueo temporal por cuenta e IP (antifuerza bruta)
│   ├── RegistroValidacionTests.cs   ← 5 tests: entropía y reglas OWASP en registro de contraseñas
│   ├── PaymentContextTests.cs       ← 7 tests: PaymentContext (Strategy y umbrales)
│   ├── CalculoVigenciaTests.cs      ← 9 tests: cálculo de fechas de vigencia y periodos
│   ├── MembresiaAccesoTests.cs      ← 6 tests: reglas de acceso por membresía
│   └── PermisosHelperTests.cs       ← 11 tests: validación de roles, propiedad y claims
│
└── docs/pruebas-unitarias/          ← Documentación formal de pruebas y evidencias
    ├── IEEE829-CASOS.md             ← Especificación de casos de prueba según norma IEEE 829
    ├── GUIA_DEMOSTRACION.md         ← Guía paso a paso para demostración de pruebas
    ├── README.md                    ← Informe de ejecución y resultados
    ├── Ejecutar-Evidencia.ps1       ← Script PowerShell para generar evidencias TRX
    └── evidencias/                  ← Reportes TRX de ciclo TDD (baseline, red, green, refactor)
```

> [!CAUTION]
> El archivo `firebase-key.json` está dentro del repositorio y se copia al contenedor Docker. Esto es una **vulnerabilidad de seguridad grave** — las credenciales de Firebase nunca deben estar en el código fuente. Se recomienda usar variables de entorno o Secret Manager.

---

## 3. Modelo de Datos (Colecciones Firestore)

El proyecto NO usa una base de datos relacional. Todas las entidades son **colecciones de documentos en Firestore** (NoSQL).

### 3.1 Diagrama de Entidades

```mermaid
erDiagram
    USUARIOS {
        string Id PK
        string Nombres
        string Apellidos
        string Correo
        string DNI
        string Celular
        string PasswordHash
        string Rol
        DateTime FechaRegistro
        bool Activo
    }

    MEMBRESIAS {
        string Id PK
        string Nombre
        string Descripcion
        double Precio
        int DuracionDias
        bool Activa
    }

    MEMBRESIAS_USUARIOS {
        string Id PK
        string UsuarioId FK
        string MembresiaId FK
        DateTime FechaInicio
        DateTime FechaFin
        bool Activa
    }

    PAGOS {
        string Id PK
        string UsuarioId FK
        string MembresiaId FK
        double Monto
        DateTime FechaPago
    }

    ASISTENCIAS {
        string Id PK
        string UsuarioId FK
        DateTime FechaHoraEntrada
    }

    RUTINAS {
        string Id PK
        string Nombre
        string Descripcion
        string Nivel
        string VideoUrl
        bool Activa
    }

    HORARIOS {
        string Id PK
        string DiaSemana
        string HoraInicio
        string HoraFin
        string NombreClase
        string Instructor
        int CupoMaximo
    }

    USUARIOS ||--o{ MEMBRESIAS_USUARIOS : "tiene"
    MEMBRESIAS ||--o{ MEMBRESIAS_USUARIOS : "asignada a"
    USUARIOS ||--o{ PAGOS : "realiza"
    MEMBRESIAS ||--o{ PAGOS : "pagada por"
    USUARIOS ||--o{ ASISTENCIAS : "registra"
```

> [!NOTE]
> Al ser Firestore (NoSQL), las relaciones entre colecciones se manejan mediante IDs referenciados manualmente (no hay foreign keys reales). Los datos relacionados se obtienen con múltiples lecturas adicionales en el controlador.

### 3.2 Resumen de Colecciones

| Colección | Propósito | Campos clave |
|---|---|---|
| `Usuarios` | Miembros y admins del gym | Correo, Rol, Activo, PasswordHash |
| `Membresias` | Planes disponibles (mensual, trimestral, etc.) | Precio, DuracionDias, Activa |
| `MembresiasUsuarios` | Asignación de plan a un usuario | FechaFin, Activa (pivot) |
| `Pagos` | Registro de pagos realizados | Monto, FechaPago |
| `Asistencias` | Check-in de entrada al gym | FechaHoraEntrada |
| `Rutinas` | Planes de entrenamiento con video | Nivel, VideoUrl |
| `Horarios` | Clases grupales semanales | DiaSemana, HoraInicio, Instructor |

---

## 4. Endpoints / Rutas de la Aplicación

### 4.1 Autenticación (AuthController) 🆕

Ruta por defecto: `{controller=Auth}/{action=Login}/{id?}`

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/login` · `/Auth/Login` | 🌐 Anónimo | Formulario de inicio de sesión |
| POST | `/login` · `/Auth/Login` | 🌐 Anónimo | Autenticar usuario → emite cookie `DFIT_AUTH_SESSION` con Claims |
| GET | `/logout` · `/Auth/Logout` | 🔒 Autenticado | Cierre de sesión (destruye cookie + session) |
| GET | `/registro` · `/Auth/Register` | 🌐 Anónimo | Formulario de registro |
| POST | `/registro` · `/Auth/Register` | 🌐 Anónimo | Crear nuevo usuario (usa Builder + Observer) |
| GET | `/access-denied` · `/Auth/AccessDenied` | 🌐 Anónimo | Página de acceso denegado |

> [!NOTE]
> `HomeController` conserva redirecciones de compatibilidad (`/Home/Login` → `/Auth/Login`, etc.) para que las URLs antiguas sigan funcionando.

### 4.2 Gestión de Usuarios (Admin)

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/Home/Dashboard` | 🔴 Admin | Lista de todos los usuarios + filtro de búsqueda |
| GET | `/Home/CreateUser` | 🔴 Admin | Formulario crear usuario |
| POST | `/Home/CreateUser` | 🔴 Admin | Guardar nuevo usuario |
| GET | `/Home/EditUser/{id}` | 🔴 Admin | Formulario editar usuario |
| POST | `/Home/EditUser` | 🔴 Admin | Actualizar datos de usuario |
| POST | `/Home/DeleteUser` | 🔴 Admin | Eliminar usuario de Firestore |
| POST | `/Home/ToggleUserStatus` | 🔴 Admin | Activar/Desactivar cuenta de usuario |
| GET | `/Home/Profile/{id}` | 🔒 Admin o Propietario | Ver perfil de usuario |
| POST | `/Home/Profile` | 🔒 Admin o Propietario | Actualizar nombre, correo y/o contraseña |

### 4.3 Membresías

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/Home/Membresias` | 🔴 Admin | Lista de planes de membresía |
| GET | `/Home/CreateMembresia` | 🔴 Admin | Formulario nueva membresía |
| POST | `/Home/CreateMembresia` | 🔴 Admin | Guardar nueva membresía |
| GET | `/Home/EditMembresia/{id}` | 🔴 Admin | Formulario editar membresía |
| POST | `/Home/EditMembresia` | 🔴 Admin | Actualizar membresía |
| POST | `/Home/DeleteMembresia` | 🔴 Admin | Eliminar membresía |
| GET | `/Home/AssignMembresia?usuarioId={id}` | 🔴 Admin | Seleccionar plan para asignar a usuario |
| POST | `/Home/AssignMembresia` | 🔴 Admin | Crear registro `MembresiasUsuarios` (usa `ReglasMembresia.CalcularFechaFin`) |
| GET | `/Home/MiMembresia/{id}` | 🔒 Admin o Propietario | Ver membresía activa del usuario |
| POST | `/Home/CancelMembresia` | 🔒 Admin o Propietario | Usuario cancela su membresía |
| POST | `/Home/AdminRemoveMembresia` | 🔴 Admin | Admin remueve membresía de usuario |

### 4.4 Recepción, Pagos y Control de Vigencia 🆕

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/Home/Recepcion` | 🟡 Admin o Recepcionista | **Ventana de Recepción:** monitor de vigencias, búsqueda ágil de socios, cobro rápido y KPI de caja del día |
| POST | `/Home/RegistrarSocioRecepcion` | 🟡 Admin o Recepcionista | Registrar nuevo socio ágilmente con opción de cobro y activación de plan inmediato |
| GET | `/Home/RegistrarPago?usuarioId={id}` | 🟡 Admin o Recepcionista | Formulario de pago con previsualización de cálculo de vigencia |
| POST | `/Home/RegistrarPago` | 🟡 Admin o Recepcionista | **Adecuación/Corrección Funcional:** procesa el pago (Strategy) y **actualiza de inmediato la membresía y vigencia** del socio (`ReglasMembresia.CalcularPeriodoVigencia`) |
| GET | `/Home/PagosUsuario/{id}` | 🔒 Admin, Recepcionista o Propietario | Historial de pagos de un socio |
| GET | `/Home/ReporteFinanciero` | 🔴 Admin | Reporte global: ingresos totales y del mes |

### 4.5 Control de Asistencia

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/Home/Asistencia` | 🟡 Admin o Recepcionista | Panel de asistencia del día actual |
| POST | `/Home/RegistrarAsistencia` | 🟡 Admin o Recepcionista | Registrar entrada manual (verifica membresía activa y vigente) |
| GET | `/Home/PantallaQR` | 🟡 Admin o Recepcionista | Pantalla con código QR en tiempo real |
| GET | `/Home/GenerarTokenQR` | 🟡 Admin o Recepcionista | API JSON que devuelve el token QR actual |
| GET | `/Home/CheckIn?token={token}` | 🔒 Autenticado | Validar QR y registrar asistencia (usa Proxy + Singleton con 30s de gracia) |

### 4.6 Rutinas y Horarios

| Método | Ruta | Acceso | Descripción |
|---|---|---|---|
| GET | `/Home/Rutinas` | 🔒 Autenticado | Lista de rutinas activas |
| GET | `/Home/CreateRutina` | 🔴 Admin | Formulario nueva rutina |
| POST | `/Home/CreateRutina` | 🔴 Admin | Guardar rutina |
| GET | `/Home/EditRutina/{id}` | 🔴 Admin | Formulario editar rutina |
| POST | `/Home/EditRutina` | 🔴 Admin | Actualizar rutina |
| POST | `/Home/DeleteRutina` | 🔴 Admin | Desactivar rutina (soft delete) |
| GET | `/Home/Horarios` | 🔒 Autenticado | Lista de horarios semanales |
| GET | `/Home/CreateHorario` | 🔴 Admin | Formulario nuevo horario |
| POST | `/Home/CreateHorario` | 🔴 Admin | Guardar horario |
| GET | `/Home/EditHorario/{id}` | 🔴 Admin | Formulario editar horario |
| POST | `/Home/EditHorario` | 🔴 Admin | Actualizar horario |
| POST | `/Home/DeleteHorario` | 🔴 Admin | Eliminar horario |

**Leyenda de acceso:**
- 🌐 Anónimo — No requiere autenticación
- 🔒 Autenticado — Requiere cookie de sesión válida (`[Authorize]`)
- 🔒 Admin, Recepcionista o Propietario — Autenticado + validación con `PermisosHelper.EsAdminOPropietario()`
- 🟡 Admin o Recepcionista — Requiere rol `Admin` o `Recepcionista` (`[Authorize(Roles = "Admin,Recepcionista")]`)
- 🔴 Admin — Requiere rol `Admin` (`[Authorize(Roles = "Admin")]`)

---

## 5. Sistema de Autenticación y Control de Acceso 🆕

### 5.1 Flujo de Autenticación con Hasheo Seguro y Rate Limiter

```mermaid
sequenceDiagram
    actor Usuario
    participant Login as Auth/Login (Vista)
    participant RateLim as IRateLimiter
    participant AuthCtrl as AuthController
    participant Hasher as PasswordHasherService
    participant Firestore

    Usuario->>Login: Ingresa correo y contraseña
    Login->>AuthCtrl: POST /Auth/Login (LoginViewModel)
    AuthCtrl->>RateLim: Verificar("login", correo, ipCliente)
    alt Bloqueado temporalmente por intentos fallidos
        RateLim-->>AuthCtrl: Bloqueado (tiempo restante)
        AuthCtrl-->>Usuario: Vista Login con alerta de bloqueo temporal
    else Acceso permitido para evaluar
        AuthCtrl->>Firestore: Buscar usuario por Correo
        Firestore-->>AuthCtrl: DocumentSnapshot
        alt Usuario no encontrado
            AuthCtrl-->>Usuario: "Correo no registrado"
        else Usuario existe
            AuthCtrl->>Hasher: VerifyPassword(passwordAlmacenada, passwordIngresada)
            alt Contraseña incorrecta
                AuthCtrl->>RateLim: RegistrarFallo("login", correo, ipCliente)
                AuthCtrl-->>Usuario: "Contraseña incorrecta (intentos restantes / bloqueo)"
            else Contraseña válida
                AuthCtrl->>RateLim: RegistrarExito("login", correo, ipCliente)
                opt Si la contraseña estaba en texto plano legado (!IsHashed)
                    AuthCtrl->>Hasher: HashPassword(passwordIngresada)
                    AuthCtrl->>Firestore: UpdateAsync("PasswordHash", nuevoHashPBKDF2)
                end
                AuthCtrl->>AuthCtrl: Emitir Claims (Id, Nombre, Email, Role)
                AuthCtrl->>AuthCtrl: SignInAsync (Cookie DFIT_AUTH_SESSION)
                AuthCtrl-->>Usuario: Redirect → Dashboard (Admin), Recepcion (Recepcionista) o MiMembresia (Usuario)
            end
        end
    end
```

### 5.2 Configuración de Autenticación (Program.cs)

```csharp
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
```

### 5.3 Control de Acceso por Niveles (RBAC: Admin, Recepcionista, Usuario)

```mermaid
graph TD
    subgraph Nivel1["Nivel 1: Controlador"]
        A["[Authorize] en HomeController"]
        B["[AllowAnonymous] en AuthController"]
    end

    subgraph Nivel2["Nivel 2: Acción y Roles"]
        C["[Authorize(Roles = 'Admin')]"]
        D["[Authorize(Roles = 'Admin,Recepcionista')]"]
        E["Sin atributo de rol (hereda [Authorize])"]
    end

    subgraph Nivel3["Nivel 3: Lógica de negocio"]
        F["PermisosHelper.EsAdminOPropietario()"]
        G["PermisosHelper.EsAdmin()"]
        H["PermisosHelper.ObtenerUsuarioId()"]
    end

    A --> C
    A --> D
    A --> E
    E --> F
    E --> G
    E --> H
    B --> I["Rutas públicas: login, registro, acceso denegado"]
```

| Nivel | Mecanismo | Dónde se aplica |
|---|---|---|
| **Controlador** | `[Authorize]` en `HomeController` | Todas las acciones requieren autenticación por defecto |
| **Acción (Admin)** | `[Authorize(Roles = "Admin")]` | Dashboard general, CRUD de usuarios, planes de membresía, rutinas y horarios |
| **Acción (Recepción)** | `[Authorize(Roles = "Admin,Recepcionista")]` | Consola de recepción (`/Home/Recepcion`), cobro rápido, pagos e ingresos |
| **Lógica** | `User.EsAdminOPropietario(id)` | Profile, MiMembresia, PagosUsuario, CancelMembresia |
| **Anónimo** | `[AllowAnonymous]` | Login, Register, AccessDenied, redirecciones de compatibilidad |

### 5.4 PermisosHelper — Extensiones de ClaimsPrincipal

| Método | Firma | Comportamiento |
|---|---|---|
| `EsAdmin()` | `ClaimsPrincipal?.EsAdmin() → bool` | Verifica si el claim `Role` es `"Admin"` |
| `ObtenerUsuarioId()` | `ClaimsPrincipal?.ObtenerUsuarioId() → string?` | Extrae el claim `NameIdentifier` |
| `EsAdminOPropietario()` | `ClaimsPrincipal?.EsAdminOPropietario(targetId) → bool` | `true` si es Admin **o** si su ID coincide con el `targetId` |

### 5.5 Sincronización de Sesión Multi-Pestaña (`dfit-sincronizacion-sesion.js`)

DFIT implementa una arquitectura de comunicación entre pestañas (*cross-tab state sync*) para resolver el problema clásico de desincronización de sesión:

```mermaid
sequenceDiagram
    autonumber
    actor Usuario
    participant TabA as Pestaña A (Activa)
    participant TabB as Pestaña B (En segundo plano)
    participant Channel as BroadcastChannel / StorageEvent
    participant Server as Backend / AuthController

    Usuario->>TabA: Clic en "Cerrar sesión"
    TabA->>Channel: emit("cerrar_sesion")
    TabA->>Server: GET /logout
    Channel-->>TabB: Evento "cerrar_sesion"
    TabB->>TabB: Detecta cierre de sesión
    TabB-->>Usuario: Redirección automática a /login
```

| Componente | Mecanismo | Propósito |
|---|---|---|
| **Canal Principal** | `BroadcastChannel("dfit_canal_autenticacion")` | Comunicación bidireccional y de baja latencia entre pestañas |
| **Fallback Universal** | `window.addEventListener("storage")` | Respaldo para navegadores o entornos donde `BroadcastChannel` esté restringido |
| **Identidad en DOM** | `<body data-usuario-id="...">` en `_Layout.cshtml` | Permite a cada vista comparar el usuario que dibujó el HTML contra la cookie activa |
| **Detección en Reactivación** | `document.addEventListener("visibilitychange")` | Al traer al frente una pestaña en segundo plano, valida si la sesión cambió o caducó |
| **Intercambio de Cuenta** | Evento `cambio_cuenta` | Si el usuario inicia sesión con otra cuenta en la pestaña B, la pestaña A se actualiza sin pantalla de error |

### 5.6 Canales de Asistencia, Atajo de Teclado y Accesibilidad (`_AssistanceDrawer.cshtml`) 🆕

Diseñado como un drawer lateral offcanvas reutilizable (`#assistanceDrawer`), accesible desde cualquier punto del sistema:

- **Atajo Dinámico de Teclado**: Soporte para apertura y cierre rápido mediante combinación de teclas configurable (por defecto `Ctrl + /` o `Cmd + /` en macOS). Cuenta con detección inteligente para no interferir con campos de entrada de texto.
- **Canales de Atención Directa**: Enlaces rápidos a WhatsApp corporativo con mensaje precargado, soporte por correo (`soporte@dfitpower.com`) y teléfono de recepción.
- **Recordar Correo Electrónico**: Checkbox interactivo que persiste el correo en `localStorage` (`dfit_saved_email`) para agilizar logins recurrentes.
- **Limpieza Rápida de Entradas**: Botón integrado (`btn-clear-input`) para vaciar los campos de formulario de forma accesible.
- **Compatibilidad con Lectores de Pantalla**: Alertas con atributos `role="alert"` y `aria-live="assertive"` para feedback inmediato de errores de validación.

### 5.7 Criptografía y Hasheo de Contraseñas (OWASP A02:2021) 🆕

Para cumplir con el estándar **OWASP Top 10 - A02:2021 (Fallos Criptográficos)**, DFIT erradicó el almacenamiento de contraseñas en texto plano:

- **Algoritmo**: PBKDF2 (Password-Based Key Derivation Function 2) con HMAC-SHA256/512.
- **Sal Aleatoria Criptográfica**: Sal de 128 bits generada por cada contraseña, garantizando que dos usuarios con la misma clave tengan hashes completamente distintos e impidiendo ataques de tablas arcoíris (*rainbow tables*).
- **Factor de Trabajo**: Más de 100,000 iteraciones mediante `Microsoft.AspNetCore.Identity.PasswordHasher<T>`, mitigando ataques de fuerza bruta por GPU.
- **Cobertura Integral (6 puntos del sistema)**:
  1. **Registro Público**: `AuthController.Register` construye el usuario pasando la clave por el hasher.
  2. **Alta por Administrador**: `HomeController.CreateUser` hashea antes de persistir en Firestore.
  3. **Registro Rápido en Recepción**: `HomeController.RegistrarSocioRecepcion` hashea la clave elegida o el DNI predeterminado.
  4. **Edición de Perfil**: `HomeController.Profile` genera un nuevo hash si se define una nueva contraseña.
  5. **Patrón Builder**: `UsuarioBuilder.SetPassword()` inyecta el `IPasswordHasherService`.
  6. **Autenticación (Login)**: `AuthController.Login` usa `VerifyPassword()` para contrastar hashes.

> [!IMPORTANT]
> **Migración Transparente de Contraseñas Legadas**:
> La implementación de `PasswordHasherService` detecta si un registro preexistente contiene texto plano mediante `IsHashed()`. Al iniciar sesión correctamente, valida la clave e **inmediatamente rehashea el campo en Firestore a formato PBKDF2**, logrando una transición 100% transparente sin obligar al usuario a restablecer su contraseña.

### 5.8 Mitigaciones de Seguridad OWASP según Reporte ZAP 🆕

Tras la auditoría de seguridad automatizada con OWASP ZAP, se aplicaron controles en el pipeline HTTP de `Program.cs` y en la arquitectura de autenticación:

1. **Content Security Policy (CSP)**:
   Restricción de fuentes seguras (`self`, Google Fonts, Cloudflare CDN) para prevenir inyección de scripts (XSS).
2. **Mitigación de Clickjacking**:
   Inyección de cabecera `X-Frame-Options: SAMEORIGIN` e inclusión de `frame-ancestors 'self'` en CSP.
3. **MIME Sniffing Prevention**:
   Cabecera `X-Content-Type-Options: nosniff` para evitar ataques basados en interpretación errónea de contenidos.
4. **Protección contra Fuerza Bruta y Credential Stuffing (`RateLimiter`)**:
   Límite de intentos fallidos consecutivos por cuenta e IP pública. Bloqueo temporal exponencial con reinicio automático tras éxito.
5. **Filtrado de IP para Entornos Cloud / Proxy (`IpHelper`)**:
   Distingue IPs públicas de rangos privados o de loopback (Render/Cloudflare), evitando que un bloqueo por IP afecte a múltiples usuarios bajo el mismo balanceador.
6. **Refactorización de `FirebaseConfig`**:
   Reducción de complejidad condicional a un máximo de 2 niveles utilizando cláusulas de guarda tempranas.

---

## 6. Patrones de Diseño Implementados

```mermaid
classDiagram
    %% SINGLETON
    class IQRTokenService {
        <<interface>>
        +GetCurrentToken() string
        +ValidateToken(token) bool
    }
    class QRTokenManager {
        -_currentToken: string
        -_tokenExpiration: DateTime
        +GetCurrentToken() string
        +ValidateToken(token) bool
        -GenerateNewToken() void
    }
    IQRTokenService <|.. QRTokenManager : implementa

    %% PROXY
    class IGymAccess {
        <<interface>>
        +RegistrarAsistencia(usuarioId) bool
        +MensajeError: string
    }
    class RealGymAccess {
        -_db: FirestoreDb
        +RegistrarAsistencia(usuarioId) bool
    }
    class GymAccessProxy {
        -_realAccess: RealGymAccess
        -_db: FirestoreDb
        +RegistrarAsistencia(usuarioId) bool
    }
    IGymAccess <|.. RealGymAccess : implementa
    IGymAccess <|.. GymAccessProxy : implementa
    GymAccessProxy --> RealGymAccess : delega si hay membresía

    %% STRATEGY
    class IPaymentStrategy {
        <<interface>>
        +CalculateFinalAmount(amount) decimal
    }
    class CashStrategy {
        +CalculateFinalAmount(amount) decimal
    }
    class CardStrategy {
        +CalculateFinalAmount(amount) decimal
    }
    class PaymentContext {
        -_strategy: IPaymentStrategy
        +SetStrategy(strategy) void
        +ExecutePayment(amount) decimal
        +ExecutePaymentForAmount(amount) decimal
    }
    IPaymentStrategy <|.. CashStrategy
    IPaymentStrategy <|.. CardStrategy
    PaymentContext --> IPaymentStrategy : usa

    %% OBSERVER
    class IObserver {
        <<interface>>
        +Update(usuario) void
    }
    class ISubject {
        <<interface>>
        +Attach(observer) void
        +Detach(observer) void
        +Notify(usuario) void
    }
    class UserRegistrationSubject {
        -_observers: List~IObserver~
        +Notify(usuario) void
    }
    class EmailNotificationObserver {
        +Update(usuario) void
    }
    class LogNotificationObserver {
        +Update(usuario) void
    }
    ISubject <|.. UserRegistrationSubject
    IObserver <|.. EmailNotificationObserver
    IObserver <|.. LogNotificationObserver
    UserRegistrationSubject --> IObserver : notifica

    %% BUILDER
    class UsuarioBuilder {
        -_usuario: Usuario
        +SetDatosBasicos(n,a,c) UsuarioBuilder
        +SetPassword(pwd) UsuarioBuilder
        +SetRol(rol) UsuarioBuilder
        +SetDefaults() UsuarioBuilder
        +Build() Usuario
    }
    UsuarioBuilder --> Usuario : construye
```

### Resumen de Patrones

| Patrón | Clase | Propósito en DFIT |
|---|---|---|
| **Singleton** | `QRTokenManager` | Un único token QR activo para toda la app, se regenera cada 60 segundos |
| **Proxy** | `GymAccessProxy` → `RealGymAccess` | Intercepta el registro de asistencia y verifica membresía activa antes de permitir el acceso |
| **Strategy** | `CashStrategy` / `CardStrategy` + `PaymentContext` | Permite cambiar la lógica de cálculo de pago (efectivo sin recargo, tarjeta +5%) en tiempo de ejecución. `ExecutePaymentForAmount` selecciona automáticamente la estrategia según el monto |
| **Observer** | `UserRegistrationSubject` → `EmailNotificationObserver` + `LogNotificationObserver` | Al registrar un usuario, notifica automáticamente a múltiples sistemas (simulado: email y log) |
| **Builder** | `UsuarioBuilder` | Construye un objeto `Usuario` de forma fluida y legible, evitando constructores con muchos parámetros |

---

## 7. Utilidades Transversales (Capa Utils) 🆕

### 7.1 EnvLoader — Carga de Variables de Entorno

```mermaid
flowchart LR
    A[".env archivo"] --> B["EnvLoader.Load()"]
    B --> C{"¿Variable ya existe\nen el sistema?"}
    C -->|Sí| D["No sobrescribe\n(prioridad del sistema)"]
    C -->|No| E["SetEnvironmentVariable()"]
```

| Característica | Detalle |
|---|---|
| **Búsqueda jerárquica** | ContentRoot → padre → abuelo → CWD → BaseDirectory |
| **Formatos soportados** | Valores simples, con comillas (`"..."`), multilínea, comentarios `#` |
| **No sobrescribe** | Si la variable ya existe en el sistema (Render, Docker), no la reemplaza |
| **Uso** | `EnvLoader.Load(contentRootPath)` en `Program.cs` al arrancar |

### 7.2 FirebaseConfig — Configuración Dual de Credenciales

| Opción | Fuente | Ideal para |
|---|---|---|
| **A** | `FIREBASE_CLIENT_EMAIL` + `FIREBASE_PRIVATE_KEY` | Render, Cloud, producción |
| **B** | `FIREBASE_KEY_PATH` o `firebase-key.json` local | Desarrollo local |

Si ninguna opción produce credenciales válidas, lanza `InvalidOperationException` con instrucciones claras.

### 7.3 ReglasMembresia — Reglas de Negocio Puras

```csharp
public static class ReglasMembresia
{
    public static DateTime CalcularFechaFin(DateTime fechaInicio, int duracionDias)
        => fechaInicio.AddDays(duracionDias);

    public static bool PermiteAcceso(bool activa, DateTime fechaFin, DateTime ahora)
        => activa && fechaFin > ahora;
}
```

> [!TIP]
> `ReglasMembresia` está diseñado como **funciones puras** — no depende del reloj del sistema (`DateTime.Now`) sino que recibe el instante como parámetro, lo que permite testear todos los casos borde sin mockear el tiempo.

---

## 8. Pruebas Unitarias 🆕

### 8.1 Arquitectura del Proyecto de Tests

| Componente | Descripción |
|---|---|
| **Framework** | MSTest v4 (SDK `MSTest.Sdk/4.0.2`) |
| **Target** | `net10.0` (mismo que el proyecto principal) |
| **Referencia** | `ProjectReference` a `Dfit.csproj` |
| **Paralelismo** | Habilitado a nivel de método (`ExecutionScope.MethodLevel`) |
| **Clase base** | `PruebaDocumentada` — helper `Comprobar<T>()` que loguea esperado/obtenido en el informe TRX |

### 8.2 Inventario de Pruebas (100 tests)

```mermaid
pie title Distribución de Pruebas por Categoría (Total: 100)
    "Seguridad, Hash y Anti-Bot" : 42
    "Rol Entrenador y Evaluaciones" : 22
    "Pagos y Vigencia" : 16
    "Permisos y Acceso" : 17
    "Errores HTTP" : 6
```

| Suite de Pruebas | Cantidad | Qué cubre |
|---|---|---|
| `EntrenadorFuncionesAvanzadasTests.cs` | 12 | Evaluaciones físicas y rutinas personalizadas de entrenador |
| `RateLimiterTests.cs` | 12 | Bloqueo temporal por cuenta e IP pública (fuerza bruta / spraying) |
| `PermisosHelperTests.cs` | 11 | Validación de roles (`Admin`, `Recepcionista`, `Entrenador`), propiedad y claims |
| `RolEntrenadorPermisosTests.cs` | 10 | Reglas de autorización específicas para el rol `Entrenador` |
| `CalculoVigenciaTests.cs` | 9 | Cálculo de fechas de vigencia y períodos |
| `PasswordHasherTests.cs` | 8 | Hashing PBKDF2, sal aleatoria y migración transparente |
| `PaymentContextTests.cs` | 7 | Patrón Strategy de pagos y umbrales |
| `ErrorControllerTests.cs` | 6 | Vistas y códigos HTTP (`401`, `403`, `404`, `423`, `500`) |
| `MembresiaAccesoTests.cs` | 6 | Reglas puras de acceso por membresía activa/vencida |
| `TurnstileCaptchaValidatorTests.cs` | 6 | Validación de tokens Cloudflare Turnstile |
| `DispositivoConfiableTests.cs` | 5 | Gestión y revocación de dispositivos confiables |
| `RegistroValidacionTests.cs` | 5 | Entropía y reglas OWASP en registro de contraseñas |
| `AuthTrimAndStatusTests.cs` | 3 | Normalización de correo y códigos de estado en autenticación |

### 8.3 Ejecución

```bash
# Desde la raíz de la solución
dotnet test

# Con reporte TRX (aprovecha PruebaDocumentada)
dotnet test --logger "trx;LogFileName=resultados.trx"
```

### 8.4 Documentación Formal IEEE 829 y Ciclo TDD 🆕

El repositorio incorpora en `docs/pruebas-unitarias/` un marco formal de testing bajo la norma internacional **IEEE 829**:

| Documento / Recurso | Propósito y Contenido |
|---|---|
| `IEEE829-CASOS.md` | Especificación de diseño de pruebas, identificadores únicos de caso, precondiciones, entradas, salidas esperadas y matriz de trazabilidad con requerimientos. |
| `GUIA_DEMOSTRACION.md` | Procedimiento de verificación paso a paso para auditorías y demostración en vivo de las pruebas. |
| `Ejecutar-Evidencia.ps1` | Script automatizado en PowerShell que ejecuta MSTest y recopila evidencias en formato TRX, JSON y texto. |
| `evidencias/` | Registros históricos del ciclo TDD: `baseline.trx` (10 pruebas iniciales), `red.trx` (fallo provocado al aislar lógica), `green.trx` (24 pruebas aprobadas con `ReglasMembresia`) y `refactor.trx`. |

---

## 9. Diagrama de Comunicación — Flujo de Check-in por QR

```mermaid
sequenceDiagram
    actor Usuario
    participant PantallaQR as PantallaQR (Vista)
    participant GenerarToken as GET /GenerarTokenQR
    participant QRTokenManager as QRTokenManager (Singleton)
    participant CheckIn as GET /CheckIn?token=xxx
    participant GymProxy as GymAccessProxy (Proxy)
    participant Firestore

    loop Cada 30 segundos (JS polling)
        PantallaQR->>GenerarToken: fetch("/Home/GenerarTokenQR")
        GenerarToken->>QRTokenManager: GetCurrentToken()
        QRTokenManager-->>GenerarToken: token (nuevo si expiró)
        GenerarToken-->>PantallaQR: { token: "guid" }
        PantallaQR->>PantallaQR: Renderiza QR con la URL /CheckIn?token=guid
    end

    Usuario->>PantallaQR: Escanea QR con el celular
    Usuario->>CheckIn: GET /CheckIn?token=guid
    CheckIn->>QRTokenManager: ValidateToken(token)
    QRTokenManager-->>CheckIn: true / false

    alt Token válido
        CheckIn->>GymProxy: RegistrarAsistencia(userId)
        GymProxy->>Firestore: Consulta MembresiasUsuarios (activa + no vencida)
        Firestore-->>GymProxy: resultado
        alt Tiene membresía activa
            GymProxy->>Firestore: AddAsync(Asistencias)
            GymProxy-->>CheckIn: true, "Asistencia registrada"
        else Sin membresía
            GymProxy-->>CheckIn: false, "Acceso denegado"
        end
        CheckIn-->>Usuario: Vista CheckInResult (éxito o denegado)
    else Token expirado / inválido
        CheckIn-->>Usuario: Vista CheckInResult (QR expirado)
    end
```

---

## 10. Diagrama de Comunicación — Registro de Usuario

```mermaid
sequenceDiagram
    actor Visitante
    participant View as Auth/Register.cshtml
    participant Controller as AuthController
    participant Builder as UsuarioBuilder
    participant Firestore
    participant Subject as UserRegistrationSubject (Observer)
    participant EmailObs as EmailNotificationObserver
    participant LogObs as LogNotificationObserver

    Visitante->>View: Llena el formulario de registro
    View->>Controller: POST /Auth/Register (RegisterViewModel)
    Controller->>Firestore: Verifica correo duplicado
    Firestore-->>Controller: Sin duplicado
    Controller->>Builder: SetDatosBasicos() .SetPassword() .SetRol() .SetDefaults() .Build()
    Builder-->>Controller: Usuario construido
    Controller->>Firestore: docRef.SetAsync(usuario)
    Controller->>Subject: Notify(nuevoUsuario)
    Subject->>EmailObs: Update(usuario) → "Enviando email bienvenida (simulado)"
    Subject->>LogObs: Update(usuario) → "LOG: Nuevo usuario registrado"
    Controller-->>View: RedirectToAction("Login")
```

---

## 11. Diagrama de Arquitectura General

```mermaid
graph TB
    subgraph Cliente["🌐 Cliente (Navegador)"]
        Browser["Bootstrap 5 + Razor Views\n(.cshtml)"]
        SyncTab["Módulo de Sincronización\n(dfit-sincronizacion-sesion.js\nBroadcastChannel + Storage)"]
        Drawer["Canales de Soporte\n(_AssistanceDrawer.cshtml\nWhatsApp, Email, A11y)"]
        Browser --- SyncTab
        Browser --- Drawer
    end

    subgraph Servidor["🖥️ ASP.NET Core MVC (.NET 10)"]
        Router["Middleware Pipeline\n(Routing, StaticFiles, Kestrel,\nSession, Authentication, Authorization)"]

        subgraph Controllers["📋 Controllers"]
            AuthCtrl["AuthController\n(Login, Register, Logout,\nAccessDenied)"]
            HomeCtrl["HomeController\n(CRUD, Membresías, Pagos,\nAsistencia, Rutinas, Horarios)"]
        end

        subgraph Utils["🔧 Utils"]
            EnvLoader["EnvLoader\n(carga .env)"]
            FBConfig["FirebaseConfig\n(credenciales dual)"]
            Permisos["PermisosHelper\n(EsAdmin, EsAdminOPropietario)"]
        end

        subgraph Modelos["📊 Modelos"]
            Reglas["ReglasMembresia\n(funciones puras)"]
        end

        subgraph Patrones["📐 Design Patterns"]
            Singleton["Singleton\nQRTokenManager"]
            Proxy["Proxy\nGymAccessProxy"]
            Strategy["Strategy\nPaymentContext"]
            Observer["Observer\nUserRegistrationSubject"]
            Builder["Builder\nUsuarioBuilder"]
        end

        DI["DI Container\n(Program.cs)"]
    end

    subgraph Firebase["☁️ Google Firebase (Cloud)"]
        Firestore["Cloud Firestore\nProyecto: dfit-gym"]
        Auth["FirebaseAdmin SDK\n(Credential)"]
    end

    subgraph Testing["🧪 Pruebas Unitarias & IEEE 829"]
        MSTest["MSTest v4\n31 tests (100% OK)\n5 clases + TRX"]
        IEEE["Docs IEEE 829\n(Planes, Guía, Casos)"]
        MSTest --- IEEE
    end

    Browser -->|HTTP Request| Router
    Router --> AuthCtrl
    Router --> HomeCtrl
    AuthCtrl --> Observer
    AuthCtrl --> Builder
    HomeCtrl --> Singleton
    HomeCtrl --> Proxy
    HomeCtrl --> Strategy
    HomeCtrl --> Reglas
    HomeCtrl -.->|usa| Permisos
    DI -.--->|Inyecta| AuthCtrl
    DI -.--->|Inyecta| HomeCtrl
    DI -.--->|Inyecta| Proxy
    DI -.--->|Inyecta| Strategy
    EnvLoader -.->|carga .env| FBConfig
    FBConfig -->|inicializa| Firestore
    AuthCtrl -->|Login/Register| Firestore
    HomeCtrl -->|CRUD| Firestore
    Proxy -->|Consulta membresía| Firestore
    Auth -->|service account| Firestore
    HomeCtrl -->|Responde| Browser
    AuthCtrl -->|Responde| Browser
    MSTest -.->|testea| Strategy
    MSTest -.->|testea| Reglas
    MSTest -.->|testea| Permisos
    MSTest -.->|testea| EnvLoader
```

---

## 12. Configuración de Entorno y Requerimientos

### 12.1 Variables / Archivos de Configuración

| Archivo | Propósito |
|---|---|
| `.env.example` | 🆕 Plantilla de variables de entorno con instrucciones |
| `.env` (no commiteado) | 🆕 Variables de entorno locales (cargado por `EnvLoader`) |
| `appsettings.json` | Logging + connection string SQL (legada, no activa) |
| `appsettings.Development.json` | Overrides para desarrollo local |
| `firebase-key.json` | Credenciales del Service Account de Google/Firebase (⚠️ en repo) |

### 12.2 Variables de Entorno

| Variable | Requerida | Descripción |
|---|---|---|
| `FIREBASE_PROJECT_ID` | Opcional | ID del proyecto Firebase (default: `dfit-gym-cd550`) |
| `FIREBASE_CLIENT_EMAIL` | Opción A | Email del service account |
| `FIREBASE_PRIVATE_KEY` | Opción A | Clave RSA privada (soporta `\\n` literal) |
| `FIREBASE_KEY_PATH` | Opción B | Ruta al archivo JSON de credenciales |
| `PORT` | Opcional | Puerto de escucha (detectado por Kestrel para Render/Cloud/Docker) |
| `ASPNETCORE_ENVIRONMENT` | Opcional | `Development` (localhost) o `Production` (wildcard `http://*:{PORT}`) |

### 12.3 Requerimientos para Ejecutar Localmente

1. **.NET SDK 10.0** instalado
2. Archivo `.env` o `firebase-key.json` válido en la raíz
3. Proyecto Firebase `dfit-gym-cd550` creado con Firestore habilitado
4. Comando: `dotnet run` desde la carpeta `Dfit/`
   > Kestrel detectará automáticamente si el entorno es `Development` para bindear a `localhost:{PORT}` o wildcard `http://*:{PORT}` en `Production`.

### 12.4 Requerimientos para Docker

```bash
docker build -t dfit .
docker run -p 8080:8080 dfit
```

> [!NOTE]
> El Dockerfile y el proyecto apuntan a `.NET 10.0` (`mcr.microsoft.com/dotnet/sdk:10.0` y `mcr.microsoft.com/dotnet/aspnet:10.0`).

---

## 13. Dependencias NuGet (`.csproj`)

### Proyecto Principal (`Dfit.csproj`)

| Paquete | Versión | Uso |
|---|---|---|
| `FirebaseAdmin` | 3.5.0 | Inicialización de Firebase App, autenticación con Google Credentials |
| `Google.Cloud.Firestore` | 4.3.0 | Cliente Firestore: lectura/escritura de documentos |
| `Microsoft.EntityFrameworkCore.SqlServer` | 8.0.0 | ⚠️ Legado — no activo |
| `Microsoft.EntityFrameworkCore.Design` | 8.0.0 | ⚠️ Legado — no activo |
| `Microsoft.EntityFrameworkCore.Tools` | 8.0.0 | ⚠️ Legado — no activo |

### Proyecto de Tests (`PruebasUnitarias.csproj`)

| Paquete / SDK | Versión | Uso |
|---|---|---|
| `MSTest.Sdk` | 4.0.2 | Framework de testing (incluye MSTest.TestFramework + TestAdapter) |
| `ProjectReference: Dfit.csproj` | — | Acceso directo a modelos, utils y patrones |

### Frontend (wwwroot/lib — librerías de cliente)

- **Bootstrap 5** — Grid, componentes UI, formularios, offcanvas drawer
- **jQuery** — Manipulación DOM, AJAX requests (polling QR)
- **dfit-sincronizacion-sesion.js** — Pub/Sub cross-tab vía BroadcastChannel y Storage Events

---

## 14. Observaciones y Puntos de Mejora

| # | Observación | Severidad | Estado |
|---|---|---|---|
| 1 | `firebase-key.json` commiteado al repo — riesgo de exposición de credenciales | 🔴 Crítico | ⚠️ Mitigado parcialmente con `EnvLoader` + `FirebaseConfig` (soporte para variables de entorno), pero el archivo aún está en el repo |
| 2 | ~~Contraseñas almacenadas en texto plano~~ → Hasheo robusto con PBKDF2 + sal aleatoria (128 bits) vía `PasswordHasherService` + migración transparente progresiva | ✅ Resuelto | Cumple con OWASP A02:2021 (Fallos Criptográficos) |
| 3 | ~~No hay autenticación de sesión real~~ → Implementado sistema completo de Cookie Authentication con Claims, `[Authorize]`, roles, expiración de 8h y sliding expiration | ✅ Resuelto | `AuthController` + `Program.cs` |
| 4 | ~~Un solo controlador~~ → Separado en `AuthController` + `HomeController` | ✅ Parcialmente resuelto | Se incorporó el módulo de recepción y autenticación desacoplada |
| 5 | EF Core + SQL Server declarado como dependencia pero sin uso — limpiar el `.csproj` | 🟡 Medio | Pendiente |
| 6 | Incompatibilidad `net10.0` vs imagen Docker `aspnet:8.0` | ✅ Resuelto | Dockerfile actualizado a `dotnet/aspnet:10.0` |
| 7 | Múltiples lecturas secuenciales a Firestore por entidad (sin batch queries ni caché) | 🟡 Medio | Pendiente |
| 8 | `GymAccessProxy` usa `.Result` en métodos async — riesgo de deadlock | 🟠 Alto | Pendiente |
| 9 | 🆕 **100 pruebas unitarias** implementadas cubriendo Criptografía PBKDF2, Turnstile CAPTCHA, Dispositivos Confiables, Entrenador, Rate Limiting, IPs, ErrorController, Strategy, Vigencia, Acceso y PermisosHelper (100% aprobadas) | ✅ Logro | Ejecutables con `dotnet test` (0 errores) |
| 10 | 🆕 Control de acceso granular con `[Authorize(Roles)]` + `PermisosHelper` en lógica de negocio (`Admin`, `Recepcionista`, `Entrenador`, `Usuario`) | ✅ Logro | Resuelve el punto #3 original |
| 11 | 🆕 `EnvLoader` + `FirebaseConfig` permiten configuración sin archivo hardcodeado y con baja complejidad ciclomática | ✅ Logro | Compatible con Render y desarrollo local |
| 12 | 🆕 Sincronización reactiva de sesión multi-pestaña (`dfit-sincronizacion-sesion.js` vía BroadcastChannel) | ✅ Logro | Elimina errores de concurrencia y desincronización entre pestañas |
| 13 | 🆕 Componente compartido de Asistencia y Accesibilidad (`_AssistanceDrawer.cshtml` + `dfit-login.css`) con atajo de teclado dinámico | ✅ Logro | Soporte WhatsApp, correo, botones de borrado y atajo `Ctrl + /` |
| 14 | 🆕 Documentación formal de pruebas bajo norma IEEE 829 y scripts de automatización TRX en `docs/pruebas-unitarias/` | ✅ Logro | Trazabilidad completa con ciclo TDD (Baseline, Red, Green, Refactor) |
| 15 | 🆕 Mitigaciones integrales OWASP ZAP (CSP, X-Frame-Options, X-Content-Type-Options, Rate Limiting con HTTP `423`, Turnstile CAPTCHA adaptativo y Dispositivos Confiables) | ✅ Logro | Protección contra Clickjacking, XSS, MIME Sniffing, bots y fuerza bruta |
| 16 | 🆕 Consola Operativa de Recepción (`/Home/Recepcion`) con rol `Recepcionista` y QR habilitado para `Admin,Recepcionista` (30s de gracia) | ✅ Logro | Monitoreo en vivo de vigencias, altas rápidas, cobro ágil y Check-In QR |
| 17 | 🆕 Módulo de Entrenador (`EvaluacionFisica`, `RutinaUsuario`, `ClaseRoster`) y manejo centralizado de errores HTTP (`ErrorController`) | ✅ Logro | Seguimiento físico, asignación de rutinas y páginas `401`/`403`/`404`/`423`/`500` |
