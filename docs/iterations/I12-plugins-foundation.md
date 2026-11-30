# I12.P1 — Fundamentos de plugins comerciales gratuitos

## Decisión de producto
POS local y los 70 módulos comerciales gratuitos, sin autenticación en nube obligatoria. ClickOnce distribuye núcleo; el gestor de RetailOS distribuirá paquetes de datos versionados y autenticados, fuera del directorio de instalación. Plugins ejecutables de terceros quedan fuera del alcance inicial. La licencia existente permanece sin cambios. Monetización opcional: respaldo/analítica/automatización cloud, multisucursal, pedidos y comisiones de marketplace; precios y costos aún hipótesis.

## Entrega P1
Registro de 70 identificadores estables en dominio y unión deduplicada de 33 plantillas genéricas (cinco giros prioritarios, pollo compartido). No son productos de marcas ni catálogos exhaustivos. No se inventan códigos GTIN, costos, existencias ni impuestos. El catálogo maestro no es el catálogo del tenant. No modifica el POS, SQLite ni las migraciones existentes. Los 65 restantes tienen descriptor, no un catálogo completo. La pollería comparte una plantilla de pollo.

## Incrementos siguientes
| Corte | Criterio de aceptación |
|---|---|
| P2 | Estado de módulos por tenant/sucursal, persistencia, permisos de dueño/gerente; reinicio conserva selección; desactivar nunca elimina productos comerciales ni ventas. |
| P3 | Vista WinForms MVP para elegir módulos y buscar/seleccionar plantillas; alta mediante servicios de catálogo existentes; identidad maestra estable, idempotencia y preservación de SKU/precios/stock. |
| P4 | Importación de inventario inicial, costos, menudeo, mayoreo y descuentos; no simular movimientos de stock mediante edición de catálogo. QA en cinco giros. |
| P5 | Paquetes versionados, manifiesto, firma, SHA-256, compatibilidad y rollback; no cargar código externo no confiable. Distribución ClickOnce Windows x64, prueba de actualización preservando datos. |
| P6 | Fuentes autorizadas de catálogo mexicano, licencias de datos, GTIN verificados y revisiones. Cobertura medida contra inventario piloto. |
| C1 | Cloud opt-in, tenant/branch isolation, sincronización idempotente, outbox, backup, cuotas y revocación sin bloquear POS. |
| C2 | Inteligencia comercial: margen, merma, compras sugeridas; medir ROI, no garantizarlo. |
| C3 | Administración multisucursal y traspasos, coherencia de existencias y auditoría. |
| M1 | Tienda virtual opcional, publicación explícita por producto, disponibilidad, reserva y recogida. |
| M2 | Carrito padre y subpedidos por comercio, pago único mediante PSP, conciliación, reembolso parcial, idempotencia. No custodiar fondos propios. |
| M3 | Logística por proveedor, rutas con restricciones de conservación y códigos de recolección/entrega; piloto con recogida propia antes de última milla. |
| M4 | Red propia de repartidores solo tras validar economía unitaria y obligaciones laborales/fiscales. |

I12 tickets y I13 MultiCaja siguen vigentes; estos cortes son una ampliación del roadmap, no sustituyen sus controles de calidad. Los RF existentes conservan IDs; formalizar trazabilidad adicional en P2. Ningún despliegue Azure ni cobro real en este corte.

## SCRUMban
- Estado: candidato P1, sin integración a dev hasta verificar CI.
- Avance: registro, unión y contratos unitarios escritos. No porcentaje global verificable.
- Siguiente: persistencia y UI; preservar el flujo de caja y terminar validaciones I12.
- Bloqueos: SDK/runner local no disponible en esta sesión; RED/GREEN no observados; catálogo real y licencias de fuentes pendientes. QA interactivo no ejecutado.
