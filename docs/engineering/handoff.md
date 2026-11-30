# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- RetailOS .NET 11, WinUI + WinForms, SQLite offline-first. PR #35 final 2ad925f CI 46369775850/46369769032 success; integrado dev 2d0e76a. I13a–f automatizado: Branch Service, pairing/revocación, concurrencia, DPAPI y POS Local/Sucursal; QA LAN HTTPS físico todavía pendiente. No compartir SQLite por red.
- I12 sigue abierta por P5f/g producción, P6b catálogo/GTIN y aceptación piloto física.
- Rama activa de desarrollo funcional: features/i14-advanced-purchasing (partió de b30bb59 y debe reconciliarse con dev 2d0e76a antes de integrar). I14a proveedores alternativos/preferido/historial; I14b cuentas por pagar/pagos/conciliación; I14c devoluciones a proveedor/recepciones. Corte 7f01264 CI success valida backend/migraciones a–c y UI de a/b; e81b83f success valida consulta de recepciones; UI de devolución posterior pendiente de CI.
- No CFDI/impuestos en I14 actual, no pagos reales, no main. XML gate activo y migraciones no suprimen PendingModelChanges.

## Medición por turno
Inicio: 11/48 principales recorridas, 37 por cerrar; I12/I13 abiertas; I13e/f en desarrollo. En este turno I13e/f quedó CI verde e integrado a dev, y se abrió I14 con tres subcortes funcionales. Cierre nominal sigue 11/48 porque I12/I13 mantienen aceptación física pendiente; frontera de desarrollo alcanzó I14. I14: 3/6 subcortes con backend implementado; a–c backend CI verde en 7f01264, UI c pendiente. No equiparar subcortes o CI a aceptación principal.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Verificar CI HEAD I14, corregir UI receipt/return; reconciliar I14 sobre dev 2d0e76a sin perder I13 y abrir PR a dev. |
| 2 | I14d requisiciones/RFQ/comparativo y luego I14e recurrencia/sugerencias/evaluación/costos adicionales. |
| 3 | En paralelo QA I13 LAN HTTPS real (dos equipos, certificado, caída/reconexión, servicio/firewall) e I12 P5f/g/ClickOnce. |
| 4 | I14f CFDI/XML solo con alcance fiscal verificado; no inventar impuestos. |
| 5 | I15 kárdex/valuación PEPS-promedio; después I16 caducidad/FEFO y I17 despiece. Marketplace multicomercio diferido. |

## Comandos
```powershell
git fetch origin
git switch features/i14-advanced-purchasing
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
