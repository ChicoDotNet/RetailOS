# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- Repositorio ChicoDotNet/RetailOS; .NET SDK 11.0.100, WinUI + WinForms híbrido, SQLite local. dev 5d3d458 (PR #30, CI 46361672788 success).
- PR #32 abierto, rama features/i12-pricing-and-master. P4b/c mayoreo, vínculo maestro y apertura masiva; error WinUI CS0103 detectado en 46362471940, corregido 3fa7779, CI 46362939713/46362945412 success. No integrar sin verificar HEAD.
- P5a/b codec RSA-PSS SHA256 y caché local autenticada; P5c CLI genera 70 paquetes de datos (algunos vacíos); P5d staging híbrido self-contained y hashes. Commits 97cc7c8, 67f79fc, aa1fec8, 56d1472; CI final pendiente. Iteración vigente docs/iterations/I12-package-distribution.md.
- POS aún usa catálogo embebido, sin UI de activación descargable; no claves de producción, HTTPS, .application firmado, QA físico ni main. Versiones de paquetes independientes del core; no sobreescribir SQLite.
- Gate XML anterior 316/316; nuevos métodos con XML, revisar nuevo HEAD.

## Medición por turno
Inicio: 11/48 iteraciones principales recorridas (22.92%), I12 en curso, 36 posteriores. Cierre: 11/48, delta 0 principal; corrección de P4c validada y 4/7 criterios P5 con implementación candidata. Restan P5e–g, aceptación I12 y 36 posteriores; 37 principales por cerrar incluyendo I12. Los porcentajes nominales no miden esfuerzo ni aceptación.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Comprobar HEAD/CI de PR #32, corregir regresiones y squash a dev según gates. |
| 2 | P5e: fuente única de plantillas verificadas, UI autorizada, búsqueda y alta/CSV coherentes; conservar vínculos históricos y catálogo embebido si no hay paquete. |
| 3 | P5f: HTTPS, confianza de producción y rotación/revocación/recuperación explícita. |
| 4 | P5g: dotnet-mage, manifiestos ClickOnce firmados, hosting y clean Windows install/update/offline con SQLite preservado. |
| 5 | P6b GTIN autorizados, variantes; QA piloto I12; I13 MultiCaja y especialización I14–I24. |
| 6 | Cloud optativo, inteligencia, multisucursal, pedidos directos; marketplace multicomercio diferido. |

## Comandos
```powershell
git fetch origin
git switch features/i12-pricing-and-master
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-industry-packages.ps1
pwsh -File scripts/stage-clickonce.ps1 -Version 0.1.0.0
pwsh -File scripts/run-hybrid.ps1
```
Ejecutar comandos solo si la rama sigue activa; si ya se integró, partir de dev actualizado según política Git. Proteger datos locales, no subir SQLite reales ni credenciales. No forzar ramas compartidas.


## Evidencia CI de cierre de turno
Codec P5a (97cc7c8): success en 46363068372 y 46363062066. Caché P5b (67f79fc): success en 46363137654 y 46363128974. P5a/b validados por CI; P5c/d pendientes del gate nuevo, 46363373726 y 46363600047 en curso al consultar. 4/7 criterios P5 implementados, 2/7 con CI observado, 3/7 aún sin implementar; no equiparar CI a aceptación final. PR #32 abierto, no main.
