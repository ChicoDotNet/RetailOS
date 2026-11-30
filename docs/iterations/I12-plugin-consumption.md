# I12.P5e–g — Consumo de catálogos, HTTPS y firma candidata
## Baseline
PR #32 final d51cf88: CI 46363662297 y 46363656953 success. Squash dev 06c4ba4; CI 46364272795 success. P5a–d validados, I12 aún abierta: 11/48 principales recorridas (22.92% nominal), 37 por cerrar contando I12.
## P5e
IIndustryCatalogSource, EmbeddedIndustryCatalogSource, InstalledIndustryCatalogSource, IndustryCatalogSnapshot y DepartmentFor. Paquete verificado sustituye plantillas del giro, ausencia conserva embebidas. Compartidos idénticos se deduplican, conflicto de contenido rechaza snapshot; paquete corrupto falla cerrado. Instalación desde archivo local por propietario/encargado mediante ManageCatalog; cajero denegado. La selección por sucursal no cambia al instalar. Alta/CSV en WinUI usan la misma fuente y selección vigente; revalidación al guardar. Headless sin repo de selección conserva compatibilidad de catálogo global embebido. Sin vínculo, alta manual no necesita selección. Actualizar paquete no modifica productos, precio, saldo, historial ni asociación maestra existentes; retirar plantilla impide nuevas altas asociadas, no elimina las anteriores. Los datos de paquetes son por instalación Windows, selección por tenant/sucursal. La fuente lee por módulo, no existe snapshot transaccional simultáneo de todos los archivos si otro proceso actualiza la caché; conflicto se rechaza y la importación revalida. Actualizaciones de definiciones compartidas deben coordinarse. La búsqueda masiva de existentes permanece limitada a 500 coincidencias; guard de duplicados en BD definitivo.
## P5f parcial
Descarga manual de un giro desde directorio HTTPS provisionado por el editor; cliente de producción sin cookies/redirecciones, 30 segundos, 4 MB, código 200, URI exacta, verificación RSA-PSS/identidad antes de instalar. Configuración pública junto al binario: publisher-public.spki (PEM SPKI RSA >=2048), publisher-catalog-url.txt (HTTPS terminado en /). Caché en %LOCALAPPDATA%/RetailOS/Plugins. Sin clave se conserva embebido y no instala paquetes. No se acepta clave de archivo de paquete ni URL arbitraria en la interfaz. Se requiere reiniciar para cambios de confianza. No hay hosting, clave de producción, revocación, rotación ni recuperación de caché dañada implementada; no confiar en administrador local hostil. No se ha hecho una descarga real.
## P5g parcial
Microsoft recomienda dotnet-mage para .NET moderno; launcher requerido según https://github.com/dotnet/deployment-tools/blob/main/docs/dotnet-mage/README.md y https://learn.microsoft.com/en-us/visualstudio/deployment/walkthrough-manually-deploying-a-clickonce-application. stage-clickonce acepta configuración pública opcional y genera inventario SHA-256. normalize-public-key valida/normaliza sin exportar privados. build-clickonce-manifests.ps1 revisa hashes del staging, copia a carpeta nueva, añade launcher apuntando a WinUI, verifica selección de Launcher.exe, firma/verifica manifiesto app y deployment con thumbprint de certificado CurrentUser/My y URL HTTPS explícita. Script candidato, no ejecutado con certificado ni dotnet-mage en esta sesión; compatibilidad del launcher, arquitectura, firma, actualizaciones y preservación de SQLite requieren prueba Windows. No publica nada; WebView2 Evergreen sigue prerequisito. No subir claves privadas ni archivos de usuario.
## QA y comandos
```powershell
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-industry-packages.ps1
pwsh -File scripts/run-hybrid.ps1
```
Sin confianza configurada se puede probar el catálogo embebido. En ambiente sintético con clave de prueba aislada, generar paquetes usando CLI documentada en I12-package-distribution.md; colocar solo clave pública normalizada junto al binario de prueba (reiniciar); probar instalación desde archivo y selección de giro. No distribuir claves de prueba. Comprobar paquete nuevo, firma alterada, repetición, downgrade, cajero denegado, alta individual y CSV, actualización que retira plantilla y conservación de precio/existencia. Probar sin Internet y con directorio HTTPS de prueba, redirección, respuesta sobredimensionada, identidad incorrecta. Para candidato ClickOnce, usar certificado del editor ya instalado y dotnet-mage revisado/pinado en ambiente de firma:
```powershell
pwsh -File scripts/stage-clickonce.ps1 -Version 0.1.0.1 -PublisherPublicKeyPath $publicKeyPath -PublisherCatalogUrl $catalogUrl
pwsh -File scripts/build-clickonce-manifests.ps1 -Version 0.1.0.1 -Publisher $publisherName -CertificateThumbprint $thumbprint -DeploymentUrl $deploymentUrl
```
Variables deben corresponder a infraestructura autorizada real; no ejecutar firma/hosting en producción sin revisión. Instalar en Windows limpio x64 con WebView2, probar versión posterior, abrir POS híbrido, mantener identidad, SQLite y caché, verificar rollback/recuperación y venta de entrenamiento offline. El directorio de salida no es release aceptado.
## Evidencia
- 6161c86 pruebas previas CI failure 46364330845; causa no inspeccionada.
- cf4d8ca fuente y pruebas: 46364394867 success.
- 4d1303e UI e instalación: 46364514183 success.
- 81275bf integración real SQLite, autorización, actualización y preservación: 46364609097 success.
- bf9f5ad transporte; d94fdaf pruebas y staging; 1be3212 candidato firma; 6430c86 normalización managed CLI. CI final pendiente al redactar; prueba de firma física no ejecutada. Todos métodos públicos nuevos tienen XML, gate permanece.
- Fuente canónica ASBN TDD consultada en turno previo; en este se aplicó AGENTS/handoff, no revalidación completa de habilidades.
## Balance y SCRUMban
Inicio 4/7 P5 validados; cierre 5/7 criterios con código y CI observado, dos restantes parcialmente implementados (P5f/g), no declararlos completos. 11/48 principales al inicio y cierre, delta 0; +1 subcriterio validado y dos avances parciales. Siguiente: revisar CI final, terminar P5f/g, QA piloto, P6b catálogo/GTIN y I13 MultiCaja. Bloqueos: certificado/hosting/clave de producción, rotación y recuperación, QA físico. Sin main ni despliegue real.

## Evidencia de cierre
PR [#33](https://github.com/ChicoDotNet/RetailOS/pull/33), candidato a dev. Transporte HTTPS bf9f5ad: CI 46364713789 success (compilación/regresión; descarga real no probada). CI de pruebas de transporte/staging d94fdaf, candidato firma 1be3212, normalización 6430c86 y último HEAD pendientes al consultar; verificar checks reales. P5f/g siguen parciales. No promover a main ni publicar.

## Cierre posterior
PR #33 integrado squash 7224958; candidato 341292d CI 46365284950/46365278227 success, pruebas de transporte y preparación 6430c86/1be3212/d94fdaf success. CI integrado dev 46365918771 en curso al consultar. P5f/g siguen parciales; QA/infraestructura no ejecutados. PO aprueba I13 en paralelo.
