# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- RetailOS .NET 11, WinUI + WinForms, SQLite offline-first. PR #34 final 7567abd CI 46366334949/46366328737 success; integrado dev b30bb59. I13a–d validados por CI, QA físico pendiente.
- Rama activa features/i13-branch-service desde b30bb59. Schema identidad v3: pairing y terminales; BranchAccessService liga terminal+usuario a caja; RetailOS.BranchService API LAN interna; WinUI genera/revoca pairing; smoke/staging y prueba concurrente agregados. HEAD actual consultar remoto/PR; CI en curso al redactar.
- Branch Service: HTTP solo loopback por defecto; LAN exige opt-in + HTTPS. No configura cert/firewall/servicio. BranchServiceClient + DPAPI y selector POS Local/Sucursal implementados; PosSession usa backend común SQLite/HTTP. Devoluciones remotas fuera de I13; CI final del HEAD pendiente. Nunca compartir SQLite por red. API sigue entrenamiento.
- I12 sigue abierta por P5f/g, catálogo/GTIN y aceptación piloto. I13e validado por CI de cortes 5763bf6/8223068/5803448; I13f parcial: concurrencia también incluida en esos verdes, cliente HTTP/DPAPI pendiente de CI y conexión al POS. XML gate activo. No main ni ventas reales.

## Medición por turno
Inicio: 11/48 principales, 37 por cerrar; I12/I13 abiertas, I13a–d 4/6 implementados con CI final del PR #34 pendiente al inicio. Durante turno: PR #34 confirmado verde e integrado; I13e implementado candidato y I13f ampliado parcialmente (pairing/revocación + concurrencia). Cierre definitivo depende de CI del HEAD; no sumar I13 al numerador hasta LAN/cliente/QA.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Revisar CI HEAD I13 branch service; corregir build/concurrencia/smoke y squash a dev. |
| 2 | I13f: confirmar CI POS remoto + smoke end-to-end; probar LAN HTTPS real, caída/reconexión y dos equipos. |
| 3 | QA LAN real con HTTPS/certificado confiable, dos equipos, concurrencia y fallos; Windows Service/firewall controlados. |
| 4 | En paralelo I12 P5f/g confianza/ClickOnce, P6b GTIN/variantes y aceptación piloto. |
| 5 | Tras I13, I14 compras avanzadas, I15 valuación, I16 caducidad/FEFO, I17 despiece. Marketplace multicomercio diferido. |

## Comandos
```powershell
git fetch origin
git switch features/i13-branch-service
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
