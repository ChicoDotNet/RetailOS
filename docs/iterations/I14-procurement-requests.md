# I14k/l — Proveedores y solicitudes formales (candidato)
## Baseline
PR #38 final 4ca747e7 CI 46379161203/46379125706 success; squash dev 813d7134d2a87b104edf1273be212c9d53f93343 CI 46383866174 success. I14a–j integrados, 11/48 principales recorridas, I12/I13/I14 abiertas, 34 posteriores, 37 por cerrar.
## Cortes
| Corte | Resultado | Evidencia al redactar |
|---|---|---|
| I14k | Proveedor asociado a producto, código externo opcional e idempotencia | 05596886 CI 46384223390 success |
| I14l.1 | Requisición de un SKU, destinatarios, liberación/cierre/cancelación auditados y WinUI; copia RFQ manual | 71e72fc1 CI 46384384482 success |
| I14l.2 | Asociación de oferta a solicitud, comparación de respuestas | a5af9e79 / a8d30b66, CI pendiente |
| I14l.3 | Historial de respuestas tras cierre y retirada | e7b729f9, CI pendiente |
4 métodos de prueba nuevos, incluidos aislamiento entre tenants y rechazo de versión obsoleta (414db091). Tests-only 26823b40 y 43b519cb failure observada; causa no inspeccionada. XML significativo en métodos nuevos. Migraciones aditivas 20261130084000/085000; no alterar snapshots previos. Skill ASBN TDD canónico consultado, blob 19254470a0c32f4a7a07f7357152a4501bba6a28; no transportar reglas de otros productos.
## Alcance y deuda
Asociaciones explícitas por sucursal, sin inferir automáticamente de ofertas ni historial. Vínculo inmutable por ahora, código externo diferente conflicto; edición/desactivación posterior. Requisición de un SKU, 1–50 proveedores asociados, cantidad en unidad compra y piezas base enteras, versión y unidad congeladas, fecha límite y motivo. Estado Draft/Released/Closed/Cancelled; no reapertura. Liberar no implica enviar, no es aprobación por usuario diferente: ManagePurchasing autoriza todo. Fecha límite informativa en motor; la UI no copia RFQ si venció. Respuestas tardías pueden registrarse explícitamente. Texto portapapeles no revela propósito interno, proveedores rivales ni precios; operador revisa y envía manualmente. Oferta preexistente vinculada a una única solicitud, no se modifica oferta; validar invitado/versión/unidad/factor y estado. Comparar solo respuestas vinculadas elegibles, precio neto y plazo. Historial conserva retiradas/vencidas incluso al cerrar. No adjudicación, OC automática, gasto, impuestos, deuda, cotización multi-SKU, ni envío automático. No probar con datos reales.
## QA físico
1. Respaldar identity.db/store.db; actualizar rama y confirmar cotizaciones/órdenes/cuentas anteriores.
2. Registrar proveedores A/B y un SKU inventariable, asociar ambos (código externo opcional), repetir vínculo exacto y distinto. Verificar que no crea oferta/stock/orden/deuda.
3. Consultar vínculos, seleccionar ambos, crear borrador con cantidad 2 y fecha límite futura. Intentar cerrar borrador (rechazo), liberar con motivo; copiar texto y revisar que no incluya propósito ni competidores. No enviar en QA. Cancelar otro borrador; probar versión modificada y denegación a cajero/otro tenant.
4. Registrar ofertas de A/B y otra de proveedor no invitado; vincular respuestas a solicitud liberada. Intentar asociar ajena, otra versión, duplicado o reasignación. Comparar y confirmar que no mezcla cotizaciones sin vínculo; retirar oferta y verificar exclusión. Cerrar solicitud y consultar historial (incluidas retiradas). Reiniciar y verificar persistencia; confirmar sin movimientos de stock, caja, deuda ni órdenes.
5. QA físico y regresión final no confirmadas. No promover main.
## Siguiente
Verificar CI HEAD y reparar, squash si verde. I14m devoluciones a proveedor con compensación explícita de inventario y deuda; I14n factura multi-recepción, evaluación/gastos, asociación editable, solicitudes multilínea/adjudicación posterior, CFDI con revisión fiscal. I15 PEPS/promedio y valuación. I12/I13 siguen abiertas por infraestructura y QA LAN.
## Balance
Inicio/cierre 11/48 (22.92%), 3 abiertas, 34 posteriores, 37 por cerrar; +4 cortes implementados en este turno (dos grandes áreas k/l), 2 con CI intermedio observado al redactar. No contar como cuatro iteraciones principales. 10 cortes anteriores integrados con PR #38.

## Evidencia de cierre — PR #39
PR [#39](https://github.com/ChicoDotNet/RetailOS/pull/39) abierto. 05596886 CI 46384223390 success; 71e72fc1 CI 46384384482 success (log: 529/529 métodos públicos explícitos documentados, 160 pruebas aprobadas, cero fallos/omisiones; coverage union contract pasó, porcentajes específicos no inspeccionados). a5af9e79 CI 46384630011 success confirma motor de vinculación/comparación de respuestas. a8d30b66 UI de respuestas, e7b729f9 historial, 414db091 aislamiento y HEAD final todavía en validación al consultar. Tests-only 6589cc60 failure observado, causa no inspeccionada; implementación posterior pendiente de CI. Delta +4 cortes implementados, 2 cortes completos con CI observado y motor de tercer corte validado (UI pendiente), 4 métodos de integración nuevos, I14a–j integrados. No sumar a principales; no main/QA físico.

## Cierre posterior PR #39
HEAD e03cc384 CI 46385361383/46385353973 success; squash dev 2ac26b9f98bfeefc3f595cd788703109739b7d69, CI 46387020625 success. I14k/l integrados. Siguiente [I14m](I14-supplier-returns.md).
