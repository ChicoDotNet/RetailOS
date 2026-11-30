# I14 — Compras avanzadas y cuentas por pagar

## Baseline y medición
Base original de la rama: dev b30bb59; durante el turno I13 PR #35 se integró a dev 2d0e76a. La rama I14 no debe promoverse sin revisar/reconciliar con ese dev actualizado. Métrica principal: 11/48 iteraciones aceptadas/recorridas según regla vigente; I12/I13 conservan QA física pendiente, I14 abierta. Frontera de desarrollo ya llegó a I14.

## Descomposición I14
| Corte | Resultado | Estado |
|---|---|---|
| I14a | Múltiples proveedores por producto, condiciones, preferido e historial de costo | Backend + WinUI, CI verde |
| I14b | Facturas por pagar, vencimiento, pagos idempotentes y conciliación | Backend + WinUI, CI verde en corte 7f01264 |
| I14c | Devolución a proveedor contra recepción + kárdex | Backend/migración CI verde; UI asistida en validación |
| I14d | Requisiciones, RFQ y comparativo de cotizaciones | Pendiente |
| I14e | Recurrentes, sugerencias, evaluación proveedor y costos adicionales | Pendiente |
| I14f | Importación fiscal/CFDI y notas de crédito según alcance vigente | Pendiente |

Las seis partes son desglose de I14, no seis iteraciones principales.

## I14a — proveedor/producto
SupplierProductTerms: costo por unidad de compra, cantidad mínima, lead time 0–365, SKU proveedor, activo, preferido y versión. Un preferido activo por producto. Un cambio de preferencia despromueve y versiona al anterior, registra historial y luego promueve al nuevo; todo bajo una transacción. UI permite buscar producto, mantener alternativas y “Usar proveedor preferido” en orden, precargando proveedor/costo/mínimo. No actualiza órdenes ni precios existentes.

Pruebas: permisos, tenant, versión de producto, expected version, preferido único y secuencia de historial. Corte f36fdc8 success; 7f01264 success incluye correcciones posteriores.

## I14b — cuentas por pagar
SupplierInvoice: ID, proveedor, referencia, emisión, vencimiento, total/pagado/estado, orden opcional y versión. Referencia única normalizada por proveedor/sucursal; replay exacto por InvoiceId es idempotente. SupplierPayment: PaymentId idempotente; cambiar payload produce Conflict; no sobrepago. Estado Open→PartiallyPaid→Paid.
Reconcile reporta OrderNet, ReceivedNet, InvoiceTotal, InvoiceVsReceivedVariance y UnreceivedOrderNet. Valores netos de entrenamiento; no calcular IVA, retenciones o CFDI. UI registra factura, lista saldos, pago y conciliación. Backend/migración incluidos en 7f01264 verde.

## I14c — devoluciones
InventoryMovementKind.SupplierReturn es negativo y exige referencia/motivo. ReturnId se reutiliza como MovementId idempotente. La recepción debe pertenecer a una orden del proveedor y contener el producto. Suma de devoluciones no supera StockQuantity recibida y stock corriente no puede ser negativo. Se registra SupplierReturns + kárdex/movimiento/outbox en la misma transacción.
ListReceiptsAsync expone recepciones reales por orden, producto, versión actual, PurchaseQuantity y StockQuantity para una UI sin GUID manuales. UI candidata selecciona orden→recepción→producto→cantidad/motivo e historial.
7f01264 success valida backend I14c tras precedencia InsufficientStock; e81b83f success valida consulta de recepciones. UI bd45a1d en CI al redactar.

## QA manual pendiente
1. Datos sintéticos y backup. Crear producto con unidad compra caja=12 y dos proveedores. Guardar A preferido, luego B preferido; verificar una estrella y costo histórico.
2. Usar proveedor preferido para una orden; confirmar costo/mínimo precargados sin modificar manualmente otras órdenes.
3. Recibir parcialmente. Registrar factura ligada: total igual y distinto al recibido; revisar variación sin corrección automática. Pagar parcial y luego saldo. Repetir mismo PaymentId no duplica; importe distinto debe Conflict.
4. Seleccionar orden/recepción, devolver una parte. Ver stock/kárdex SupplierReturn; repetir ReturnId no duplica; exceder stock/recepción debe rechazarse.
5. Reiniciar y comprobar migraciones, listas e historial. Ejecutar verify.ps1. No usar CFDI reales ni pagos reales.

## Deuda/siguientes cortes
I14d requisiciones/RFQ/comparativo; I14e recurrencia/sugerencias/evaluación/landed cost; I14f fiscal según normativa y PAC/CFDI. Reconciliar la rama con dev 2d0e76a antes de PR final. Luego I15 valuación/kárdex (PEPS/promedio), sin adelantar costeo en I14.
