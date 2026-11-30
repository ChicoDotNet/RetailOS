# RetailOS Branch Service — operación de prueba

## Estado
Candidato I13e/f para pruebas sintéticas. No es release de producción, no configura automáticamente certificado, firewall, Windows Service, DNS ni clientes POS remotos.

## Arranque seguro
Loopback de desarrollo:
```powershell
$env:RETAILOS_BRANCH_BIND = 'http://127.0.0.1:5187'
dotnet run --project src/RetailOS.BranchService -c Release
```
Usa `%LOCALAPPDATA%\RetailOS\Data` salvo `RETAILOS_DATA_ROOT`. No apuntar varias máquinas a una carpeta SQLite compartida.

LAN requiere explícitamente HTTPS:
```powershell
$env:RETAILOS_BRANCH_ALLOW_LAN = 'true'
$env:RETAILOS_BRANCH_BIND = 'https://0.0.0.0:7443'
# Configura el certificado Kestrel por un canal de administración autorizado.
dotnet run --project src/RetailOS.BranchService -c Release
```
El proceso debe fallar si se intenta HTTP fuera de loopback. No usar `0.0.0.0` sin certificado confiable y reglas de firewall limitadas a la LAN prevista.

## Enrolamiento
1. En el host, propietario crea la caja en WinUI.
2. Propietario genera código temporal en Configuración > Terminales MultiCaja. TTL 10 min y un uso.
3. Terminal remota envía el código a `POST /api/v1/pair/redeem`; recibe TerminalId/Secret una sola vez.
4. WinForms candidato protege el secreto con DPAPI CurrentUser en el perfil Windows; todavía falta que el POS de venta utilice ese cliente remoto.
5. Login manda credencial de terminal en headers y usuario/contraseña en body. El token de usuario queda ligado a la caja del terminal.
6. Propietario puede revocar la terminal; requests posteriores fallan aun con token de usuario anterior.

Headers de terminal:
```text
X-RetailOS-Terminal-Id: <guid>
X-RetailOS-Terminal-Secret: <64 hex>
Authorization: Bearer <user-session-token>
```
No registrar, copiar a tickets ni enviar estos valores a soporte.

## Endpoints v1 candidatos
- `GET /health`: sin identidad comercial.
- `POST /api/v1/pair/redeem`: pairing, rate limited.
- `POST /api/v1/session/login`: terminal + usuario, rate limited.
- `GET /api/v1/session/check`: valida terminal + sesión sin traer datos comerciales.
- `POST /api/v1/session/logout`: revoca la sesión de usuario actual en el servidor.
- `GET /api/v1/catalog/search`
- `GET /api/v1/prices/lists`
- `GET /api/v1/prices/quote`
- `GET/POST /api/v1/shifts/*`
- `POST /api/v1/checkout`
- `GET /api/v1/receipts/pending`
- `GET /api/v1/receipts/{saleId:guid}`: reconciliación de un folio confirmado, filtrada por usuario y caja

Los endpoints de negocio requieren terminal y token de usuario coincidentes. Las respuestas y contratos siguen siendo de entrenamiento.

## Build y pruebas
```powershell
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-branch-service.ps1
pwsh -File scripts/stage-branch-service.ps1 -Version 0.1.0.0
```
El staging produce un servidor win-x64 self-contained e inventario SHA-256; rechaza DB y material de claves. No instala servicio ni abre puertos.

## QA LAN pendiente
Dos equipos Windows en la misma LAN, certificado confiable por ambos, firewall acotado, pairing y revocación, dos usuarios/cajas, ventas concurrentes sintéticas, corte independiente, caída antes/durante/después de checkout, reinicio servidor, expiración/relogin, backup consistente y operación sin Internet. Registrar SHA, versión Windows, red y resultados. No realizar ventas reales.

## Vinculación desde WinForms candidato
Abre Herramientas de escritorio > Sucursal · Conexión, indica la URL del Branch Service y el código temporal. Para otra computadora de la LAN la URL debe ser HTTPS y el certificado debe ser confiable para Windows. El vínculo se cifra para el usuario actual. “Olvidar vínculo local” no revoca la terminal en servidor; revócala también desde Configuración del host.

## POS remoto candidato
Después de vincular la terminal en Sucursal · Conexión, abre Punto de venta · Demo y selecciona Modo = Sucursal. La caja no se selecciona manualmente: proviene de la terminal enrolada. El POS autentica usuario/contraseña contra el Branch Service, consulta listas/catálogo/precios, administra su turno y registra cobros por HTTP. El carrito y carritos suspendidos permanecen en memoria del cliente; un cierre del cliente los descarta como en modo local. Historial remoto es consulta; devoluciones remotas aún no están habilitadas.
Ante una respuesta de cobro desconocida no cambies el efectivo ni reconstruyas el carrito: RetailOS conserva el mismo SaleId para reintento idempotente. Ante pérdida prolongada de servicio el POS exige relogin; no hay cola de ventas offline remotas en I13.
