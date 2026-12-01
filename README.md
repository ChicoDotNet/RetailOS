# RetailOS

Plataforma de operación comercial para México: POS offline-first, administración centralizada opcional y UX de escritorio moderna. Enfoque inicial: retail, alimentos perecederos y comercios de proximidad. Evolución a cadenas y multiempresa.

**Estado:** I12: POS de entrenamiento, 70 plugins, 201 plantillas; distribución/QA piloto pendientes. I13a–f integrados en dev; QA físico LAN pendiente. I14a–m integrados; candidato I14n: conciliación multi-recepción. Visión: hacer que el software poderoso resulte obvio.

## Documentación
- [Operación del servicio local de sucursal](docs/operations/branch-service.md)
- [I13 — MultiCaja local y siguientes fases](docs/iterations/I13-multicaja.md)
- [I12.P5e–g — Consumo de plugins y distribución](docs/iterations/I12-plugin-consumption.md)
- [I12.P5 — Paquetes declarativos firmados y preparación ClickOnce](docs/iterations/I12-package-distribution.md)
- [I12.P4b/c — Mayoreo y alta masiva](docs/iterations/I12-pricing-and-master.md)
- [Continuidad de desarrollo: estado, evidencia y siguientes cortes](docs/engineering/handoff.md)
- [I12 — Alta de inventario y documentación XML](docs/iterations/I12-inventory-onboarding.md)
- [Visión, alcance y negocio](docs/product/vision.md)
- [Especificación funcional](docs/product/requirements.md)
- [Arquitectura y sincronización](docs/architecture/architecture.md)
- [Experiencia de usuario](docs/ux/design-system.md)
- [ASBN TDD, Git y calidad](docs/engineering/delivery.md)
- [Roadmap I00–I48](docs/product/roadmap.md)
- [Sprint 0 y decisiones pendientes](docs/iterations/I00.md)
- [I12.P1–P4 — Plugins gratuitos y catálogo maestro](docs/iterations/I12-plugins-foundation.md)
- [I11 — Compras e inventario](docs/iterations/I11.md)
- [I09 — Punto de venta demo](docs/iterations/I09.md)
- [I08 — Precios e importación](docs/iterations/I08.md)
- [I07 — Catálogo maestro](docs/iterations/I07.md)
- [I06 — Identidad local](docs/iterations/I06.md)
- [I05 — Persistencia local](docs/iterations/I05.md)
- [I04 — Escritorio híbrido](docs/iterations/I04.md)
- [I03 — Shell WinUI](docs/iterations/I03.md)
- [Referencia visual I02](design/README.md)
- [I02 — Sistema de diseño](docs/iterations/I02.md)
- [I01 — Solución inicial](docs/iterations/I01.md)
- [Trazabilidad](docs/engineering/traceability.md)
- [Guía para colaboradores y agentes](AGENTS.md)

## Desarrollo
Instala .NET SDK 11.0.100 y PowerShell 7. Ejecuta `pwsh -File scripts/verify.ps1` (restore, build, test y cobertura). Verificación XML de métodos: `dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .` (también incluida en verify.ps1). Para pruebas rápidas: `dotnet test RetailOS.slnx`. Evidencia en `artifacts/test-results`. En Windows x64, inicia la interfaz con `dotnet run --project src/RetailOS.Desktop.WinUI -c Release`. Para el paquete híbrido de desarrollo en Windows x64: `pwsh -File scripts/run-hybrid.ps1` (requiere WebView2 Evergreen Runtime para el visor). CI requiere confirmación remota; no usar con ventas reales. Las ramas de trabajo parten de dev; feature → dev → main mediante PR y squash. Ver política de integración antes de publicar.

La licencia existente del repositorio se conserva; el modelo comercial es una hipótesis y deberá respetarla.

### I13 — Conciliación de cobros de entrenamiento
El servicio local de sucursal y el POS remoto están integrados en `dev` (PR #35). En caso de resultado incierto por pérdida de conexión, el identificador completo de venta sirve para consultar el comprobante confirmado desde el servidor. [Procedimiento de conciliación y QA LAN](docs/operations/branch-service.md). **No utilizar con ventas reales ni presentar estos comprobantes como CFDI.**

El POS remoto mantiene un journal cifrado de **folios de venta pendientes de conciliación**, de modo que al reiniciar pueda advertir un cobro de resultado desconocido y consultar ese folio contra el servidor. No se trata de una cola offline de ventas ni de un historial fiscal.

### I14 — Compras avanzadas (candidato)
Órdenes multilínea de hasta 200 productos, cancelación auditada antes de recibir, recepción parcial por partida o completa, consulta de recepciones y costos netos, conciliación manual de factura neta y abonos externos de entrenamiento. [I14: alcance y QA](docs/iterations/I14-purchase-orders.md). No sustituye contabilidad fiscal ni ejecuta pagos.

La consulta de existencias incluye historial de costos de recepciones por proveedor (sin cotizaciones ni órdenes pendientes), antes de impuestos y con versión/unidad históricas.

### I14g–j — Abastecimiento candidato
Cotizaciones manuales por producto/proveedor, comparación por fecha/cantidad, preparación de partida sin emisión automática, retirada auditada y sugerencia de compra según existencia, pedidos compatibles y umbrales indicados. [Alcance y QA](docs/iterations/I14-supplier-sourcing.md).

### I14k/l — Requisiciones y solicitudes de cotización
Asociación independiente SKU/proveedor, solicitud interna de un producto con 1–50 destinatarios, liberación/cierre/cancelación auditados, texto para envío manual, vinculación de respuestas y comparación por solicitud. [Alcance y QA](docs/iterations/I14-procurement-requests.md). No se envían mensajes ni se crean órdenes automáticamente.

### I14m — Devoluciones a proveedores
Devolución de una partida de recepción en unidad histórica, salida compensatoria en inventario y nota de crédito neta confirmada por separado. [Alcance y QA](docs/iterations/I14-supplier-returns.md). No emite ni valida CFDI, no ejecuta pagos ni gestiona saldos a favor todavía.

### I14n — Conciliación multi-recepción (candidato)
Una factura neta contra 1–50 recepciones completas del mismo proveedor; interfaz de selección dentro de la orden, exclusividad por recibo y crédito de cualquiera de los folios incluidos. [Alcance y QA](docs/iterations/I14-multi-receipt-payables.md). Sin impuestos ni pagos automáticos.
