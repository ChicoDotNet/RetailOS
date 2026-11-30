# I14 — Compras avanzadas y cuentas por pagar (candidato)
## Baseline
11/48 principales recorridas, I12/I13 abiertas, 37 pendientes de cierre. PR #36 I13f final 00a58e48 CI 46372993414/46372986788 success; squash dev 8ace38c3decfaa099fdaeb33e909afefdc80b740. Rama features/i14-purchase-orders desde esa base. I11 ya tenía proveedores, OC con API multilínea, recepción parcial/total y ledger/outbox atómico; UI restringida a una línea.
## Cortes del turno
| Corte | Resultado | Evidencia al redactar |
|---|---|---|
| I14a | OrderId opcional idempotente, cancelación sin recepción y auditoría | 0c3bbc35 CI 46375540424 success |
| I14b | UI 200 partidas, total neto, recepción por partida/completa y reintento | a44773cd; CS0029 por lambda `_` corregido en 867529cd; CI nuevo pendiente |
| I14c | Historial de recepción por orden, cantidad unidad compra/stock, costo congelado y total neto | feb873a6; CI conjunto pendiente |
| I14d | Conciliación exacta de una recepción por cuenta; vencimiento y pagos externos idempotentes | be2da0cb; CI conjunto pendiente |
| I14e | WinUI historial, saldo total/vencido, factura y abonos externos | f3ebc6e7; CI conjunto pendiente |
Hardening 9a01775b: referencia de pago única por cuenta, importes sin overflow. Pruebas c20c3de5 multilínea y atomicidad, 505c605f downgrade/upgrade sintético a esquema anterior conservando datos. Cinco métodos de prueba nuevos (cancelación/replay, historial, cuentas/pagos, atomicidad multilínea, migración); XML obligatorio. Tests-only RED históricos, no afirmar causa sin logs. CI de cortes a447/feb/be2 falló por CS0029 en WinUI (logs 46375698355, 46375905196, 46376183256); corrección 867529cd pendiente. No se deshabilitan gates.
## Reglas
Orden = intención de compra, recepción = mercancía recibida, cuenta = conciliación manual explícita, abono = registro de pago externo ya realizado. No crear deuda al ordenar/recibir. Una cuenta de entrenamiento por recibo exacto neto MXN, sin CFDI, IVA, ajustes, anticipos, consolidación de facturas, devoluciones, descuentos factura ni contabilidad. Abono positivo en centavos con fecha >= emisión, referencia única por cuenta (normalizada), saldo no negativo, no tocar caja/inventario. Propietario/encargado autorizados por ManagePurchasing; cajero denegado; scopes de sesión. Migraciones aditivas, respaldo previo obligatorio. Pending drafts en memoria no sobreviven proceso; ante incertidumbre consultar historial y no registrar dos veces.
## QA físico (datos sintéticos)
1. Respaldar identity.db/store.db. Actualizar y comprobar orden/recepción previa sin perder stock.
2. Propietario: en Compras e inventario registrar proveedor, agregar 2 SKU activos en unidades de compra con costos distintos. Ver total neto y crear orden. Comprobar que no cambia stock hasta recepción.
3. Recibir una parte de una partida; consultar saldo e historial. Recibir todas las pendientes solo tras comprobar mercancía. Verificar unidades y kárdex; repetir mismo comando en prueba automatizada sin duplicación. Intentar cancelar una orden parcial (rechazo), otra sin recepción (motivo conservado).
4. Consultar recepciones de la orden, seleccionar una, capturar referencia y fechas AAAA-MM-DD, neto exacto; intentar diferencia/duplicado. Registrar cuenta. No usar documentos reales. 
5. Registrar abono externo sintético, consultar pagado/saldo/vencido, intentar referencia duplicada y abono superior a saldo. Confirmar que caja e inventario no se alteran. Probar cajero denegado y persistencia tras reinicio.
6. Revisar casos de pérdida de sesión, operación incierta y concurrencia; no utilizar para pagos reales ni fiscal.
## Siguiente
Revisar CI final y logs, corregir y squash a dev. Completar RF pendientes: proveedores por producto, comparativa y costos, devolución a proveedor con compensación y control de cuenta, múltiples recepciones por factura, discrepancias/impuestos/CFDI (revisión fiscal), sugerencias/gastos y evaluación. Después I15 valuación/kárdex, I16 lotes/caducidad/FEFO. I12/13 QA paralelos. 
## Balance
Inicio 11/48 recorridas, dos abiertas. Cierre 11/48, tres abiertas I12/13/14, 34 posteriores, 37 por cerrar. Cinco nuevos cortes I14 con código, solo I14a observado en CI al redactar. No contar como esfuerzo ni aceptación.

## I14f — costos históricos por proveedor
bc91477d incorpora consulta autorizada por producto, tenant y sucursal de recepciones reales, proveedor, versión, factor y costo histórico por unidad de compra/almacén. No incluye órdenes pendientes ni sugiere compra automáticamente. Resultados hasta 500, UI 100; ordenamiento en memoria de las observaciones del producto (optimización de consultas para volumen futuro). Prueba de dos proveedores, exclusión de OC no recibida, límite y denegación a cajero. CI pendiente.
## Evidencia de cierre actualizada
PR #37 abierto. 867529cd (46376237104), f3ebc6e7 (46376417517), c20c3de5 (46376481364): success. I14a–e validados en cortes previos, no QA físico ni HEAD final. I14f implementado; hardening y prueba de migración pendientes de confirmar. Delta +6 cortes implementados, 5 con CI observado; 6 tests nuevos. 11/48 principales sin cambio; 3 abiertas, 34 posteriores.

## Cierre CI PR #37
HEAD a2e369c CI 46377210718 y 46377202020 success, migración 505c605f success, squash dev 9874d7c3db7afc6972ddb44af5c7cc1bd86cca00 CI 46377989820 success. I14a–f integrados; QA físico pendiente. Continuación: [I14g–j](I14-supplier-sourcing.md).
