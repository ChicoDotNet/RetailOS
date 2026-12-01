# RetailOS — bitácora de continuidad (I12/I13/I14)
Actualizado: 1 dic 2026. Consultar GitHub antes de asumir HEAD.
## Retomar
Leer AGENTS.md, README.md, docs/engineering/delivery.md, docs/product/roadmap.md, requirements.md, architecture/architecture.md y docs/iterations/I14-purchase-orders.md. Consultar dev, PR abiertos y CI por SHA; features desde dev, squash a dev tras gates, no main sin aceptación. TDD y comentarios XML obligatorios. Actualizar documentación/medición y no esperar cada CI para cortes independientes.
## Estado confirmado
- .NET SDK 11.0.100, WinUI/WinForms, SQLite local. POS y 70 plugins gratuitos, 201 plantillas genéricas; no ventas reales ni CFDI. Cloud optativo; marketplace multicomercio diferido.
- I12 abierta: P5 5/7 validados, confianza/rotación/hosting, ClickOnce firmado instalación/actualización, catálogo GTIN y QA piloto.
- I13a–e CI validados, I13f conciliación/journal DPAPI integrados: PR #36 final 00a58e48, CI 46372993414/46372986788 success, dev 8ace38c3decfaa099fdaeb33e909afefdc80b740; rama de base 46375311701 success. QA LAN HTTPS dos PCs, pairing/revocación, caída y recuperación física pendientes. No compartir SQLite por red.
- Rama activa features/i14-purchase-orders desde 8ace38c. I14a lifecycle/ID/cancelación auditada (0c3bbc35, CI 46375540424 success). I14b UI multilínea, I14c recibos/costos, I14d conciliación estricta neta 1 recibo/1 cuenta y abonos externos, I14e UI; I14f historial de costos reales por proveedor. CS0029 en cortes anteriores corregido 867529cd; head final consultar. Hardening 9a01775b y pruebas migración 505c605f. Ver PR por rama. Cuentas netas entrenamiento, no fiscal ni transferencias. Pendientes en memoria, no durable.
## Medición del turno
Inicio 11/48 recorridas (22.92%), I12/I13 abiertas, 35 posteriores. Cierre candidato 11/48, I12/I13/I14 abiertas, 34 posteriores, 37 por cerrar. Delta +6 cortes I14 implementados; 5 con CI observado en cortes anteriores; 0 principales. PR #36 integrado. Los cortes no se suman al numerador ni representan horas. Consultar evidencia final.
## Siguiente
1. Revisar CI HEAD I14 y corregir; squash a dev solo con gates. QA físico WinUI y migración; no main.
2. I14 restante según requisitos: varios proveedores por producto, devolución compensatoria, discrepancias, facturas multi-recibo, solicitud/cotización, sugerencias, gastos, evaluación y CFDI posterior con revisión fiscal. No crear deuda sin conciliación.
3. I15 costeo y valuación, I16 caducidad/FEFO, I17 despiece; paralelo QA LAN I13 y distribución I12.
## Comandos
```powershell
git fetch origin
git switch features/i14-purchase-orders
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/run-hybrid.ps1
```
Si PR ya integrado, partir de dev actualizado. Respaldar bases antes de migrar. Solo datos sintéticos. No secretos, bases reales, certificados ni credenciales en repo.

## Evidencia de cierre PR #37
PR [#37](https://github.com/ChicoDotNet/RetailOS/pull/37). CI 46376237104 (867529cd) success, 46376417517 (f3ebc6e7) success y 46376481364 (c20c3de5) success. I14a–e con CI observado en cortes previos; hardening/migración y último HEAD pendientes de confirmar. I14f bc91477d: historial por producto/proveedor desde recepciones reales, unidades y costos históricos, máximo 500 resultados (UI 100); prueba excluye órdenes sin recibir. CI pendiente. No confundir resultados anteriores con HEAD final. Seis métodos de prueba nuevos y seis cortes de I14, sin cerrar principal. Siguiente: verificar regresión final y continuar RF restantes.

## Continuación I14g–j
- PR #37 integrado: HEAD a2e369c CI 46377210718/46377202020 success; dev 9874d7c3db7afc6972ddb44af5c7cc1bd86cca00 CI 46377989820 success. Reemplaza el estado de candidato anterior.
- Rama activa features/i14-supplier-sourcing, desde dev 9874d7c. I14g ofertas persistentes (7a9e67d4 CI 46378274656 success); I14h interfaz/comparativa/prellenado (94a01a76 CI 46378423817 success); I14i sugerencia de reposición (c88a6211, 07c58dc9), I14j retirada (fa4e0c96), aislamiento tenant (1781ec97) pendientes de confirmar CI final. Ver PR por rama y [detalle](../iterations/I14-supplier-sourcing.md).
- Inicio/cierre candidato 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar. Delta +4 cortes I14, 2 con CI observado al redactar; +5 métodos de prueba. No cierre de principal. I14a–f ya integrados.
- Siguiente: consultar CI por último SHA; reparar y squash; QA sintético WinUI/migración. I14 restante vínculo independiente, RFQ formal, devoluciones compensatorias, factura multi-recepción, gastos/evaluación/CFDI; I15 costeo. I12/13 QA externo abierto; no main.
- Prueba: git fetch origin; git switch features/i14-supplier-sourcing; git pull --ff-only; pwsh -File scripts/verify.ps1; pwsh -File scripts/run-hybrid.ps1. Respaldar bases y usar datos sintéticos.

## Continuación I14k/l (estado más reciente)
- PR #38 4ca747e7 CI 46379161203/46379125706 success, squash dev 813d7134d2a87b104edf1273be212c9d53f93343 CI 46383866174 success. I14a–j integrados.
- Rama activa features/i14-procurement-requests desde 813d7134. I14k vínculo independiente y I14l.1 requisición/WinUI (05596886 CI 46384223390, 71e72fc1 CI 46384384482 success); I14l.2 vincular/comparar respuestas (a5af9e79/a8d30b66), I14l.3 historial tras cierre (e7b729f9), aislamiento/stale release (414db091), CI final pendiente al redactar. Consultar PR por rama y [detalle](../iterations/I14-procurement-requests.md).
- Inicio/cierre 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar. Delta +4 cortes funcionales, 2 con CI observado al redactar, +4 pruebas nuevas; +4 cortes anteriores integrados (I14g–j). No cierres principales. No equiparar cortes con esfuerzo/aceptación.
- Límite: RFQ manual un SKU, 1–50 proveedores asociados; sin envío/adjudicación/OC, vínculo inmutable y fecha límite informativa salvo copia UI, no separación de aprobación. No ventas reales/CFDI; no main. QA físico pendiente.
- Siguiente: verificar CI HEAD, corregir/squash; I14m devoluciones, I14n multi-recepción, evaluación/gastos y RF pendientes. I15 costeo; I12/I13 aceptación externa paralela. 
- Prueba: git fetch origin; git switch features/i14-procurement-requests; git pull --ff-only; pwsh -File scripts/verify.ps1; pwsh -File scripts/run-hybrid.ps1. Respaldar bases, solo sintéticos.

## Evidencia de cierre — PR #39
PR [#39](https://github.com/ChicoDotNet/RetailOS/pull/39) abierto. 05596886 CI 46384223390 success; 71e72fc1 CI 46384384482 success (log: 529/529 métodos públicos explícitos documentados, 160 pruebas aprobadas, cero fallos/omisiones; coverage union contract pasó, porcentajes específicos no inspeccionados). a5af9e79 CI 46384630011 success confirma motor de vinculación/comparación de respuestas. a8d30b66 UI de respuestas, e7b729f9 historial, 414db091 aislamiento y HEAD final todavía en validación al consultar. Tests-only 6589cc60 failure observado, causa no inspeccionada; implementación posterior pendiente de CI. Delta +4 cortes implementados, 2 cortes completos con CI observado y motor de tercer corte validado (UI pendiente), 4 métodos de integración nuevos, I14a–j integrados. No sumar a principales; no main/QA físico.

## Continuación I14m (estado más reciente)
- PR #39 e03cc384 CI 46385361383/46385353973 success; squash dev 2ac26b9f98bfeefc3f595cd788703109739b7d69 CI 46387020625 success. 14 cortes I14a–l integrados.
- Rama activa features/i14-supplier-returns desde dev 2ac26b9f. I14m.1 físico 0aa76acb; m.2 crédito da24f009; m.3 UI cb4de46b/3f9b64de. 5adffd99 prueba de redondeo/tenant/versión; CI final pendiente. Ver PR por rama y [detalle](../iterations/I14-supplier-returns.md).
- Inicio/cierre 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar. +3 cortes implementados, +3 métodos de integración; +4 cortes anteriores integrados. Consultar CI por SHA. No cierres principales.
- Límite: retorno de una partida, versión exacta, sin lote; nota neta exacta por retorno y cuenta original, sin saldo a favor, reembolso, diferencias, CFDI o impuestos. No pagos/transferencias ni cambio de caja. Pendientes en memoria. QA físico y distribución I12/MultiCaja I13 pendientes. No main.
- Siguiente: CI y squash; I14n factura multi-recepción, I14o evaluación, I14p gastos, I15 costeo. Respaldar bases, usar sintéticos. git fetch origin; git switch features/i14-supplier-returns; git pull --ff-only; pwsh -File scripts/verify.ps1; pwsh -File scripts/run-hybrid.ps1.

## Evidencia de cierre — PR #40
PR [#40](https://github.com/ChicoDotNet/RetailOS/pull/40) abierto. 0aa76acb CI 46387404276 success (log: 547/547 métodos públicos explícitos documentados, 163 pruebas aprobadas, cero fallos/omisiones; coverage union contract pasó, porcentajes específicos no inspeccionados). I14m.1 validado por CI completo; da24f009 crédito, cb4de46b/3f9b64de UI, 5adffd99 redondeo/tenant y HEAD final aún en validación al consultar. +3 cortes implementados, 1 con CI observado al redactar, 3 métodos nuevos, 14 previos integrados. No sustituye QA físico ni promoción a main.

## Continuación I14n (estado más reciente)
- PR #40 final f2b01fbc CI 46388327046 success, squash dev c57b4e88b0c2467cc923ad5793b9e7dbeacf15ab; CI integrado no observado. 17 cortes previos integrados.
- Rama activa features/i14-multi-receipt-payables, desde c57b4e88. I14n.1 motor/migración 396c8eab; I14n.2 UI bc13fe9a; test-first 2977f5b9 (RED no observado), regresión 05ac2224; CI nuevo pendiente. Consultar PR y [alcance](../iterations/I14-multi-receipt-payables.md).
- Inicio/cierre 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar. +3 cortes I14m integrados; +2 cortes I14n candidatos y +2 métodos de integración con XML. Sin cierre principal.
- Motor permite 1–50 recibos completos mismo proveedor/sucursal; UI una orden. Backfill histórico y exclusividad por recibo; no partición ni diferencias, CFDI/IVA, pago, lotes ni saldo a favor. No downgrade de facturas multi-recepción, respaldo obligatorio. QA físico pendiente; no main.
- Siguiente: confirmar CI por SHA, corregir y squash; I14o evaluación y I14p gastos, I15 costeo. I12/I13 aceptación externa sigue abierta. git fetch origin; git switch features/i14-multi-receipt-payables; git pull --ff-only; pwsh -File scripts/verify.ps1; pwsh -File scripts/run-hybrid.ps1. Solo datos sintéticos.
