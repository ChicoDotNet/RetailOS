# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- Repositorio ChicoDotNet/RetailOS; .NET SDK 11.0.100, WinUI + WinForms híbrido, SQLite EF Core offline-first. POS de entrenamiento; no ventas reales hasta aceptación y revisión fiscal.
- dev 5d3d458: squash PR #30, CI 46361672788 success. PR #29 y #30 integrados; 70 giros gratuitos, configuración por sucursal, 201 plantillas, alta rápida atómica e XML gate validados.
- Rama activa features/i12-pricing-and-master: af8ef0d motor de mayoreo y asociación; a47256f UI; 892f202 CSV extendido con apertura y mayoreo por fila; e71ccf4 detecta existentes y prueba caja. Consultar PR abierto por rama y HEAD actual. CI del candidato pendiente de observar; commit de pruebas ac28b8e falló, motivo no inspeccionado.
- Política inicial de asociación: un producto primario por tenant/plantilla; variantes manuales sin vínculo, no backfill automático. Los descuentos manuales conservan autorización previa.
- Iteración vigente: docs/iterations/I12-pricing-and-master.md; historial en I12-inventory-onboarding.md e I12-plugins-foundation.md. Sin QA físico, publicación comercial o promoción main.
- Gate XML del PR anterior confirmado por CI; miembros sintetizados excluidos, semántica requiere revisión.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Verificar CI del candidato, corregir regresiones y squash a dev según gates. |
| 2 | P5: manifiestos declarativos, validación de paquetes de datos, firma, versión, compatibilidad y rollback. |
| 3 | ClickOnce híbrido Windows x64; publicar y actualizar conservando SQLite; firma/hosting autorizados. |
| 4 | P6b: catálogos/GTIN autorizados, variantes y vinculación histórica explícita; QA de apertura masiva. |
| 5 | I13 MultiCaja, compras, kárdex, caducidad y despiece; seguir I14–I24. |
| 6 | Cloud opcional, sincronización, inteligencia, multisucursal y pedidos directos. |
| Diferido | Marketplace multicomercio y reparto estilo Rappi/Uber Eats. |

## Comandos
```powershell
git fetch origin
git switch features/i12-pricing-and-master
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/run-hybrid.ps1
```
Ejecutar comandos solo si la rama sigue activa; si ya se integró, partir de dev actualizado según política Git. Proteger datos locales, no subir SQLite reales ni credenciales. No forzar ramas compartidas.

## Evidencia adicional
PR [#32](https://github.com/ChicoDotNet/RetailOS/pull/32), candidato a dev. CI de motor/migración af8ef0d (46361850781) y UI a47256f (46361933167): success observado. Pruebas de lote sin implementación 2d3e678 (46362018434): failure observado, causa no inspeccionada. CI de CSV 892f202, detección e71ccf4 y revisión final todavía en curso al consultar. No promover hasta verificar el HEAD remoto.
