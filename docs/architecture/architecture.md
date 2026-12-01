# Arquitectura conceptual y ADR iniciales

Estado: decisiones de dirección, no implementación validada. Monolito modular inicialmente; separar contratos, dominio, casos de uso, persistencia, hosts y adaptadores sin microservicios prematuros.

```mermaid
flowchart LR
  D[Desktop WinUI / WinForms] --> L[API local]
  W[WebView2 local] --> L
  H[Adaptadores hardware] --> L
  L --> S[(SQLite local)]
  S --> O[Worker Outbox]
  O <-->|HTTPS push/pull| C[API central]
  C --> A[(Azure SQL)]
  B[Back office React] --> C
  C --> P[PAC / integraciones]
```

MonoCaja usa servicio local en el equipo; MultiCaja usa servicio local único por sucursal, nunca SQLite sobre carpeta de red. Si falla LAN/servidor local, no se promete autonomía de cada caja: contingencia y recuperación por validar. Nube no requerida para cobro local, pero timbrado, pagos electrónicos y consultas remotas dependen de proveedor. APIs locales deben autenticarse y limitar exposición; el desktop no posee autoridad por sí solo.

## ADRs
| ADR | Decisión | Estado / evidencia pendiente |
|---|---|---|
| 001 | .NET 11 / C# 15 como intención; pin estable y fallback .NET 10 LTS si incompatibilidad justificada | I01 valida SDK y paquetes |
| 002 | WinUI 3 shell, WinForms MVP para tareas intensivas, WebView2 React local para experiencias reutilizables; preferir límites de ventana/proceso | I04 spike foco, DPI, teclado, latencia, memoria, accesibilidad y empaquetado |
| 003 | SQLite WAL local (un escritor coordinado), EF Core; Azure SQL central | I05 transacciones, migración, respaldo y restore |
| 004 | Identificadores globales; tenant/sucursal desde I01; ledger de movimientos y Outbox atómico | I05/I29 prueba de fallos y replay |
| 005 | API ASP.NET Core OpenAPI; StandardResult y PagedStandardResult; clientes generados cuando viable | I26 contratos y compatibilidad |
| 006 | Cloud opcional: App Service, Key Vault, Blob, Service Bus según necesidad, Functions, SignalR, OpenTelemetry/App Insights | I25 costo, seguridad y disponibilidad |
| 007 | Auth local segura, OIDC/OAuth central, permisos cacheados acotados y revocación | I06/I26 políticas y tests |
| 008 | MSIX candidato; instalador alternativo si servicios/controladores requieren otra distribución | I04/I48 firma y actualización |
| 009 | IA/MCP consume servicios autorizados; no SQL directo ni escrituras autónomas | I37/I38 threat model |

## Límites de módulos
Domain: reglas puras; Application: casos de uso y permisos; Contracts: DTO/eventos; Persistence.Local/Cloud: EF y mapeo; Infrastructure: adaptadores; Api.Local/Cloud: transporte; Sync.Worker: reconciliación; Hardware/Fiscal: integraciones; Desktop.WinUI y Desktop.WinForms: UI; Web/BackOffice: React TS Vite Fluent UI v9; tests por riesgo. No EF rastreado fuera de persistencia. Mantener dinero/peso decimal, timestamps UTC + zona comercial, histórico de precio/impuesto/costo por línea.

## Sincronización v1 (propuesta)
Outbox y transacción de negocio juntos. Envelope: eventId, tenantId, branchId, deviceId, aggregateId, aggregateVersion, schemaVersion, occurredAtUtc, correlationId, tipo y payload mínimo. Autenticar dispositivo, comprobar pertenencia en servidor (no confiar en payload), validar esquema, deduplicar con restricción persistente y registrar inbox y efecto en una transacción. ACK por evento solo tras commit durable; cursores monotónicos opacos por ámbito, persistir junto al cambio aplicado. Reintento con backoff/jitter, cola de errores visible, no eliminar sin ACK; snapshots consistentes con cursor y recuperación; replays preservan IDs. No depender del reloj del cliente para ordenar. Catálogo/precios/permisos central con versiones; ventas/caja/inventario de origen inmutables; clientes/proveedores con versión y conflicto explícito. Traspaso mediante estados; no sobrescribir balances. Restauro antiguo requiere cuarentena y conciliación antes de reenviar. Monederos/crédito compartido offline: límites locales o bloqueo de operaciones que requieran saldo central; política pendiente. Inventario remoto marca fecha de actualización y no garantiza disponibilidad.

```mermaid
sequenceDiagram
  participant L as Sucursal
  participant C as API central
  L->>L: Commit negocio + Outbox
  L->>C: Push lote
  C->>C: Validar y deduplicar; commit
  C-->>L: ACK por evento
  L->>L: Marcar confirmación durable
  L->>C: Pull desde cursor
  C-->>L: Cambios + cursor
  L->>L: Aplicar cambios y cursor atómicamente
```

API propuesta bajo /api/v1: products (GET/POST), branches (GET), inventory (GET), sales (GET/POST), orders (POST), customers (GET), prices (GET), transfers (POST), sync/push (POST), sync/pull (GET), sync/bootstrap (POST), sync/status (GET), reports/sales (GET), webhooks (POST). Contratos detallados en iteración correspondiente. HTTP status semántico y StandardResult; pagination, versionado, idempotency keys, cuotas y auditoría. No exponer secretos ni PII en logs.

## Riesgos
| Riesgo | Prioridad | Mitigación / gate |
|---|---|---|
| Interoperabilidad UI y recursos | Alta | I04 spike y fallback de ventana separada |
| Pérdida/duplicación de venta | Crítica | I05/I12/I29 fault injection y restore |
| Fraude/offline y revocación | Alta | I06 expiración y autorización crítica |
| Fiscal y pagos inciertos | Crítica | I23/I44 PAC sandbox, conciliación, revisión |
| Hardware heterogéneo | Alta | I10/I46 matriz por modelo y drivers |
| Licencias y datos públicos | Alta | PO verifica modelo y secretos; fixtures sintéticas |
| Recuperación y costo cloud | Alta | I25/I42 pruebas y presupuesto aprobado |

Objetivos RPO/RTO centrales no protegen por sí mismos ventas locales no sincronizadas. Definir copia segura local y prueba de pérdida física antes del piloto.

## ADR-010: distribución local-first de plugins de datos (I12.P5)
ClickOnce objetivo para núcleo WinUI/WinForms no empaquetado; paquetes de datos separados del directorio versionado, fuera de SQLite comercial. Formato .retailplugin JSON: envelope payload/signature base64; firma RSA-PSS SHA-256 sobre bytes exactos, clave pública SPKI de confianza fuera de paquete, mínimo 2048 bits. Schema 1, moduleId allowlisted, version/minimumCoreVersion major.minor.patch, plantillas genéricas sin ejecutables ni precios/existencias; límite 4 MB y 10k entradas. Instalación local atómica por módulo, rechazo downgrade y conflicto misma versión, revalidación al leer. No afirmar defensa ante administrador local que reemplace toda la caché/clave; rotación, revocación, recuperación explícita y distribución HTTPS pendientes. No conectar automáticamente a catálogos comerciales hasta definir fuente única y validación de asociación. Staging x64 ambos procesos self-contained y evidencia SHA256; manifiestos ClickOnce, certificado, hosting y QA físico pendientes. Referencias Microsoft: https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/choose-distribution-path y https://learn.microsoft.com/en-us/visualstudio/deployment/clickonce-security-and-deployment .

### ADR-010 seguimiento: fuente y canal de confianza
P5e usa IIndustryCatalogSource y snapshot por selección autenticada; paquete instalado sustituye catálogo embebido del giro, ausencia cae a embebido, firma inválida no cae silenciosamente. Duplicados compartidos idénticos se unen; discrepancias se rechazan. Asociación histórica sigue en SQLite aunque un paquete retire la plantilla. La fuente de WinUI se fija a la clave provisionada durante la sesión del proceso. Caché %LOCALAPPDATA%/RetailOS/Plugins, no en el directorio versionado; configuración pública publisher-public.spki y publisher-catalog-url.txt junto a binario, suministradas fuera de paquete. No es frontera contra administradores locales ni protege contra sustitución de la instalación sin firma. P5f descarga explícita por módulo a URL HTTPS provisionada, HttpClient sin redirecciones/cookies, timeout 30s y 4MB, validación identidad antes de commit. P5g usa launcher de dotnet-mage para moderno .NET, firma ambos manifiestos con certificado del almacén CurrentUser/My, sin cargar clave privada al repo. No automatizar publicación hasta pruebas de confianza, rotación y Windows limpio.

## ADR-011: MultiCaja por etapas
I13a–d: la instalación tiene un tenant y sucursal y un registro de cajas lógicas en identity.db. Reutilizar BranchScope.DeviceId como identificador de caja para los servicios existentes preserva kárdex/outbox, ventas y turnos históricos; CAJA-01 usa el GUID anterior. LoginAtRegister autentica contraseña y resuelve código en la BD, sesión ligada al GUID; autorización verifica usuario/rol/instalación y caja registrada. No sustituye enrolamiento físico, no autentica equipo remoto, no impedir al operador autorizado seleccionar otra caja antes de abrir sesión. Una sesión por usuario/caja dentro de instancia, no una exclusividad distribuida. Caja abierta mantiene actor propietario, consulta supervisor no permite modificar. Existencias compartidas por sucursal/almacén; SQLite local transaccional, sin montajes de red. I13e/f: servicio local con contratos de aplicación, identidad central, transporte autenticado y pairing/revocación; sin acceso remoto directo a SQLite. No implementar servicio HTTP abierto ni inventar una red segura. QA concurrente y pruebas de caída/replay obligatorias.

## ADR-012: servidor local de sucursal y enrolamiento de terminales
`RetailOS.BranchService` es el único proceso candidato a exponer operaciones MultiCaja por red. Reutiliza servicios de aplicación y adaptadores SQLite; no expone EF ni rutas de archivos. Por defecto `http://127.0.0.1:5187`; un bind no-loopback se rechaza salvo `RETAILOS_BRANCH_ALLOW_LAN=true` y esquema HTTPS. Certificado TLS se configura externamente mediante Kestrel/Windows; repo y artefactos no contienen claves privadas. Sin CORS, cookies ni redirecciones de autenticación.
Terminal y usuario son factores separados: PairingCode → TerminalCredential; posteriormente cada request exige TerminalId/TerminalSecret + Bearer user session. `BranchAccessService` revalida ambos y compara el DeviceId/caja derivado del servidor. Revocar terminal invalida requests aunque el token de usuario continúe vivo. La contraseña de usuario nunca se convierte en secreto de terminal.
identity.db schema v3 agrega TerminalPairings y LocalTerminals con FK a LocalRegisters. Código de pairing aleatorio 80-bit, hash SHA-256, TTL 10 min y un solo uso. Terminal secret 256-bit, hash SHA-256 y comparación constant-time. No se asegura contra administrador local con acceso completo al perfil/DB; ese actor ya controla el host. La siguiente fase debe proteger credencial cliente con DPAPI/Credential Manager, probar certificados y definir Windows Service/firewall.
La API v1 no es API pública de terceros; es contrato LAN interno en evolución. Checkout permanece transaccional en store.db, stock compartido por sucursal y caja derivada de sesión. El servidor self-contained se prepara por script, sin datos, certificados o claves.

### ADR-012 seguimiento: credencial cliente Windows
El cliente de transporte vive en Application y no persiste secretos. WinForms implementa persistencia Windows con `ProtectedData`/DPAPI CurrentUser y entropía específica de RetailOS; archivo escrito por temp+rename. La credencial contiene únicamente URL de origen, TerminalId, RegisterId y secreto de terminal; nunca usuario/contraseña/token de sesión. URL no-loopback exige HTTPS. Datos corruptos o de otro perfil fallan cerrados. Esta protección no resiste a malware ejecutándose bajo el mismo usuario de Windows ni sustituye BitLocker/controles del SO.
El cliente revoca logout en servidor antes de borrar token local; si el servidor es inaccesible puede limpiar solo memoria de forma explícita y deberá expirar/revocar posteriormente. La factory HTTP deshabilita redirects/cookies. No persistir bearer de usuario.

### ADR-012 seguimiento: backend POS común
PosSession ya no depende directamente de CatalogService/PriceBookService: IPosReadBackend abstrae autorización, listas, búsqueda y cotización; IPosCheckoutBackend abstrae el commit exacto. Los constructores locales históricos se conservan mediante LocalPosReadBackend/LocalPosCheckoutBackend. BranchPosBackend usa BranchServiceClient y mapea 401 a estados Denied. Session/check se cachea 15 s solo para evitar round-trips redundantes; cada endpoint de negocio revalida terminal+usuario en servidor, por lo que la caché no otorga autoridad. Si un checkout HTTP lanza una excepción, PosSession mantiene pendingCheckout y exige exactamente el mismo efectivo para reutilizar el mismo SaleId.
El catálogo HTTP usa BranchProductDto explícito, no serializa CatalogProduct directamente; reconstruye dominio validado en cliente. Esto evita acoplar constructores internos al wire contract.

## ADR-013: conciliación exacta de recibos I13f
El commit de venta usa CheckoutCommand.SaleId como clave idempotente; un reintento con el mismo comando no descuenta nuevamente inventario. Para resultado incierto, la consulta `GET /api/v1/receipts/{saleId:guid}` autentica terminal + bearer y deriva tenant/branch/device/actor exclusivamente de la sesión del host. `CheckoutService.FindReceiptAsync` exige permiso Checkout; `LocalCheckout.FindReceiptAsync` filtra por los cinco identificadores y lee TrainingSales.ReceiptJson directamente, independientemente de SaleEvents y de si el turno está cerrado. Sin escritura y sin uso de una carpeta SQLite compartida. El cliente trata HTTP 404 como ausencia en el scope, 401 como rechazo de identidad y error de red como desconocido. `ReceiptHistoryDialog` admite consultar GUID completo y `PosPanel` muestra el ID cuando falla el transporte. Hay journal de referencia `PendingSaleReference` cifrada mediante DPAPI CurrentUser, escrita atómicamente antes del envío, una entrada por SaleId y contexto endpoint/terminal/register/usuario. No guarda contraseña, bearer, carrito ni importe. Una excepción de transporte deja el folio; un resultado definitivo lo elimina, 401/conflicto lo conserva. El mismo SaleId en reintento posterior debe aceptarse aunque cambie el timestamp; se conserva fecha original. La consulta confirmada elimina la referencia solo del mismo contexto. No persiste el comando completo: tras reinicio la recuperación es de comprobante, no reejecución automática. Si falla la escritura, no enviar venta. No es prueba de exactly-once a través de dispositivos diferentes, solo garantía idempotente en contexto servidor/actor/terminal.

## ADR-014: compras multilínea y cuentas por pagar netas locales
I14a agrega RequestHash y datos de cancelación nullable a PurchaseOrders mediante migración 20261130080000; snapshot histórico inmutable. OrderId opcional; hash canónico de proveedor y partidas ordenadas por ProductId (versión, cantidad y costo con cultura invariante), ámbito tenant/branch y actor. Cancelación y recepción comparten transacciones SQLite; no cancelar recepción parcial. I14c consulta PurchaseReceipts y sus líneas mediante relación con costo/unit original de PurchaseOrderLines; redondeo neto al centavo al sumar el recibo. I14d migración 20261130081000 SupplierPayables/SupplierPayments, FK compuestas y restricciones únicas por recibo, referencia factura/proveedor/tenant y referencia abono/cuenta. Los importes son decimales, calculados en memoria cuando SQLite no soporta agregación decimal. Abonos append-only, saldo derivado de pagos, verificación y escritura en una transacción; no crear movimiento de caja ni stock ni ordenar transferencia. Cuentas de entrenamiento, no contabilidad general. I14e WinUI reutiliza servicios autorizados, sin EF directo; mantiene comandos pendientes en memoria, no diario durable de compras. QA de UI, migraciones y concurrencia requerido; si falla una operación consulta recepción/cuenta antes de repetir. No compartir DB por red.

I14f lectura de costos cruza PurchaseReceiptLines, PurchaseReceipts, PurchaseOrderLines, PurchaseOrders y Suppliers por claves de tenant/sucursal; conserva cantidades, factor y versión congelados, sin mutar catálogo ni precios. Ordenamiento en memoria por fecha de registro (optimizar para volúmenes superiores); UI muestra 100, API máximo 500. La unidad histórica de almacén no debe compararse automáticamente si cambió la versión/unidad del producto.

## ADR-015: cotizaciones y reabastecimiento local
SupplierOffers se agrega en migración 20261130082000, FK a productos y proveedores del tenant, PK tenant/branch/id, unicidad de referencia por producto/proveedor/sucursal, congelación de versión/unidad/factor y auditoría. Migración posterior 20261130083000 agrega motivo/actor/fecha de retirada; no modificar migraciones previas. Servicio autoriza ManagePurchasing y deriva scope, SQLite transaccional; lectura de ofertas separada de ventas/stock/deuda. Compare obtiene cotizaciones vigentes no retiradas de versión actual, filtra mínimos en memoria, elige mejor por costo y plazo; no usa historia vencida como precio comercial. List máximo 500 tras ordenar en memoria; consulta comparativa puede crecer con ofertas; indexar/optimizar antes de volumen alto. Replenishment.Suggest encapsula redondeo; snapshot SQLite lectura consistente de producto, almacén principal, saldo y OC pendientes; incompatibilidad bloquea compra sugerida. WinUI usa servicios y comprueba oferta elegible nuevamente al preparar campos. No garantiza vigencia posterior al prellenado; revisión humana de OC final, sin enlace obligatorio oferta→OC. Sin persistencia de umbrales ni ofertas independientes de SKU, sin compras automáticas. Retirada actual es irreversible y excluye de comparación histórica; auditoría preservada.

## ADR-016: requisición local y solicitud de cotización manual
Migración 20261130084000 ProductSuppliers (PK tenant/branch/product/supplier, FK tenant a producto y proveedor) y ProcurementRequests (PK tenant/branch/id, FK tenant producto). Vínculo independiente inmutable con código externo opcional; no duplicar por reintento. Solicitud congela producto/version/unidad/factor y destinatarios en JSON tipado de hasta 50 elementos, validado en misma transacción contra vínculos y proveedores activos; snapshot de nombres/códigos histórico, sin identidad de competidores en texto externo. JSON no reemplaza relación de cotizaciones: migración 20261130085000 RequestOffers PK tenant/branch/offer, FK compuestas a oferta y solicitud, unicidad una solicitud por oferta, actor/fecha. No cambiar migraciones previas. Actor autenticado por ManagePurchasing; no permiso distinto para aprobación. Estado monotónico Draft→Released→Closed o Cancelled desde Draft/Released, auditoría separada de liberación y finalización. Revalidar versión/actividad al liberar. La copia al portapapeles WinUI no es despacho: vence según fecha local; fecha límite informativa para consultas/registro de respuesta tardía. CompareReplies verifica solicitud liberada, producto actual, solo respuestas explícitas y criterios vigencia/mínimo/retiro; lectura orientativa, sin garantía de elegibilidad futura ni escritura de OC. ListReplies conserva ofertas vencidas/retiradas y consulta después de cierre, datos de asociación. UI no EF directo. No guardar destinatarios reales en repo. No existe adjudicación, enlace a OC, modificación de vínculos o RFQ multilínea. Pendientes de UI en memoria; consulta historial antes de reintentar tras caída. 

## ADR-017: devolución física separada de nota de crédito
Migración 20261130090000 SupplierReturns PK tenant/branch/id, FK compuesta a línea de recepción y StockLedger, movimiento único; conservar receipt y OC originales. StockMovementKind.PurchaseReturn=7 aditivo, requiere referencia/motivo y delta negativo. Servicio exige ManagePurchasing y RecordInventory misma identidad. LocalSupplierReturns verifica tenant/branch, replay mismo actor/ID/payload, versión de catálogo exacta y unidades congeladas, piezas base enteras, máximo acumulado por línea y stock disponible. Saldo, ledger/outbox y retorno en una transacción SQLite, no ajustes genéricos. Neto por diferencia entre redondeos de valor acumulado de todas las partidas devueltas de un recibo; suma de retornos no supera neto original. Sin cambio de deuda automático. I16 deberá incorporar identificación de lote (stock fungible ahora).
Migración 20261130091000 SupplierCredits PK tenant/branch/id, FK a payable y return, unicidad por return y referencia proveedor/tenant. Append-only, validación misma recepción y neto exacto, fecha >= emisión factura, saldo no negativo; pagos usan mismo límite incluyendo créditos. Crédito no genera movimiento de inventario/caja ni transferencia; devuelve saldo derivado sin cambiar original. Si se supera saldo, requiere proceso de saldo a favor/reembolso posterior, no truncar nota ni simular pago. UI usa servicios autorizados, confirma hecho externo, guarda comando pendiente en memoria para retry; no diario durable de compra. Sin CFDI, impuestos, lotes, devolución multilínea, crédito parcial o multi-recibo.

## ADR-018: asignación exclusiva de recepción a factura neta
SupplierPayableReceipts (20261201090000) PK tenant/branch/receipt, FK compuestas a recibo y cuenta, índice por payable, backfill del ancla histórica. Se conserva ReceiptId/OrderId como ancla, ReceiptIds expone todos. Una transacción valida 1–50 recibos completos del mismo proveedor y scope, suma de netos redondeados por recibo, referencia única, actor y conjunto de folios para replay. Cuenta y asignaciones atómicas, créditos verifican pertenencia, saldo derivado. No cambiar migraciones anteriores; guardia de downgrade si hay multi-recepción; restaurar backup verificado. WinUI selección de recibos de misma OC, motor admite varias OC; no pagos, particiones, discrepancias ni CFDI.
