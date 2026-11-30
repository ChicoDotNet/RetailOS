# I12.P5 — Paquetes de datos y preparación de ClickOnce

## Baseline
I01–I11 recorridas, I12 abierta, I13–I48 pendientes (11/48 = 22.92% nominal, 37 por cerrar incluyendo I12). No certificar aceptación ni equivalencia de esfuerzo. PR #32 regresión WinUI corregida en 3fa7779, runs 46362939713 y 46362945412 success; dev permanece 5d3d458. El CI anterior reportó XML 316/316.

## P5: criterios del corte
| Corte | Resultado | Estado al redactar |
|---|---|---|
| a | Contrato de paquete JSON estricto, RSA-PSS SHA-256, compatibilidad, límites y plantillas genéricas | Código + tests |
| b | Caché local por módulo, actualización atómica, idempotencia, rechazo downgrade/conflicto | Código + tests |
| c | CLI de publicación, instalación, lectura; smoke CI 70 giros | Código + gate |
| d | Staging ClickOnce híbrido self-contained x64, inventario de hashes | Código + gate |
| e | POS consume paquetes verificados, activación y validación maestra coherentes | Pendiente |
| f | Distribución HTTPS, clave pública de producción, rotación/revocación/recuperación controlada | Pendiente |
| g | ClickOnce manifiestos, firma, hosting, instalación y actualización en Windows limpio | Pendiente |

4/7 criterios con código, 3 pendientes. No es porcentaje de esfuerzo. 0 nuevas iteraciones principales cerradas en este turno; se corrigió deuda y se avanzaron cuatro subcortes de P5.

## Formato y seguridad
Envelope JSON con payload y signature base64. Firma RSA-PSS SHA256 sobre bytes exactos de payload. Manifest schemaVersion 1, moduleId de 70 giros, version y minimumCoreVersion semver numérico canónico de tres componentes, products con identidad genérica, nombre y unidad. Sin ZIP, rutas arbitrarias, DLL, scripts, precios, códigos de barras ni existencias. Max 4 MB envelope y 10k plantillas. Instalar no habilita giro ni cambia catálogo comercial. Actualización individual por módulo bajo lock, archivo temporal en mismo directorio y rename; mismo manifiesto misma versión es idempotente aun si la firma PSS cambia, conflicto de contenido y downgrade rechazados. Reautenticar al leer. No garantizar rollback ante manipulación de administrador local ni fallo físico de almacenamiento; caché dañada falla cerrada. Recuperación mediante procedimiento explícito futuro. Un lote CLI install-all puede quedar parcialmente instalado (atomicidad por módulo, no por 70). Clave privada no se incluye en paquetes ni repo; herramientas locales de desarrollo deben usar claves sintéticas aisladas. El POS todavía utiliza catálogo embebido: falta inyección de fuente única y UI/autorización de instalación. No distribuir con clave de prueba.

## Comandos
```powershell
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-industry-packages.ps1
pwsh -File scripts/stage-clickonce.ps1 -Version 0.1.0.0
```
Smoke crea claves efímeras temporales, genera los 70 paquetes (los giros sin plantillas son descriptores vacíos), verifica e instala individualmente en caché temporal y borra temporales. Requiere build Release previo. Para publicar paquetes reales, proveer claves por canal seguro y directorio nuevo:
```powershell
dotnet run --project tools/RetailOS.Tools.IndustryPackages -c Release -- build <private-pem> 1.0.0 0.1.0 <new-output-dir>
dotnet run --project tools/RetailOS.Tools.IndustryPackages -c Release -- install <trusted-public-pem> 0.1.0 <package-file> <cache-dir>
dotnet run --project tools/RetailOS.Tools.IndustryPackages -c Release -- inspect <trusted-public-pem> 0.1.0 butchery <cache-dir>
```
Nunca pasar contenido de clave por línea de comandos ni subir PEM privados. Versiones de paquetes y core son independientes.

## ClickOnce
Staging publica WinUI y proceso WinForms en tools, ambos self-contained, verifica PRI y recursos por run-hybrid y genera payload-inventory.json SHA256 fuera del payload. No genera .application ni firma. Microsoft documenta distribución no empaquetada y dotnet-mage para .NET moderno:
- https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/choose-distribution-path
- https://learn.microsoft.com/en-us/visualstudio/deployment/clickonce-security-and-deployment
- https://learn.microsoft.com/en-us/visualstudio/deployment/walkthrough-manually-deploying-a-clickonce-app-no-re-signing-required

Próximo corte: dotnet-mage manifiesto de aplicación con entry point inequívoco WinUI (hay varios EXE), firma Authenticode y manifiesto deployment versionado, HTTPS de confianza, pruebas de actualización/offline y persistencia %LOCALAPPDATA%/RetailOS/Data. WebView2 Evergreen sigue prerequisito; no confundir self-contained .NET con WebView2. No publicar instalador comercial sin certificado y aceptación. No cambiar datos reales.

## Evidencia
- 3fa7779 corrección P4c CI success 46362939713/46362945412.
- 4ae56b8 y 0612db6 commits de pruebas previos a implementación: CI failure; causa no inspeccionada.
- 97cc7c8 codec; 67f79fc store; aa1fec8 CLI/staging; 56d1472 gate smoke/staging. CI final pendiente al redactar. Sin QA local/físico.
- Fuente canónica ASBN TDD consultada: ChicoDotNet/ArquitectoDeSoluciones skills/catalog/asbn-senior-tdd-developer/SKILL.md main. Resto de habilidades no revalidadas.
- Próximo: integrar fuente coherente de catálogos, confianza y publicación; corregir cualquier deuda CI; validar ClickOnce y completar piloto I12.

## SCRUMban
Estado: I12 abierta, PR #32 con P4/P5. Avance: regresión P4 corregida y CI verde; cuatro criterios P5 implementados, pendientes de confirmar CI. Siguiente: P5e–g. Bloqueos: clave de producción, firma, hosting y QA Windows; no publicar a main.

## Evidencia CI de cierre de turno
Codec P5a (97cc7c8): success en 46363068372 y 46363062066. Caché P5b (67f79fc): success en 46363137654 y 46363128974. P5a/b validados por CI; P5c/d pendientes del gate nuevo, 46363373726 y 46363600047 en curso al consultar. 4/7 criterios P5 implementados, 2/7 con CI observado, 3/7 aún sin implementar; no equiparar CI a aceptación final. PR #32 abierto, no main.

## Cierre posterior
PR #32 final d51cf88 CI 46363662297 y 46363656953 success; integrado squash 06c4ba4, CI dev 46364272795 success. P5a–d validados por CI, no QA de instalación. Continuación: [I12-plugin-consumption.md](I12-plugin-consumption.md).
