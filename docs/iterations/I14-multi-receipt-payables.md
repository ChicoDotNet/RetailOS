# I14n — Conciliación multi-recepción (candidato)
## Baseline
PR #40 final f2b01fbc294680d6816077d413d2da32b12def7c CI 46388327046 success; squash dev c57b4e88b0c2467cc923ad5793b9e7dbeacf15ab. 17 cortes I14a–m integrados; 11/48 principales, I12–I14 abiertas, 34 posteriores.
## Cortes del turno
- I14n.1: contrato y persistencia de 1–50 recepciones completas del mismo proveedor, tenant y sucursal. Migración aditiva 20261201090000; tabla SupplierPayableReceipts PK tenant/branch/receipt, FK a recibo y cuenta; backfill de facturas previas sin cambiar pagos/nota/importe original. No downgrade si existe factura multi-recepción; usar backup verificado.
- I14n.2: interfaz WinUI de selección múltiple dentro de una orden, suma neta sugerida, historial de folios y nota de crédito desde cualquiera de las recepciones incluidas.
- Pruebas: test-first 2977f5b9 (RED no observado); motor 396c8eab; UI bc13fe9a; regresión de migración/proveedores 05ac2224. Dos métodos nuevos con XML. Skill canónico ASBN TDD blob 19254470a0c32f4a7a07f7357152a4501bba6a28 consultado. CI final no observado al redactar.
## Decisiones
La cuenta conserva ReceiptId/OrderId como ancla histórica; ReceiptIds enumera todos los recibos. El motor permite distintas órdenes del mismo proveedor dentro de la sucursal; WinUI limita selección a la orden visible. No permitir partición de recibo entre facturas, duplicar folios ni mezclar proveedores. Sumar los importes netos ya redondeados por recibo, no volver a redondear el agregado de partidas. Identidad y referencia exactas, mismo actor y folios para replay, orden de adicionales irrelevante. PK garantiza exclusividad incluso bajo concurrencia; cuenta y asignaciones en una transacción. Crédito exige pertenencia de devolución a uno de los recibos y conserva límite de saldo. No afecta existencias, caja ni outbox. No CFDI, IVA, retenciones, moneda extranjera, gastos o diferencias de factura. No ejecutar pagos. Pendientes de UI en memoria.
## QA sintético
1. Respaldar store.db/identity.db. Actualizar rama, ejecutar verify.ps1 y gate XML. Confirmar facturas/pagos/créditos anteriores y folio original conservados después de migrar.
2. Crear una orden de 2 cajas, recibir en dos entregas de 240 MXN netos cada una. Seleccionar recepción y adicional; sugerencia 480. Rechazar 479, mezclar proveedores, repetir recepción o registrar segunda factura de un recibo conciliado. Reintentar comando idéntico sin duplicar.
3. Devolver media caja de recepción secundaria: stock baja seis piezas, deuda 480 intacta. Nota de crédito confirmada de 120 contra la cuenta: saldo 360, sin caja. Consultar ambos folios. Reiniciar y verificar.
4. Probar orden/selección cambiada y reintento tras excepción; no cambiar identidad de comando. No datos reales. Verificar QA físico Windows y LAN por separado.
## Siguiente
CI final y revisión de migración/UX; squash solo verde. I14o evaluación de proveedores, I14p gastos, diferencias/partición/CFDI posterior. I15 costeo. I12 distribución y piloto, I13 QA LAN pendientes. No main.
## Balance
Inicio/cierre 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar. +3 cortes anteriores integrados (#40), +2 candidatos I14n y +2 métodos de prueba nuevos; ningún cierre principal. CI nuevo no observado al redactar.
