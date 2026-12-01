# I14m — Devoluciones a proveedor y notas de crédito (candidato)
## Baseline
PR #39 final e03cc384 CI 46385361383/46385353973 success; squash dev 2ac26b9f98bfeefc3f595cd788703109739b7d69 CI 46387020625 success. 14 cortes I14a–l integrados, 11/48 principales, 3 abiertas, 34 posteriores, 37 por cerrar.
## Cortes
| Corte | Alcance | Evidencia al redactar |
|---|---|---|
| I14m.1 | Devolución física por partida de recepción, límites, stock compensatorio/outbox | 0aa76acb, CI pendiente |
| I14m.2 | Nota de crédito manual vinculada a devolución y cuenta original; saldo y pagos | da24f009, CI pendiente |
| I14m.3 | WinUI, historial y conciliación | cb4de46b/3f9b64de, CI pendiente |
Pruebas 30aaf5f0 y 41b7f452 (test-only failure observada, causas sin inspeccionar), regresión redondeo/tenant/versión 5adffd99. 3 métodos de integración nuevos. XML significativo. Skill ASBN TDD canónico consultado blob 19254470a0c32f4a7a07f7357152a4501bba6a28; no trasladar reglas de otros productos. Migraciones aditivas 20261130090000 y 20261130091000. CI del HEAD y QA físico pendientes.
## Decisiones
Devolución física es un hecho distinto de la nota emitida por proveedor. No reabrir OC ni cambiar cantidad histórica recibida, costo o factura original. Una partida por operación, unidades históricas y versión exacta (incluso cambio de nombre bloquea de forma conservadora), piezas base enteras, límite acumulado recibido y stock. No identidad de lotes aún; operador confirma mercancía física y origen. Redondeo de importe de devolución por diferencia de acumulados del recibo; cero neto posible, sin crédito monetario. Nota de crédito manual exacta, una por retorno, referencia única proveedor/tenant, saldo no negativo, fecha >= emisión de factura. Sin afectar caja ni inventario. Si deuda ya pagada o saldo insuficiente, crédito parcial/discrepancia, reembolso o saldo a favor requieren conciliación externa; no recortar el importe ni inventar saldo. No CFDI/IVA, multi-recibo ni reversión de crédito.
## QA sintético
1. Respaldar bases; actualizar rama. Comprobar preservación de OC, recepciones, facturas y pagos anteriores.
2. Registrar recepción de una caja de 12 piezas por 240 MXN netos; conciliar factura por 240, abonar 100 externos. Devolver media caja (6 piezas): debe bajar stock de 12 a 6, conservar recepción 12 y deuda 140. Consultar historial, movimiento PurchaseReturn -6 y outbox; intentar más que recibido o stock disponible, fracción de pieza, otra versión y cajero. Replay ID idéntico no duplica.
3. Seleccionar devolución y cuenta de esa recepción; registrar nota confirmada por 120. Saldo debe quedar 20 (240-100-120), stock 6, caja intacta. Intentar importe diferente, duplicar referencia/retorno, abonar 21 o crédito > saldo; rechazo. Verificar persistencia tras reinicio y otra empresa. No usar documentos reales.
4. Probar cuatro devoluciones de 1/4 caja de 10.01 netos: créditos teóricos suman exactamente 10.01, sin centavo sobrante. Los casos con importe cero no generan nota. 
5. Verificar UI Windows y recuperación tras excepción; pending drafts en memoria, consultar historial antes de repetir. CI no sustituye QA físico; no main ni ventas reales.
## Siguiente
Revisar CI final, corregir y squash cuando corresponda. I14n multi-recepción, I14o evaluación de proveedor, I14p gastos de adquisición; saldo a favor/reembolso y diferencias de crédito, lotes y devoluciones multilínea, RFQ ampliaciones y CFDI posterior. I15 costeo, I16 lotes/FEFO. I12/I13 QA externo siguen abiertos.
## Balance
Inicio/cierre 11/48, 22.92%, 3 abiertas, 34 posteriores, 37 por cerrar. +3 cortes implementados I14m.1–3, 14 cortes anteriores integrados, +3 métodos de prueba. No afirmar aceptación ni incrementar numerador principal.

## Evidencia de cierre — PR #40
PR [#40](https://github.com/ChicoDotNet/RetailOS/pull/40) abierto. 0aa76acb CI 46387404276 success (log: 547/547 métodos públicos explícitos documentados, 163 pruebas aprobadas, cero fallos/omisiones; coverage union contract pasó, porcentajes específicos no inspeccionados). I14m.1 validado por CI completo; da24f009 crédito, cb4de46b/3f9b64de UI, 5adffd99 redondeo/tenant y HEAD final aún en validación al consultar. +3 cortes implementados, 1 con CI observado al redactar, 3 métodos nuevos, 14 previos integrados. No sustituye QA físico ni promoción a main.
