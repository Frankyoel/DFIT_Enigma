# Guía Técnica y Contextualización Operativa de Pruebas de Carga y Resiliencia (`slowhttptest`)
**Sistema:** DFIT Power — Sistema Web Administrativo Integral  
**Curso:** Calidad y Pruebas de Software (Ciclo 8, ISOF1401A)  
**Semana:** 08 — Pruebas de Servidor, Carga y Resiliencia DoS  
**Herramienta de Auditoría:** `slowhttptest` (v1.9.0)  
**Servidor Bajo Prueba:** ASP.NET Core Kestrel (.NET 9.0)  

---

## 1. Contextualización Operativa del Gimnasio DFIT Power

Para responder a la observación del docente (*"Preparar el escenario contextualizando el caso"*), las pruebas no evalúan números abstractos, sino la capacidad de respuesta y resiliencia del gimnasio ante **flujos reales de socios y eventos operativos**:

| Variable Operativa | Magnitud Real del Negocio | Impacto en la Infraestructura Web |
| :--- | :--- | :--- |
| **Padrón de Socios Activos** | $\approx 1{,}000$ socios afiliados | Base total de usuarios con credenciales y membresías activas. |
| **Aforo Simultáneo en Sala** | 120 personas entrenando | Límite físico de clientes dentro de la sede al mismo tiempo. |
| **Personal en Turno** | 1 Admin, 2 Recepcionistas, 4 Entrenadores | Operadores fijos que usan la web para caja, QR y rutinas. |
| **Puntos de Concurrencia** | Torniquete QR, Móviles en sala, Terminales de Caja | Endpoints críticos que no deben sufrir caídas ni latencia. |

---

## 2. Los 3 Escenarios Contextualizados del Gimnasio

```
  [Conexiones Simultáneas]
      ▲
 2000 ┤                                        ┌── Escenario 3: Estrés / Campaña Fin de Mes
      │                                        │   (Vencimientos masivos + saturación DoS)
  500 ┤                   ┌── Escenario 1:     │
      │                   │   Hora Pico        │
  200 ┤                   │   (Turno Noche)    │
      │  ┌── Escenario 2: │                    │
   50 ┤  │   Slowloris /  │                    │
      │  │   Sótano       │                    │
    0 ┼──┴────────────────┴────────────────────┴────────► Escenarios Operativos
```

### Escenario 1: Carga Controlada en Hora Pico (Turno Noche: 6:30 pm – 9:00 pm)
* **Contexto del Negocio:** A la salida del trabajo y universidades, el gimnasio recibe una oleada continua de personas. En un intervalo de 15 minutos, más de 100 socios cruzan la puerta mientras otros 80 consultan sus ejercicios en sala desde sus móviles y recepción cobra renovaciones.
* **Objetivo de Prueba:** Comprobar que el servidor atienda ráfagas de 50 conexiones/segundo sin congelar la validación del código QR en recepción.
* **Comando de Ejecución:**
  ```bash
  slowhttptest -u http://localhost:5000/ -c 500 -r 50 -i 5 -H -g -o dfit_hora_pico -l 120
  ```

---

### Escenario 2: Slowloris — Conexiones Lentas / Cobertura Degradada en Sótano
* **Contexto del Negocio:** En las zonas de peso libre o vestidores subterráneos de DFIT Power, la señal móvil (3G/4G) es muy deficiente. Múltiples teléfonos intentan cargar la aplicación web pero transmiten los paquetes de red a paso de tortuga. De igual manera, un atacante malicioso puede simular esta conducta (Slowloris) para colgar las ventanillas de recepción.
* **Objetivo de Prueba:** Comprobar que Kestrel detecte a los clientes lentos/zombis y **les corte la conexión proactivamente**, respondiendo a la observación del docente (*"Revisar por qué no cierran las conexiones"*).
* **Comando Solicitado:**
  ```bash
  slowhttptest -H -u http://localhost:5000/ -c 200 -i 30 -r 50 -g -o informe_laboratorio
  ```

---

### Escenario 3: Estrés Extremo y Quiebre — Campaña de Fin de Mes ("Black Friday Fitness")
* **Contexto del Negocio:** Cierre de mes a las 11:59 pm. Vencen más de 300 membresías a la vez y el gimnasio lanza una promoción de 30% de descuento. Cientos de socios y nuevos usuarios intentan ingresar en masa a la página de pagos, combinándose con un ataque de saturación DoS para botar el servidor.
* **Objetivo de Prueba:** Determinar el punto de saturación máxima del pool de hilos y verificar que el servidor no sufra un fallo catastrófico (crash total del proceso).
* **Comando de Ejecución:**
  ```bash
  slowhttptest -H -u http://localhost:5000/ -c 2000 -r 100 -i 10 -p 5 -g -o dfit_estres_fin_de_mes -l 240
  ```

---

## 3. Desglose Detallado de Parámetros de `slowhttptest`

Tomando como base el comando de laboratorio:

```bash
slowhttptest -H -u http://localhost:5000/ -c 200 -i 30 -r 50 -g -o informe_laboratorio
```

A continuación se detalla el significado de cada bandera y su traducción en el entorno operativo:

| Parámetro | Valor Ejemplo | Descripción Técnica | Equivalencia en el Gimnasio DFIT |
| :---: | :---: | :--- | :--- |
| **`-H`** | *(Flag)* | **Slow Headers (Modo Slowloris):** Envía peticiones HTTP `GET` incompletas, transmitiendo cabeceras adicionales a intervalos lentos sin enviar el fin de cabecera (`\r\n\r\n`). | Simula socios cuyos dispositivos móviles retienen la ventanilla de recepción sin terminar de identificarse. |
| **`-u`** | `http://...` | **Target URL:** Especifica la dirección IP/dominio y el puerto del servicio web objetivo a evaluar. | La URL del sistema web administrativo de DFIT Power (`http://localhost:5000/` o IP de red). |
| **`-c`** | `200` | **Connection Count:** Cantidad total de conexiones concurrentes que intentará abrir y sostener la herramienta. | 200 clientes simultáneos intentando ingresar a la plataforma al mismo tiempo. |
| **`-i`** | `30` | **Follow-up Interval (segundos):** Tiempo de espera entre cada fragmento de cabecera que envía el cliente para mantener vivo el socket. | Simula una conexión de red móvil en sótano que solo transmite 1 paquete cada 30 segundos. |
| **`-r`** | `50` | **Connection Rate (conexiones/s):** Velocidad con la que se generan las conexiones nuevas por segundo hasta alcanzar `-c`. | Una ráfaga donde 50 socios por segundo intentan conectar a la web al ingresar a la sede. |
| **`-g`** | *(Flag)* | **Generate Graphs:** Ordena a `slowhttptest` generar estadísticas y gráficos visuales en formatos `.html` y `.csv`. | Evidencia gráfica obligatoria solicitada por el docente para el informe técnico de laboratorio. |
| **`-o`** | `informe_laboratorio` | **Output Prefix:** Nombre base de los archivos generados (se crean `informe_laboratorio.html` e `informe_laboratorio.csv`). | Nombre del entregable documentado para la Semana 08. |
| **`-p`** | `5` | **Probe Connection Timeout (segundos):** Tiempo máximo para considerar que una conexión de prueba legítima fue exitosa. | Si el recepcionista tarda más de 5s en recibir respuesta, se considera que el sistema no está disponible. |
| **`-l`** | `120` | **Test Duration Limit (segundos):** Duración total máxima de la prueba antes de detener la ejecución automáticamente. | Sostiene la prueba de resiliencia durante 2 minutos continuos de estrés. |
| **`-t`** | `GET` | **HTTP Verb:** Método HTTP utilizado para la prueba (por defecto es `GET`, pero admite `POST` con `-B`). | Tipo de petición realizada para consultar las vistas públicas de DFIT Power. |

---

## 4. Plan de Mitigación y Hardening del Servidor Kestrel

En respuesta directa a la observación del docente:
> *"Revisar porque no cierran las conexiones"* — Mg. Gerardo Sarmiento Quistán

Se implementó el endurecimiento en [Dfit/Program.cs](file:///home/ronaldo/Documentos/GitHub/DFIT%20POWER%20Enigma/DFIT_Enigma/Dfit/Program.cs):

```csharp
using Microsoft.AspNetCore.Server.Kestrel.Core;

builder.WebHost.ConfigureKestrel(serverOptions =>
{
    // Mitigación 1 (Slowloris): Timeout estricto para recepción de cabeceras HTTP
    // Si un socket no completa sus cabeceras en 15s, Kestrel lo cierra proactivamente.
    serverOptions.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15);

    // Mitigación 2 (Slow POST): Tasa mínima de transferencia de datos en el cuerpo
    // Exige al menos 100 bytes/segundo con período de gracia de 10s.
    serverOptions.Limits.MinRequestBodyDataRate = new MinDataRate(
        bytesPerSecond: 100, 
        gracePeriod: TimeSpan.FromSeconds(10)
    );

    // Mitigación 3: Liberar conexiones Keep-Alive inactivas tras 60s
    serverOptions.Limits.KeepAliveTimeout = TimeSpan.FromMinutes(1);

    // Mitigación 4: Pool máximo de conexiones concurrentes para evitar saturación de descriptores
    serverOptions.Limits.MaxConcurrentConnections = 1000;
});
```

### ¿Por qué esta solución resuelve la observación?
* **Antes del Hardening:** Kestrel mantenía las 200 conexiones lentas abiertas indefinidamente porque esperaba que el cliente enviara más datos. El informe mostraba *"2000 conexiones en estado Connected"*.
* **Con el Hardening:** Si un cliente envía cabeceras a paso de tortuga (`-i 30`), a los **15 segundos** Kestrel detecta que se superó el `RequestHeadersTimeout`, **corta inmediatamente el socket (estado `closed`)** y libera el recurso.
* En la consola de `slowhttptest`, el estado reflejará:
  ```text
  connected: 0  |  closed: 200  |  service available: YES
  Test ended — Exit status: No open connections left
  ```
  Demostrando matemáticamente que el servidor **sí cierra las conexiones lentas y protege el servicio legítimo**.

---

## 5. Instrucciones de Ejecución Paso a Paso

### Paso 1: Iniciar el servidor web de DFIT Power
En una terminal principal:
```bash
cd "/home/ronaldo/Documentos/GitHub/DFIT POWER Enigma/DFIT_Enigma"
DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH dotnet run --project Dfit/Dfit.csproj
```
*(Verificar que el servidor indique que está escuchando en `http://localhost:5000` o puerto configurado).*

### Paso 2: Ejecutar la auditoría con `slowhttptest`
En una segunda terminal (o pestaña):
```bash
slowhttptest -H -u http://localhost:5000/ -c 200 -i 30 -r 50 -g -o informe_laboratorio
```

### Paso 3: Visualizar el reporte interactivo
Al finalizar la prueba, se generará el archivo `informe_laboratorio.html`. Puedes abrirlo en cualquier navegador web:
```bash
xdg-open informe_laboratorio.html
```
Verás la gráfica interactiva donde la curva de conexiones cerradas (`closed`) sube activamente y la línea de disponibilidad (`Service available`) se mantiene en alto.
