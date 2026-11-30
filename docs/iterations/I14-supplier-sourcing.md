# I14g–j — Cotizaciones y abastecimiento (candidato)
## Baseline
PR #37 a2e369c CI 46377210718/46377202020 success; squash dev 9874d7c3db7afc6972ddb44af5c7cc1bd86cca00 CI 46377989820 success. I14a–f integrados. 11/48 recorridas, I12/13/14 abiertas, 34 posteriores, 37 por cerrar.
## Cortes
| Corte | Alcance | Evidencia |
|---|---|---|
| I14g | Cotizaciones persistentes por SKU/proveedor/sucursal; mínimo, vigencia y plazo, idempotencia | 7a9e67d4 CI 46378274656 success |
| I14h | WinUI registrar/listar/comparar y preparar partida previa revalidación | 94a01a76 CI 46378423817 success |
| I14i | Sugerencia de reposición con posición y unidades compatibles; tests dominio/SQLite | c88a6211, 07c58dc9; CI pendiente de confirmar |
| I14j | Retirada auditada; conserva datos y elimina elegibilidad | fa4e0c96; CI pendiente de confirmar |
Prueba de aislamiento de otro tenant 1781ec97. 5 métodos nuevos de prueba (4 integración y 1 dominio). RED tests-only 25db2c44 y 2de4da7e fallaron; no atribuir causa sin logs. XML obligatorio. No declarar HEAD verde hasta observar. Fuente ASBN TDD canónica consultada (skills/catalog/asbn-senior-tdd-developer/SKILL.md en ArquitectoDeSoluciones); no trasladar requisitos de CAOS.
## Decisiones y límites
Una cotización relaciona SKU y proveedor; no hay catálogo de vínculos sin cotización, RFQ formal, adjudicación o envío automático. Ofertas positivas en MXN neto por unidad de compra, no flete/IVA; vigencia inclusiva y mínimo, proveedor activo, versión exacta; una mejor elegible por proveedor según costo/plazo. Las ofertas son inmutables salvo retirada auditada irreversible. Si se retira, no aparece en comparaciones aunque se consulte fecha pasada; historial sí. Preparar solo para hoy, con borrador vacío, revalidar en servicio, prellenar campos sin agregar partida ni emitir orden. No hay relación persistente oferta→OC ni validación posterior a prellenado.
Posición = existencia de almacén principal + pedido pendiente compatible. Si alcanza/baja punto de pedido y está debajo del objetivo, redondear hacia arriba al incremento de compra. Pendiente incompatible bloquea recomendación, muestra existencia/entrada compatible. Sin estimar demanda, sin umbrales persistentes y sin emisión automática; no incluye tránsito confirmado ni otros almacenes. Histórico y comparativa ordenan/filtran en memoria; revisar escalabilidad. No datos reales, fiscal ni operación comercial.
## QA sintético
1. Respaldar bases y actualizar rama; verificar órdenes/cuentas anteriores. Iniciar como dueño o encargado.
2. Registrar dos proveedores y un producto (caja 12 piezas), cotizar 240 y 216 netos por caja con mínimos 1 y 2; una oferta vencida barata. Comparar 1 y 2 cajas a hoy; solo elegibles y orden correcto. Consultar historial, retirar una con motivo; verificar que desaparece de comparación y se conserva historia. Repetir ID/referencia y probar cambio versión; rechazo cuando aplique.
3. Seleccionar oferta elegible y preparar partida: debe quedar SKU/proveedor/costo/cantidad en formulario, aún sin OC. Confirmar manualmente. No probar con facturas reales.
4. Crear OC 2 cajas, recibir 1; existencia 12, entrada pendiente 12. Punto 30 objetivo 50 incremento 1 caja: sugerir 3 cajas, proyectar 60 piezas. Cambiar versión/unidad con orden pendiente: exige revisión, cero sugerencia. Probar cajero sin permisos y otro tenant.
5. Confirmar que consultar/retirar/cotizar/sugerir no modifica stock, caja ni deuda. Verificar persistencia tras reiniciar; QA físico WinUI sigue pendiente.
## Siguiente
CI final, corregir y squash a dev si cumple. I14 pendiente: asociación independiente de ofertas, solicitud y cotización formal, devolución compensatoria, conciliación multi-recibo, gastos/evaluación/CFDI. I15 costeo PEPS/promedio; I12 distribución y I13 LAN siguen abiertas. 

## Cierre posterior PR #38
HEAD 4ca747e7 CI 46379161203/46379125706 success; squash dev 813d7134d2a87b104edf1273be212c9d53f93343, CI 46383866174 success. I14g–j integrados. Siguiente [I14k/l](I14-procurement-requests.md).
