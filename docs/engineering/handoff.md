# RetailOS — bitácora de continuidad (I12/I13/I14)
Actualizado: 30 nov 2026. Consultar GitHub antes de asumir HEAD.
## Retomar
Leer AGENTS.md, README.md, docs/engineering/delivery.md, docs/product/roadmap.md, requirements.md, architecture/architecture.md y docs/iterations/I14-purchase-orders.md. Consultar dev, PR abiertos y CI por SHA; features desde dev, squash a dev tras gates, no main sin aceptación. TDD y comentarios XML obligatorios. Actualizar documentación/medición y no esperar cada CI para cortes independientes.
## Estado confirmado
- .NET SDK 11.0.100, WinUI/WinForms, SQLite local. POS y 70 plugins gratuitos, 201 plantillas genéricas; no ventas reales ni CFDI. Cloud optativo; marketplace multicomercio diferido.
- I12 abierta: P5 5/7 validados, confianza/rotación/hosting, ClickOnce firmado instalación/actualización, catálogo GTIN y QA piloto.
- I13a–e CI validados, I13f conciliación/journal DPAPI integrados: PR #36 final 00a58e48, CI 46372993414/46372986788 success, dev 8ace38c3decfaa099fdaeb33e909afefdc80b740; rama de base 46375311701 success. QA LAN HTTPS dos PCs, pairing/revocación, caída y recuperación física pendientes. No compartir SQLite por red.
- Rama activa features/i14-purchase-orders desde 8ace38c. I14a lifecycle/ID/cancelación auditada (0c3bbc35, CI 46375540424 success). I14b UI multilínea, I14c recibos/costos, I14d conciliación estricta neta 1 recibo/1 cuenta y abonos externos, I14e UI. CS0029 en cortes anteriores corregido 867529cd; head final consultar. Hardening 9a01775b y pruebas migración 505c605f. Ver PR por rama. Cuentas netas entrenamiento, no fiscal ni transferencias. Pendientes en memoria, no durable.
## Medición del turno
Inicio 11/48 recorridas (22.92%), I12/I13 abiertas, 35 posteriores. Cierre candidato 11/48, I12/I13/I14 abiertas, 34 posteriores, 37 por cerrar. Delta +5 cortes I14 implementados; 1 con CI observado al redactar; 0 principales. PR #36 integrado. Los cortes no se suman al numerador ni representan horas. Consultar evidencia final.
## Siguiente
1. Revisar CI HEAD I14 y corregir; squash a dev solo con gates. QA físico WinUI y migración; no main.
2. I14 restante según requisitos: varios proveedores por producto, historial/comparación de costos por proveedor, devolución compensatoria, discrepancias, facturas multi-recibo, solicitud/cotización, sugerencias, gastos, evaluación y CFDI posterior con revisión fiscal. No crear deuda sin conciliación.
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
