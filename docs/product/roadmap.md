# Roadmap I00–I48

Estimación de 48 incrementos de desarrollo y estabilización más I00 documental. No es calendario ni garantía; redistribuir según evidencia, no reducir pruebas. Piloto I12 condicionado a aceptación; I24 Professional, I32 Business, I40 Enterprise, I48 release. Seguridad, pruebas, UX, tenancy y sync comienzan desde I01 y no se difieren hasta hardening.

## Fundamentos y UX

| Iteración | Resultado verificable previsto |
|---|---|
| I01 | Solución, toolchain y CI reproducible |
| I02 | Tokens, estados y componentes UI |
| I03 | Shell WinUI 3 y navegación |
| I04 | Spike WinForms/WinUI/WebView2 y empaque |
| I05 | SQLite, EF Core, migraciones, Outbox |
| I06 | Identidad, roles, configuración y alta de sucursal |

## POS operativo

| Iteración | Resultado verificable previsto |
|---|---|
| I07 | Catálogo, SKU, unidades |
| I08 | Precios, márgenes, redondeo e importación |
| I09 | Carrito, búsqueda, descuentos, suspensión |
| I10 | Hardware, báscula, tickets |
| I11 | Compras básicas e inventario |
| I12 | Cobro, devoluciones, corte, respaldo y piloto |

## Retail especializado

| Iteración | Resultado verificable previsto |
|---|---|
| I13 | MultiCaja y servicio local |
| I14 | Compras avanzadas y cuentas por pagar |
| I15 | Kárdex, PEPS, promedio y valuación |
| I16 | Lotes, caducidad, FEFO y merma |
| I17 | Producción y despiece |
| I18 | Etiquetas y peso variable |

## Professional

| Iteración | Resultado verificable previsto |
|---|---|
| I19 | CRM, historia y segmentación |
| I20 | Crédito y abonos |
| I21 | Promociones y combos |
| I22 | Fidelización y monedero |
| I23 | CFDI, PAC, factura global, cancelación |
| I24 | BI, rentabilidad y reportes |

## Business multisucursal

| Iteración | Resultado verificable previsto |
|---|---|
| I25 | Infraestructura cloud y telemetría |
| I26 | Web API, autenticación, aislamiento |
| I27 | Bootstrap y catálogos |
| I28 | Sync incremental, push/pull y cursores |
| I29 | Idempotencia, conflictos y conciliación |
| I30 | Traspasos y tránsito |
| I31 | Back office remoto |
| I32 | Consolidación multisucursal |

## Enterprise

| Iteración | Resultado verificable previsto |
|---|---|
| I33 | Multiempresa y multi-RFC avanzados |
| I34 | API externa, webhooks y sandbox |
| I35 | Tienda electrónica |
| I36 | Pedidos, entregas, WhatsApp |
| I37 | MCP |
| I38 | Asistente IA |
| I39 | Pronóstico y anomalías |
| I40 | Licencias, módulos y actualizaciones |

## Estabilización

| Iteración | Resultado verificable previsto |
|---|---|
| I41 | Rendimiento |
| I42 | Resiliencia y recuperación |
| I43 | Seguridad y aislamiento |
| I44 | Calidad fiscal y financiera |
| I45 | UX/UI y accesibilidad |
| I46 | Certificación hardware |
| I47 | Migración, docs y onboarding |
| I48 | Regresión, instalador y release |

## Trazabilidad inicial por módulo
| Módulo / RF | Iteraciones previstas |
|---|---|
| M01 001–010 | I06, I13, I33 |
| M02 011–026 | I07–08, I18, I23, I47 |
| M03 027–044 | I09–12, I19, I21, I35–36, I45; autoservicio futuro sujeto a alcance |
| M04 045–060 | I08, I21 |
| M05 061–082 | I11, I15–16, I30 |
| M06 083–094 | I17–18 |
| M07 095–110 | I11, I14–15, I23, I39 |
| M08 111–126 | I12, I20, I22, I24, I46 |
| M09 127–141 | I19–22 |
| M10 142–158 | I23, I44 |
| M11 159–178 | I24, I32, I39 |
| M12 179–192 | I06, I12–13, I19, I24, I39, I43 |
| M13 193–205 | I10, I18, I46 |
| M14 206–225 | I05, I25–32, I42 |
| M15 226–240 | I26, I34–36 |
| M16 241–250 | I35–36 |
| M17 251–262 | I37–39 |
| M18 263–276 | I06, I12, I25, I40, I42, I47–48 |

Mapa preliminar por módulo, no asignación final individual. Refinar historias y dependencias antes de cada I. RF044 autoservicio no comprometido para GA. I01 deberá crear matriz RF→US→test y deuda de alcance restante; no declarar cobertura funcional plena por completar iteraciones.

Escenario orientativo de planeación: 48 × 1–5 días efectivos = 48–240 días; confianza baja hasta medir velocidad, hardware, disponibilidad del PO y PAC. El número de iteraciones es una hipótesis de descomposición, no de esfuerzo uniforme.

## Repriorización aprobada — POS gratuito local-first
No sustituye las iteraciones ni renumera RF. I12.P1–P4: 70 giros, persistencia, selección, importación asistida, inventario inicial atómico en alta rápida. I12.P6a: 201 plantillas genéricas prioritarias; no equivale a catálogo comercial completo. Siguiente: P4b mayoreo y descuentos, P4c lotes de apertura y asociación persistente al maestro; P5 ClickOnce y paquetes autenticados, P6b GTIN autorizados y cobertura medida. Mantener I13 MultiCaja y especialización local I14–I24. Cloud optativo posterior; M2–M4 marketplace multicomercio y red logística diferidos por decisión PO. Consultar handoff para evidencia y próximos pasos.

### Seguimiento I12.P4b/c
PR #30 integrado, 201 plantillas y apertura rápida validadas. Candidato siguiente: mayoreo por umbral en la misma lista, una asociación primaria por tenant/plantilla y CSV extendido con apertura por fila. Las variantes manuales permanecen sin asociación hasta definir modelo de variantes. Descuentos manuales conservan autorización existente; promociones complejas I21. Siguiente P5: empaquetado híbrido ClickOnce, firma/versionado y gestor de paquetes de datos; después P6b y MultiCaja. Ver handoff para CI y QA.

### Seguimiento I12.P5
P4b/c: CI de corrección 3fa7779 verde; PR #32 pendiente de integración. P5a contrato autenticado, P5b almacenamiento versionado, P5c herramienta de publicación/instalación local, P5d staging híbrido Windows y gate CI en código. Restan P5e consumo de catálogos descargados por el POS y activación autorizada, P5f distribución HTTPS y política de recuperación/rotación de confianza, P5g ClickOnce firmado y validado instalación/actualización. 11/48 iteraciones principales recorridas, I12 abierta, 36 posteriores; subincrementos P no se suman al numerador.

### Seguimiento I12.P5e–g
PR #32 integrado a dev 06c4ba4, CI 46364272795 success; P5a–d validados. P5e fuente integrada, autorización e importación coherente: CI 46364609097 success. P5f transporte HTTPS, identidad y configuración pública en código, falta canal real y rotación/revocación/recuperación. P5g script candidato dotnet-mage con launcher y firma por certificado local, no ejecutado con certificado ni validación de instalación. I12 permanece abierta; 11/48 recorridas, 37 por cerrar. Priorizar pruebas reales del instalador, continuidad de confianza, catálogo P6b y luego MultiCaja.

### I13 en paralelo con I12 (decisión PO)
I12 permanece abierta por aceptación piloto y P5f/g externos; no bloquear I13. I13a registro lógico y migración, I13b sesión por caja y UI, I13c separación de turnos/ventas con inventario común, I13d consulta consolidada autorizada: candidatos en código. I13e servicio local autenticado y transporte LAN sin compartir SQLite, I13f enrolamiento por terminal y operación concurrente/reconexión/QA, pendientes. No contar I13 completa por implementar cajas lógicas. I01–I11 recorridas, I12 e I13 abiertas, I14–I48 posteriores (35); 37 principales por cerrar. Marketplace multicomercio diferido.

### Seguimiento I13e/f — servicio y POS remoto
Branch Service, pairing/revocación, API de catálogo/precios/turnos/cobro, staging self-contained y concurrencia de stock tienen CI verde en cortes intermedios. Cliente tipado, DPAPI CurrentUser y selector Local/Sucursal implementados; PosSession comparte las mismas reglas de carrito entre backend SQLite y HTTP. Prueba de resultado incierto conserva exactamente el CheckoutCommand/SaleId. Smoke de proceso ampliado a pairing→login→catálogo→precio→turno→checkout→replay→recibos→logout sobre SQLite/HTTP reales; CI final pendiente. I13f no se cierra sin QA LAN HTTPS en al menos dos equipos y recuperación ante caída.

### I13f — Reconciliación de cobros tras pérdida de conexión
PR #35 integrado (dev 2d0e76a, run CI 46370765025 success): Branch Service, pairing, DPAPI, POS remoto y smoke de proceso. Nuevo candidato: consulta de comprobante por SaleId exacto, autorización por terminal+usuario+caja, recuperable tras reiniciar el cliente o cerrar turno; UI muestra el GUID completo del resultado incierto y permite consultar por folio. No reenvía venta para efectuar la consulta. La disponibilidad de comprobante no implica confirmación automática para operadores distintos: la búsqueda está restringida al actor y la caja originales. I13 sigue abierta hasta QA HTTPS LAN de dos terminales, recuperación y aceptación. I12 sigue abierta por ClickOnce/GTIN/piloto.

### I14 en paralelo con I12/I13
PR #36 integrado en dev 8ace38c; CI 46375308475 pendiente al inicio, ejecución de rama sobre 8ace38c 46375311701 success. I12/I13 siguen abiertas por QA físico y distribución. I14a idempotencia y cancelación de OC; I14b composición multilínea/recepción; I14c historial de recepción y costo neto; I14d conciliación estricta de una recepción por cuenta y abonos externos; I14e UI de conciliación/vencimientos/historial. Candidato, revisar CI del HEAD. No equivale a completar RF095–110: faltan relación proveedores-productos, solicitudes/cotizaciones, devoluciones, gastos, sugerencias, evaluación, CFDI e impuestos, entre otros. I14 no se suma a iteraciones recorridas mientras siga candidato. 

I14f historial de costos de recepción y proveedor implementado (bc91477d, CI pendiente). I14a–e CI de cortes 867529cd/f3ebc6e7/c20c3de5 success; validación final y QA pendientes. PR #37.

PR #37 final a2e369c CI 46377210718/46377202020 success; squash dev 9874d7c CI 46377989820 success. I14g–j candidato en features/i14-supplier-sourcing: cotizaciones por proveedor, comparativa/WinUI, sugerencia de reabastecimiento, retirada auditada. I14g/h CI 46378274656/46378423817 success; confirmar HEAD final. Faltan asociación proveedor-producto sin cotización, RFQ formal, devolución, facturas multi-recepción, gastos, evaluación y CFDI. No renumerar principales.

PR #38 final 4ca747e7 CI 46379161203/46379125706 success; squash dev 813d7134 CI 46383866174 success. I14a–j integrados. I14k/l candidato en features/i14-procurement-requests: asociación independiente, solicitud interna y liberación/manual RFQ, respuestas vinculadas e historial. I14k/l motor 05596886 CI 46384223390 success e interfaz 71e72fc1 CI 46384384482 success; respuesta e historial CI final pendiente. Faltan relación editable/desactivación, RFQ multilínea/adjudicación, devoluciones, facturas multi-recepción, gastos/evaluación/CFDI. No sumar a principales.

PR #39 final e03cc384 CI 46385361383/46385353973 success; squash dev 2ac26b9f CI 46387020625 success. I14a–l integrados (14 cortes). I14m candidato en features/i14-supplier-returns: m.1 devolución física por partida con movimiento compensatorio; m.2 crédito manual neto por devolución aplicado a cuenta original; m.3 WinUI e historial. Pruebas de replay, límite recibido y existencia, abonos/créditos, redondeo y aislamiento. CI HEAD pendiente. Faltan devoluciones multilínea/lotes, saldo a favor/reembolsos, conciliación multi-recepción, evaluación/gastos/CFDI y QA. No sumar a principales.

### I14n — Multi-recepción
PR #40 CI final 46388327046 success, squash dev c57b4e88; I14a–m integrados. I14n motor/WinUI candidato, CI pendiente; ver handoff. I14o evaluación, I14p gastos, I15 costeo. 11/48 recorridas, I12/I13/I14 abiertas, 34 posteriores, 37 por cerrar.
