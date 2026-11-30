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

## I12.P2–P4 — ampliación incremental

P2: selección persistida en store.db por tenant y sucursal, migración AddIndustrySelections. Leer requiere ReadCatalog; cambiar ManageCatalog. Upsert atómico, última escritura gana; el ajuste no modifica productos, precios, ventas ni existencias. La tabla queda incluida en el respaldo existente de store.db. P3: en WinUI > Catálogo > Alta rápida, propietario/encargado configura los 70 giros, busca plantillas por nombre y precarga SKU interno, nombre, departamento y unidad. Los módulos sin catálogo se señalan explícitamente. Se exige capturar costo y precio, sin inventar GTIN. P4 parcial: selección múltiple y borrador CSV con costo/precio vacíos para completar antes de validar e importar mediante flujo existente. Alta rápida utiliza el importador transaccional Menudeo; una colisión de SKU se rechaza, no sobreescribe. El SKU sugerido es estable pero aún editable; relación inmutable producto-maestro, importación de cantidades iniciales, mayoreo integrado y actualización de catálogo externo siguen pendientes. No usar con ventas reales.

## Decisión del propietario (29 nov 2026)
Diferir M2–M4 (marketplace multicomercio y reparto estilo Rappi/Uber Eats). M1 tienda propia/pedidos directos se conserva como futuro servicio cloud, posterior a POS y especialización local. Priorizar P2–P6, cierre del piloto POS, Cloud Intelligence y multisucursal; no limitar un turno de trabajo a una iteración. CI incremental: avanzar con otros cortes mientras se ejecuta, registrar resultados reales y corregir regresiones antes de promoción estable. No afirmar pruebas aprobadas sin evidencia. Se mantiene PR/squash y protección de main.

## QA manual
1. Respalda datos sintéticos y abre WinUI; inicia sesión propietario.
2. Catálogo > Alta rápida > Configurar giros: selecciona Carnicería, Cremería, Abarrotes, Frutería y Papelería; espera 5 giros y 33 plantillas.
3. Reinicia, verifica selección; elige Limón y comprueba kg y SKU interno, código de barras desmarcado. Captura costo y precio de prueba y guarda. Repite la plantilla: debe rechazar duplicado, sin alterar precio.
4. Quita Frutería: las plantillas exclusivas dejan de aparecer, el producto Limón existente permanece en catálogo.
5. Selecciona varios productos nuevos, prepara CSV, completa costos/precios, selecciona lista y previsualiza/importa. Verifica los productos y precios en caja de entrenamiento; existencias por el flujo de inventario.
6. Cajero no debe poder modificar módulos. Ejecutar pruebas focalizadas y regresión; verificar actualización de BD previa y respaldos.

## Seguimiento posterior
PR #29 integrado en dev mediante squash 35081c4; CI integrado 46356362133 success. Las cifras 33 y el paso de QA de ese corte son históricos; la rama siguiente amplía a 201 plantillas. Ver [I12 inventario onboarding](I12-inventory-onboarding.md) y [handoff](../engineering/handoff.md).
