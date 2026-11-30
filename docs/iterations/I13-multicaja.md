# I13 — MultiCaja y servicio local
## Baseline
11/48 principales recorridas; I12 permanece abierta por P5f/g, catálogo y aceptación piloto. I13 inicia en paralelo según PO. PR #33 final 341292d CI 46365284950/46365278227 success; integrado dev 7224958. CI de dev 46365918771 en curso al redactar.
## Criterios
| Corte | Resultado | Estado |
|---|---|---|
| I13a | Registro persistente de cajas, permisos y migración v1→v2 | Código + pruebas |
| I13b | Sesiones vinculadas a caja y UI de administración/selección | Código + pruebas |
| I13c | Turnos y recibos aislados, inventario común, reintentos | Código + pruebas |
| I13d | Consulta de turnos abiertos por sucursal con ViewReports | Código + pruebas |
| I13e | Servicio local autenticado, clientes sin acceso SQLite directo | Pendiente |
| I13f | Enrolamiento físico, concurrencia, recuperación, QA LAN | Pendiente |

Cajas lógicas en una misma instalación Windows, no varias computadoras conectadas aún. No usar carpeta compartida/red para SQLite. identity.db v2 migra transaccionalmente desde v1, preserva GUID del DeviceId como CAJA-01 y usuarios; nuevas instalaciones también registran CAJA-01. Código normalizado ASCII 3–64, nombre 1–100, alta ConfigureBranch con auditoría. Login normal usa caja original; POS LoginAtRegister autentica y resuelve código registrado; no toma GUID de la vista. Autoriza usuario/rol vigentes y caja registrada; sesiones del mismo usuario distintas cajas no se revocan mutuamente en la instancia. No exclusividad distribuida de sesión ni enrolamiento físico. No desactivación/transferencia de caja o turno ajeno todavía. La cuenta propietaria puede registrar cajas; cajero no.
Caja utiliza scope existente y conserva turnos, ventas, devoluciones y movimientos; inventario y listas compartidos por sucursal. Un solo turno abierto por caja, actor propietario del turno; no se modifica esa política. Prueba de dos ventas secuenciales, rechazo de replay de otra caja e inventario insuficiente, no es prueba concurrente. Consulta de propietario/encargado con ViewReports de turnos abiertos, esperado por caja y total, sin cierre remoto; cajero denegado. Consulta manual, no BI fiscal ni dinero efectivo contado.
## QA físico pendiente
1. Respaldar identity.db y store.db antes de actualizar; usar solo datos sintéticos. Probar migración preservando usuario, CAJA-01, turno anterior e inventario.
2. Configuración WinUI como propietario: registrar CAJA-02 y revisar listado. Intentar duplicado; comprobar rechazo. Cajero no debe tener alta ni consulta consolidada.
3. Abrir herramientas WinForms y entrar CAJA-01 y CAJA-02 en procesos independientes de la misma instalación (si launcher restringe instancias, ejecutar segundo proceso de herramientas directamente para prueba); iniciar turnos con fondos diferentes.
4. Registrar ventas de entrenamiento de un producto común; verificar saldo común, esperado separado y comprobantes por caja. Intentar venta sin stock y reintento. Consultar cajas abiertas desde WinUI con propietario/encargado.
5. Cerrar una caja, confirmar que la otra sigue abierta. Reiniciar, recuperar identidad/turnos. Ejecutar verify.ps1. QA concurrente, servicio, hardware físico y red quedan pendientes.
## Evidencia
- Rama inicial features/i13-multicaja desde dev 06c4ba4 mientras PR #33 ejecutaba CI. 07d27a2 pruebas (46365717493 failure; causa no inspeccionada), efc3eeb implementación, 5aefbe4 UI/test de venta. Tras integrar #33 se reprodujeron cambios en nueva rama features/i13-multicaja-integration desde 7224958, sin force-push; preserva ambas áreas XAML.
- 57ceb78 replay; 4202ed5 migración, vista consolidada y pruebas. CI candidato 46365978791/46366073773 en curso al redactar. Cuatro nuevas pruebas de integración (más aserciones de consulta), métodos explícitos con XML; gate no desactivado.
- No QA físico ni promoción main. AGENTS/delivery revisados; habilidad ASBN canónica consultada en turnos anteriores, no revalidada íntegramente aquí.
## SCRUMban y balance
Inicio 11/48 principales, I12 abierta, P5 5/7 validados, I13 sin código específico. Cierre 11/48, 37 por cerrar (I12/I13 abiertas y 35 posteriores). I13 cuatro de seis criterios implementados en código, CI pendiente; 0 principales cerradas. P5 sigue 5/7; PR #33 integrado. Siguiente: verificar CI, servicio local y enrolamiento, pruebas concurrentes; P5f/g, catálogo GTIN y aceptación I12 paralelos. Bloqueos: certificado/hosting/confianza y QA Windows/LAN; no iniciar ventas reales.

## Evidencia de cierre del turno
PR [#34](https://github.com/ChicoDotNet/RetailOS/pull/34) abierto. Rama inicial: registro/sesión efc3eeb CI 46365784501 success; UI y venta secuencial de dos cajas 5aefbe4 CI 46365878713 success. I13b/c con evidencia CI en rama inicial; I13a registro validado pero replay de migración v1 pendiente de CI, I13d consulta pendiente de CI. 4/6 implementados, 2/6 criterios completos con CI observado en rama inicial (no aceptación); regresión combinada y HEAD final pendientes. No integrar rama inicial; continuar exclusivamente desde PR #34. No servicio LAN ni venta real.

## I13e/f — avance servidor de sucursal
PR #34 final 7567abd CI 46366334949/46366328737 success; integrado dev b30bb59. I13a–d quedan validados por CI integrado a feature; aceptación física pendiente.
Rama siguiente `features/i13-branch-service`: identity schema v3 y terminal enrollment, BranchAccessService, API ASP.NET Core mínima, administración WinUI, smoke de proceso, staging self-contained y prueba concurrente de stock. Tests iniciales se escribieron antes de implementación; fallos históricos 38ca2d2/50125ef/7012641 se atribuyen respectivamente a RED/replay sintético y API de rate limiter; correcciones a437e55 y 5763bf6. CI de HEAD pendiente al redactar.
I13e se considera implementado en código cuando compila/regresa: servidor local con endpoints de catálogo/precio/caja/cobro y doble identidad. I13f permanece parcial: enrolamiento/revocación servidor y prueba concurrente en código, pero falta cliente remoto protegido, LAN real, reconexión y caída/recovery. No cerrar I13 principal hasta esos criterios y QA.

## I13f — cliente remoto candidato
`BranchServiceClient` implementa endpoint seguro (HTTPS remoto, HTTP solo loopback), pairing, login/logout servidor, catálogo, listas, cotización, turnos, checkout y recibos. No sigue redirecciones ni usa cookies en su factory de producción; terminal y token de usuario viajan separados. Pruebas con handler sintético verifican headers y revocación de sesión.
WinForms agrega `Sucursal · Conexión`: pairing contra el servidor y persistencia de TerminalId/Secret con DPAPI CurrentUser en `%LOCALAPPDATA%\RetailOS\Terminal\branch-credential.bin`. El archivo no guarda contraseña de usuario; secreto de 256 bits permanece cifrado para el perfil de Windows. Test Windows comprueba round-trip, ausencia de secreto en bytes y fallo cerrado ante corrupción. Borrar vínculo local no revoca servidor: la UI advierte revocar también en host.
El POS de venta todavía usa servicios SQLite locales; la capa HTTP tipada está lista, pero falta refactor de `PosSession`/UI para seleccionar backend remoto sin duplicar reglas. Por ello I13f no está completo. Próximo corte debe introducir un backend de POS común y usar BranchServiceClient; evitar copiar lógica de carrito.

## I13f — POS remoto sobre backend común
Se añadieron IPosReadBackend/IPosCheckoutBackend y adaptadores local/Branch. PosSession conserva constructor y tests locales pero puede operar con BranchPosBackend. WinForms agrega selector Local/Sucursal; remoto carga credencial DPAPI, hace login HTTP, usa los mismos controles de búsqueda/carrito/descuento, turno y checkout, y consulta recibos sin devoluciones. CashShiftDialog y ReceiptHistoryDialog usan adaptadores local/remoto sin duplicar UX. RemotePosSessionTests cubre catálogo/precio/cobro y pérdida de autorización; UncertainRemoteCheckoutRetriesExactCommand cubre reintento con mismo SaleId. BranchProductDto separa contrato JSON del modelo de dominio.
El smoke de proceso ahora se alimenta mediante RetailOS.Tools.BranchSeed y verifica pairing/login/catalog/price/open shift/checkout/replay/receipt/cash expected/logout en Kestrel real con SQLite temporal. No usa bypass de autenticación ni test endpoint en servidor.

## I13f — Conciliación determinista de comprobantes
Candidato rama `features/i13-checkout-reconciliation` desde dev 2d0e76a (PR #35 integrado; CI dev 46370765025 success). Nuevo contrato FindReceiptAsync por ID en aplicación/persistencia, ruta HTTP autorizada y cliente tipado, consulta manual desde WinForms y folio visible ante timeout de cobro. Pruebas sintéticas: mismo actor/caja tras reiniciar LocalStore e iniciar sesión otra vez; deny para otra caja/usuario, 404 para desconocido; lectura tras cerrar turno; cliente HTTP con headers y 401; smoke de proceso de consulta. La búsqueda no muta caja ni inventario. No es almacenamiento duradero del comando pendiente, ni prueba física de caída: el operador debe conservar GUID completo. El CI del candidato todavía debe confirmarse; no elevar I13 a recorrida sin QA LAN, seguridad TLS y aceptación.
Siguiente: comprobar CI de rama, corregir fallos y squash a dev según gates; pruebas de caída antes/durante/después de commit en dos PCs Windows, expiración/relogin, certificado HTTPS confiable y recuperación de servidor. I12 P5f/g ClickOnce y catálogo pendientes en paralelo.

### I13f — Journal local de folios inciertos
`WindowsPendingSaleStore` escribe un archivo cifrado DPAPI CurrentUser por SaleId en `%LOCALAPPDATA%/RetailOS/Terminal/Pending` antes de un POST de cobro remoto. `JournaledBranchCheckoutBackend` conserva la referencia ante excepción de red/401/conflicto y la borra tras éxito/resultado definitivo. Al reiniciar e iniciar sesión en la misma terminal/usuario, el POS informa pendientes; el historial precarga el último folio y al consultar una venta confirmada lo elimina. Un retry tardío del mismo SaleId con diferente timestamp es idempotente y no cambia la referencia original. Pruebas de lectura/cifrado/corrupción/alcance, escritura antes de POST y resultado incierto. Se evita guardar artículos, contraseña, tokens y efectivo. La recuperación tras crash se limita a la consulta de folio, no a restaurar ni retransmitir el carrito original. CI del HEAD/QA real pendientes.

## Evidencia adicional — PR #36
- [PR #36](https://github.com/ChicoDotNet/RetailOS/pull/36), base dev 2d0e76a. Implementa reconciliación exacta más diario DPAPI de referencias de cobro.
- Corte cd39864c CI 46372012447 success; UI, endpoint, runbook en 2ed3c91 CI 46372212250 / 46372234173 success. Los cortes posteriores con journal fallaron inicialmente en prueba LocalCheckoutTests.cs por usar `PendingEvent.MovementId` (propiedad inexistente); corregido a `EventId` en f34ad1c. No interpretar como resultado final hasta consultar los checks del SHA nuevo.
- Los tests adicionales de persistencia de referencia cifrada, reintento diferido y write-ahead tienen XML. No hay cola offline de comandos; solo referencia de folio.
- Comparativo de este turno: 11/48 principales al inicio y cierre (0 cierres); **+2 subincrementos I13f** (búsqueda exacta y journal DPAPI), CI de cierre del journal aún pendiente de observar. I13 no está aceptada: faltan LAN real, dos PC, HTTPS firmado, caída/reinicio y pruebas físicas. P5 5/7, I12 abierta.

## Cierre de CI posterior PR #36
SHA 00a58e48 CI 46372993414 y 46372986788 success; squash a dev 8ace38c3decfaa099fdaeb33e909afefdc80b740, ejecución de rama de esa base 46375311701 success. Journal y conciliación integrados. I13 sigue abierta por prueba física LAN, no aceptación; I14 se desarrolla en paralelo. 
