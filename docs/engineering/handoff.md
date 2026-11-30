# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- ChicoDotNet/RetailOS, .NET SDK 11.0.100, WinUI + WinForms híbrido, SQLite local. dev 06c4ba4: squash PR #32, CI 46364272795 success. P4b/c, P5a–d integrados; final anterior 46363662297/46363656953 success.
- Rama activa features/i12-plugin-consumption: P5e fuente coherente, instalación autorizada y conservación comercial (cf4d8ca, 4d1303e, 81275bf; CI 46364394867/46364514183/46364609097 success). P5f parcial HTTPS y configuración pública (bf9f5ad, d94fdaf, 6430c86); P5g parcial script firma (1be3212). CI HEAD pendiente de observar. Consultar PR por rama.
- POS usa paquete verificado por giro cuando existe, embebido en ausencia; paquete dañado/conflicto no se acepta. Sin clave configurada solo catálogo embebido. Selección por sucursal, caché local de instalación fuera de SQLite; no modificar datos comerciales. 201 plantillas integradas, 70 giros. No hosting, clave/certificado de producción, firma ejecutada, rotación, revocación, recuperación, QA físico ni main.
- Iteración vigente docs/iterations/I12-plugin-consumption.md; consultar I12-package-distribution.md para CLI. XML gate sigue activo.

## Medición por turno
Inicio 11/48 recorridas (22.92%), I12 abierta, 37 por cerrar incluyendo I12; 4/7 P5 con CI. Cierre 11/48, delta 0 principales; P5e validado (+1, 5/7), P5f y P5g parcialmente implementados (+2 parciales, sin contar completos). No medir esfuerzo o aceptación con porcentaje nominal.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Verificar HEAD de rama/PR nuevo, corregir CI y squash a dev según gates. |
| 2 | P5f: provisionar canal HTTPS de pruebas, política de confianza/rotación/revocación/recuperación, validar descargas reales; resolver conflictos compartidos y recuperación de caché. |
| 3 | P5g: dotnet-mage revisado/pinado, certificado autorizado, ejecutar firma, validar instalación/actualización en Windows limpio y preservación de SQLite, hosting solo tras aceptación. |
| 4 | P6b: GTIN autorizados, variantes y catálogo por giro; QA I12 piloto. |
| 5 | I13 MultiCaja y especialización I14–I24; cloud optativo, inteligencia, multisucursal y pedidos directos. Marketplace multicomercio diferido. |

## Comandos
```powershell
git fetch origin
git switch features/i12-plugin-consumption
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-industry-packages.ps1
pwsh -File scripts/stage-clickonce.ps1 -Version 0.1.0.0
pwsh -File scripts/run-hybrid.ps1
```
Ejecutar comandos solo si la rama sigue activa; si ya se integró, partir de dev actualizado según política Git. Proteger datos locales, no subir SQLite reales ni credenciales. No forzar ramas compartidas.



## Evidencia de cierre
PR [#33](https://github.com/ChicoDotNet/RetailOS/pull/33), candidato a dev. Transporte HTTPS bf9f5ad: CI 46364713789 success (compilación/regresión; descarga real no probada). CI de pruebas de transporte/staging d94fdaf, candidato firma 1be3212, normalización 6430c86 y último HEAD pendientes al consultar; verificar checks reales. P5f/g siguen parciales. No promover a main ni publicar.
