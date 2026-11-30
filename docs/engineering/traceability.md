# Matriz de trazabilidad inicial

| RF | US | Test / evidencia | Estado |
|---|---|---|---|
| RF050, RF052 | US-003 | MarginPriceTests | CI 46221019238: 6/6; integrado I01 |

Los demás RF permanecen backlog; mapa por módulo en [roadmap](../product/roadmap.md). Añadir filas a medida que se refinan historias. No inferir cobertura funcional por cantidad de pruebas.

| RF050, RF052, RNF12/RNF13 | US-003 | ShellNavigationTests y QA nativo del simulador | I03 candidato; ejecución nativa pendiente |
| RNF12/RNF13, RF193–205 (base UI) | Herramientas híbridas | PriceQuotePresenterTests, LocalAssetPolicyTests, publish | I04 CI candidato; hardware no probado |
| RF061–064, RF206–225, RNF16 | US-004 (base persistencia) | LocalStoreTests: WAL, atomicidad, dedup, aislamiento, ACK | I05 CI independiente; sincronización cloud pendiente |
| RF001–010, RF179–184, RF189–191 (parcial) | Alta de sucursal y sesión local | LocalIdentityTests, LocalIdentityStoreTests; QA onboarding | I06 candidato; MFA y autorización central pendientes |
| RF011–012, RF014, RF018–020, RF023, RF026 (parcial) | Catálogo autorizado | CatalogProductTests, LocalCatalogTests | I07 candidato; QA UI pendiente |
| RF045–052, RF054–055, RF060, RF025 (parcial) | Price book, quote and atomic CSV new product import | PriceQuoteTests, LocalPriceBookTests, CatalogCsvTests, LocalCatalogImportTests | I08 candidato; XLSX, autorización y QA físico pendientes |
| RF027–034, RF043 (parcial) | POS autenticado, carrito neto, suspender y reanudar en memoria | SaleCartTests, PosSessionTests | I09 candidato; cobro, fiscal, hardware, persistencia y QA pendientes |

| RF061–065, RF095, RF100–101, RF104 (parcial), RNF16 | US-005 Compras básicas e inventario local | PurchasingInventoryTests, LocalInventoryPurchasingTests, SQLite migration/Outbox | I11 candidato; WinUI first cut, QA físico, múltiples almacenes, AP y costeo pendientes |
