# Ingeniería ASBN TDD y entrega

Fuente canónica: [ArquitectoDeSoluciones](https://github.com/ChicoDotNet/ArquitectoDeSoluciones), skills/catalog/asbn-senior-tdd-developer/SKILL.md, blob 19254470a0c32f4a7a07f7357152a4501bba6a28 consultado para I00. También diseño, UX/CX, SCRUMban, WinForms y DevOps. No importar configuraciones de otros productos. Referencias a catálogo interno; si no se tiene acceso, solicitar al mantenedor. No duplicarlo en este repo público.

## Flujo Git
```mermaid
flowchart LR
 F["features/rama"] -->|PR squash| D[dev]
 D -->|PR squash versión estable| M[main]
```
- Crear rama features/iNN-descripcion desde dev actualizado. Commits en inglés, pequeños, vinculados a RF/US y número de iteración.
- Revisar diff, pruebas y permisos; solo squash de feature a dev. Revisar nuevamente el estado integrado de dev antes de PR de promoción dev → main, también squash. No promover versiones con fallos o evidencia requerida desconocida.
- Squash no preserva ancestralidad: después de cada promoción, reconciliar main con dev antes de la siguiente entrega. Propuesta: PR main → dev con merge normal, sin reescribir historia, verificando que no haya cambios inesperados; es excepción de sincronización, no promoción. Requiere confirmar política del propietario antes de ejecutarla. No hacer reset/force-push a dev ni eliminar ramas compartidas.
- Recomendar reglas de protección para dev/main: PR requerido, checks estables, no force push, no borrado, revisiones según equipo. Settings no configurados por I00. No activar auto-merge sin método garantizado.
- Versionado SemVer de artefactos y SHA visible; I00 documental no es release comercial. Cada promoción conserva PR, SHA y evidencia. CI no sustituye aceptación física/fiscal.

## TDD y calidad
Contrato/criterio → RED (fallo significativo) → GREEN mínimo → REFACTOR → pruebas focalizadas y regresión. Para migración: preservar referencia legítima, replay, identificar primera divergencia, explicar, corregir, verificar, repetir y promover; no ajustar el esperado para justificar implementación. Cada test justificado por regla, RF, seguridad o regresión. Cobertura de líneas mínima 44% por componente materialmente testeable, ideal >72.8%; no compensar capa débil con promedio ni tests triviales. Finanzas, permisos, aislamiento y sincronización requieren escenarios de riesgo aunque superen el porcentaje. Reportar cobertura medida, alcance, exclusiones y evidencia; I00 N/A.

| Nivel | Prueba candidata |
|---|---|
| Unidad | MSTest como opción ASBN; xUnit alternativa según I01; dominio, presenters, cálculo |
| Integración | SQLite real, SQL central de prueba, migración, atomicidad, permisos |
| Contrato | OpenAPI, sync versiones, PAC simulado y estados inciertos |
| UI | Playwright web y UI Automation desktop; teclado y accesibilidad |
| Sistema | desconexión, caída durante commit, reenvío, concurrencia, backup/restore, aislamiento |
| Física | báscula, impresora, cajón, terminal, monitores y equipo modesto |
| Fiscal | PAC sandbox y revisión de normativa vigente antes de producción |

CI desde I01: SDK y paquetes fijados, restore/build/test/coverage, análisis y gate estable; Windows runner para desktop, perfiles separados según necesidades; scripts reproducibles locales. Evidencia exacta del SHA, no verde por omisión. No almacenar secretos ni publicar artefactos sensibles. GitHub Actions es candidato de CI/desarrollo; producción y firma se definen, no se presupone despliegue automático.

## Definition of Ready y Done
Ready: historia y beneficio, RF, escenarios dado/cuando/entonces, dependencias, riesgos, alcance y datos de prueba.
Done: código/documentación revisados, pruebas proporcionales observadas, seguridad y UX sin bloqueo, migraciones/rollback cuando aplique, evidencia del SHA, deuda explícita con dueño/fecha, PR a dev; promoción a main solo tras estabilidad. Para documentación: revisión de contenido, IDs, enlaces, ausencia de secretos y diff; no exigir cobertura de código inexistente.

## Cadencia
Standup de cuatro preguntas: estado de ejecución; avance demostrable desde último corte con % del incremento y global estimados; siguiente resultado; bloqueos. Cada cinco I05/I10/.../I45, retrospectiva en docs/reviews/ con “Te felicito por...”, “Puedes mejorar...”, “Deja de...”. Alineación PR: contribución al portafolio digital mediante evidencia publicable y a madurez operativa mediante controles; no inferir resultados del programa de 144 iteraciones. No hacer claims de publicación/adopción solo por commits.

## Cadencia incremental (decisión PO 2026-11-29)
Un turno puede contener múltiples incrementos. No esperar cada ejecución CI para continuar desarrollando cortes independientes o apilados en feature; registrar SHA y deuda de verificación, revisar resultados cuando estén disponibles y corregir regresiones. Mantener pruebas, criterios de aceptación y gates de integración/promoción; no declarar PASS sin evidencia observada.

## Documentación continua (decisión PO)
Actualizar README, requisitos/roadmap cuando cambie alcance, bitácora de iteración y handoff en el mismo turno. Handoff debe distinguir código, CI observado, QA físico y promoción; consignar rama, PR, commits verificables, comandos, restricciones y próximos cortes. Todo método/constructor público explícito y método de interfaz, incluidas pruebas, requiere XML significativo (`<summary>` o `<inheritdoc/>`). Los miembros sintetizados de records/constructores primarios y propiedades no son métodos explícitos. Verificación sintáctica con Roslyn del SDK fijado, sin paquete externo: `dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .`; forma parte de verify.ps1. La comprobación no evalúa la precisión semántica; revisión humana/QA sigue obligatoria.

## Medición de avance por turno (decisión PO)
Reportar inicio y cierre con denominador estable de 48 iteraciones principales (I00 documental aparte). I01–I11 recorridas en desarrollo; I12 piloto todavía abierto por QA físico y ampliaciones P. La cifra nominal 11/48 = 22.92% no equivale a aceptación, cobertura RF ni tiempo de desarrollo. Desglosar subincrementos implementados, CI observado y pendientes, sin sumar subincrementos al numerador de iteraciones principales. Registrar delta principal y subincremental en handoff.
