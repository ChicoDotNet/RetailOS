# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- ChicoDotNet/RetailOS, .NET SDK 11.0.100, WinUI + WinForms, SQLite local. dev 7224958 squash PR #33; candidato 341292d CI 46365284950/46365278227 success, CI dev 46365918771 pendiente al redactar. P5a–e validados; P5f/g parciales, no infraestructura ni firma/QA física.
- I13 rama activa features/i13-multicaja-integration desde 7224958; 57ceb78 registro/selección y venta, 4202ed5 migración y consulta consolidada. CI en curso. Rama inicial features/i13-multicaja quedó como evidencia, no usar para continuar. Consultar PR por rama y HEAD.
- Cajas lógicas en una instalación local: identidad v2 conserva CAJA-01 GUID anterior; propietario registra, POS autentica a caja, turnos/recibos separados, stock compartido, ViewReports consulta. No servicio LAN, enrolamiento físico ni exclusividad distribuida; no compartir SQLite por red.
- Iteración vigente docs/iterations/I13-multicaja.md; pendientes I12 en I12-plugin-consumption.md. XML gate activo. No main, ventas reales, hosting ni QA físico.

## Medición por turno
Inicio: 11/48 principales (22.92%), 37 por cerrar; I12 abierta, I13 por iniciar, P5 5/7. Cierre: 11/48, 37 por cerrar, I12/I13 abiertas, 35 posteriores; I13 4/6 criterios con código, CI pendiente, delta +4 candidatos y 0 principales. P5 permanece 5/7, PR #33 integrado. No equiparar criterio a esfuerzo ni aceptación.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Revisar HEAD/CI de I13, corregir y squash según gates. |
| 2 | I13e/f servicio local autenticado, enrolamiento de terminal, concurrencia y recuperación; no SQLite en red. |
| 3 | En paralelo P5f/g confianza/rotación/recuperación, certificado, hosting y ClickOnce clean Windows QA. |
| 4 | P6b GTIN autorizados, variantes; aceptación piloto I12. |
| 5 | I14 compras avanzadas, I15 kárdex, I16 caducidad, I17 despiece; luego roadmap. Marketplace multicomercio diferido. |

## Comandos
```powershell
git fetch origin
git switch features/i13-multicaja-integration
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/test-industry-packages.ps1
pwsh -File scripts/stage-clickonce.ps1 -Version 0.1.0.0
pwsh -File scripts/run-hybrid.ps1
```
Ejecutar comandos solo si la rama sigue activa; si ya se integró, partir de dev actualizado según política Git. Proteger datos locales, no subir SQLite reales ni credenciales. No forzar ramas compartidas.




## Evidencia de cierre del turno
PR [#34](https://github.com/ChicoDotNet/RetailOS/pull/34) abierto. Rama inicial: registro/sesión efc3eeb CI 46365784501 success; UI y venta secuencial de dos cajas 5aefbe4 CI 46365878713 success. I13b/c con evidencia CI en rama inicial; I13a registro validado pero replay de migración v1 pendiente de CI, I13d consulta pendiente de CI. 4/6 implementados, 2/6 criterios completos con CI observado en rama inicial (no aceptación); regresión combinada y HEAD final pendientes. No integrar rama inicial; continuar exclusivamente desde PR #34. No servicio LAN ni venta real.
