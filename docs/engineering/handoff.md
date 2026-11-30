# Continuidad de RetailOS — punto de entrada para otro hilo

Actualización: 29/30 noviembre 2026 (México/UTC). Este archivo es una bitácora de continuidad, no sustituye consultar el remoto ni la evidencia CI.

## Cómo retomar
1. Leer AGENTS.md, README.md, este archivo, delivery.md, product/vision.md, roadmap.md y la iteración vigente.
2. Consultar GitHub: dev, rama activa, PR, checks y logs; comprobar el SHA antes de modificar. No confiar en la memoria del chat como fuente de estado.
3. Si el candidato está verde y cumple gates de integración, revisar y squash a dev; no promover a main sin aceptación. Si falla, identificar y corregir en feature mientras se avanza con cortes independientes.
4. Escribir pruebas y XML junto con comportamiento nuevo; actualizar este archivo y la documentación de iteración en el mismo turno. Registrar resultados observados, no estimaciones de PASS.

## Estado comprobado
- Repositorio ChicoDotNet/RetailOS; stack .NET SDK 11.0.100, WinUI + WinForms híbrido, SQLite EF Core offline-first. No usar con ventas reales hasta validar piloto/fiscal.
- dev 35081c4: squash de PR #29; run 46356362133 success. Contiene 70 giros gratuitos seleccionables, configuración persistente por sucursal, catálogo 33 genérico y alta/CSV asistidos.
- Rama activa features/i12-inventory-onboarding; incluye bcbd433 (alta rápida con existencia inicial atómica, CI 46356521512 success), a784e7a (201 plantillas genéricas), 0dc3360 (gate XML; detectó 2 faltantes), fba6abd (corrige ambos). Consultar PR abierto por rama y HEAD actual; CI final todavía no confirmado en el momento de redactar.
- No despliegue comercial, QA físico ni promoción a main en este turno. El gate XML analiza métodos/constructores públicos explícitos e interfaces en src, tests y tools, no miembros sintetizados; no garantiza calidad semántica del comentario.
- Iteraciones detalladas: docs/iterations/I12-plugins-foundation.md e I12-inventory-onboarding.md.

## Decisiones vigentes del propietario
POS local y 70 plugins comerciales gratuitos. Nube opcional monetizada: respaldos, inteligencia comercial y automatización, multisucursal y pedidos propios. Marketplace multicomercio, pago dividido y red de reparto diferidos. Instalar mediante ClickOnce y distribuir plugins de datos independientemente, sin sobrescribir inventario ni precios. Avanzar múltiples incrementos por turno, CI incremental sin esperar cada ejecución; conservar gates y corregir regresiones observadas. Documentación siempre actualizada y comentarios XML de métodos públicos.

## Orden de trabajo recomendado
| Orden | Resultado verificable |
|---|---|
| 1 | Confirmar CI final, revisar XML gate y corregir regresiones; integrar candidato a dev. |
| 2 | Alta rápida de precio de mayoreo con cantidad mínima y descuento; comprobar precedencia y márgenes con precios reales. |
| 3 | Asociación persistente maestro-producto y detección de duplicados (genéricos pueden tener variantes); apertura masiva de inventario sin sobrescribir. |
| 4 | Paquetes declarativos y versionados, fuente autorizada de catálogo/GTIN, ClickOnce híbrido y actualización sin pérdida de datos. |
| 5 | I13 MultiCaja y especialización (compras, kárdex, caducidad, despiece); continuar I14–I24. |
| 6 | Cloud opcional, sincronización, inteligencia, multisucursal; posteriormente tienda propia/pedidos. |
| Diferido | Marketplace multicomercio y reparto tipo Rappi/Uber Eats. |

## Comandos
```powershell
git fetch origin
git switch features/i12-inventory-onboarding
git pull --ff-only
dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .
pwsh -File scripts/verify.ps1
pwsh -File scripts/run-hybrid.ps1
```
Ejecutar comandos solo si la rama sigue activa; si ya se integró, partir de dev actualizado según política Git. Proteger datos locales, no subir SQLite reales ni credenciales. No forzar ramas compartidas.
