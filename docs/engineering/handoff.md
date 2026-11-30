# RetailOS — bitácora de continuidad (I12/I13)

Actualizado: 30 nov 2026, México. **Consultar GitHub antes de asumir que estos SHA son la cabeza actual.**

## Inicio de otro hilo
1. Leer AGENTS.md, este archivo, docs/engineering/delivery.md, docs/product/roadmap.md, docs/product/requirements.md y la iteración activa.
2. Consultar `dev`, PR abiertos, checks, ramas y último SHA; no reutilizar resultados de CI para commits posteriores.
3. Usar rama `features/...` desde `dev`, pruebas TDD, comentarios XML en todos los métodos públicos y `pwsh -File scripts/verify.ps1`; squash PR a `dev` tras gates. No publicar `main` sin aceptación.
4. Al cerrar cada turno: actualizar docs de iteración, este archivo y comparar métricas de inicio/cierre y evidencia.

## Estado confirmado
- `ChicoDotNet/RetailOS`; .NET SDK 11.0.100, híbrido WinUI + WinForms, SQLite offline-first. 70 giros y 201 plantillas genéricas. POS todavía de entrenamiento, sin impuestos ni CFDI.
- PR #34 MultiCaja lógico y PR #35 Branch Service + cliente remoto integrados. `dev` SHA **2d0e76a723ffc6bca1222fd2253cd00648ace435**, run **46370765025** success. PR #35 squash de `features/i13-branch-service` (commit 2ad925f; CI 46369775850 y 46369769032 success).
- I13a–e: cajas lógicas, identidad v3, enrolamiento con revocación, servicio HTTP en loopback por defecto y HTTPS LAN solo opt-in; cliente HTTP con DPAPI CurrentUser y POS remoto usando mismo carrito local; smoke de Kestrel real. I13f todavía incompleta por QA LAN dos equipos, caída/reconexión, SSL/certificados y aceptación.
- **Rama de este turno:** `features/i13-checkout-reconciliation`, desde dev 2d0e76a. Incrementos I13f: recibo por ID exacto con scope de actor y caja, consulta WinForms, folio de resultado incierto, journal cifrado DPAPI de referencias antes de cada cobro remoto, advertencia al reabrir POS y prueba smoke; confirmar CI del último HEAD antes de integrar. Consultar PR de esta rama, no asumir que ya existe.
- I12 sigue abierta: ClickOnce firmado/instalación y actualización reales, confianza de paquetes (rotación y revocación), catálogo GTIN autorizado y aceptación piloto. No usar SQLite por red, no ventas reales ni main.

## Medición estable
- **Inicio de este turno:** 11/48 iteraciones principales recorridas (22.92% nominal); I12 e I13 abiertas, 37 por cerrar (incluye I12/I13), 35 posteriores. P5 distribución de plugins 5/7 con CI; I13a–e cubiertas por CI previo, I13f parcial.
- **Cierre candidato:** 11/48 (delta principal 0), dos subincrementos I13f: conciliación exacta y referencias cifradas persistidas antes del POST remoto; pruebas de persistencia, HTTP y Windows DPAPI y smoke ampliado; CI/QA físico condicionados al último SHA. No contar I13 finalizada hasta LAN real. Los números son criterios/hitos, no esfuerzo real.

## Decisiones PO
POS local y 70 plugins gratuitos; comercialización posterior solo cloud opcional (analítica, automatización, backups, multisucursal, e-commerce propio). Marketplace multicomercio tipo Rappi diferido. Varias subiteraciones por turno; CI incremental sin bloquear trabajo, pero revisión de resultados y correcciones antes de `dev`/`main`. Documentación y comentarios XML obligatorios.

## Próximas prioridades
1. Revisar CI del PR de conciliación; integrar a dev si cumple. Verificar servidor después de caída con cobro incierto; no duplicar movimiento.
2. I13f: QA real TLS LAN, dos PCs, pairing/revocación, concurrencia, reinicio host, reconexión y folios persistidos; preparar Windows Service y configuración firewall/certificado de manera segura. No compartir SQLite.
3. I12: certificado/firma ClickOnce + prueba limpia, política de renovación/revocación de claves, catálogo comercial GTIN autorizado, aceptación piloto.
4. I14 compras avanzadas, I15 valuación/kárdex, I16 caducidades/FEFO, I17 despiece, I18 etiquetas. Mantener deuda y métricas RF.

## Comandos base (Windows)
```powershell
git fetch origin
git switch features/i13-checkout-reconciliation
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-branch-service.ps1
pwsh -File scripts/run-hybrid.ps1
```
Si la rama ya se fusionó, iniciar siguiente rama desde `dev` actualizado. No subir identity.db, store.db, DPAPI ni credenciales reales.

## Evidencia adicional — PR #36
- [PR #36](https://github.com/ChicoDotNet/RetailOS/pull/36), base dev 2d0e76a. Implementa reconciliación exacta más diario DPAPI de referencias de cobro.
- Corte cd39864c CI 46372012447 success; UI, endpoint, runbook en 2ed3c91 CI 46372212250 / 46372234173 success. Los cortes posteriores con journal fallaron inicialmente en prueba LocalCheckoutTests.cs por usar `PendingEvent.MovementId` (propiedad inexistente); corregido a `EventId` en f34ad1c. No interpretar como resultado final hasta consultar los checks del SHA nuevo.
- Los tests adicionales de persistencia de referencia cifrada, reintento diferido y write-ahead tienen XML. No hay cola offline de comandos; solo referencia de folio.
- Comparativo de este turno: 11/48 principales al inicio y cierre (0 cierres); **+2 subincrementos I13f** (búsqueda exacta y journal DPAPI), CI de cierre del journal aún pendiente de observar. I13 no está aceptada: faltan LAN real, dos PC, HTTPS firmado, caída/reinicio y pruebas físicas. P5 5/7, I12 abierta.
