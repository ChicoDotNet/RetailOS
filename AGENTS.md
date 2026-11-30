# RetailOS — instrucciones de ingeniería

Leer README, docs/engineering/handoff.md, docs/engineering/delivery.md, requisitos, roadmap y decisiones antes de editar. Para continuar desde otro hilo, comprobar primero la rama/PR y el SHA actual del remoto, luego actualizar handoff en el mismo turno. El propietario ha seleccionado ASBN TDD como método; consultar la fuente canónica [ArquitectoDeSoluciones](https://github.com/ChicoDotNet/ArquitectoDeSoluciones) (sin copiar su catálogo). Seleccionar habilidades pertinentes: diseño, Senior TDD, SCRUMban, UX/CX para interfaces, WinForms para desktop, DevOps para CI y las específicas de tecnologías modificadas. Registrar fuentes y desviaciones en PR. Las reglas específicas de otros productos no se trasladan a RetailOS.

- Cambios pequeños; RED → GREEN → REFACTOR para comportamiento nuevo; replay de contratos para migración.
- WinForms MVP (vistas pasivas); reglas en dominio/aplicación; no EF en vistas ni API pública.
- Offline first; identidad de tenant y sucursal desde el inicio; no duplicar ventas ni sobrescribir existencias.
- Solo datos sintéticos en repositorio público; no secretos, CFDI reales, PII ni capturas sensibles.
- Crear features/<rama> desde dev; PR squash a dev; versión estable mediante PR squash dev → main. No hacer force-push a ramas compartidas sin autorización.
- Pruebas significativas, cobertura por componente ≥44%, ideal >72.8%; nunca declarar PASS si no se observó.
- Cierre SCRUMban de cuatro preguntas; revisión cada cinco iteraciones. No confundir progreso con código generado.
- Todo método o constructor público explícito y método de interfaz (incluidas pruebas) debe tener comentario XML significativo, con <summary> o <inheritdoc/>. Documentar unidades, permisos, efectos, excepciones y garantías cuando sean relevantes. Los miembros sintetizados por el compilador no están sujetos a este gate.
- Ejecutar `dotnet run --project tools/RetailOS.Tools.XmlDocs -c Release -- .` y mantener el gate en verify.ps1; no desactivar para ocultar fallos.
- Cada turno puede abarcar varias iteraciones. CI incremental no bloquea desarrollo independiente, pero se conserva evidencia y se corrigen fallos antes de promover a main.
- Usar conectores GitHub disponibles para operaciones remotas; no improvisar credenciales.

- Al inicio y cierre de cada turno informar iteraciones principales recorridas/en curso/pendientes (I01–I48, I00 documental excluida), delta del turno y subincrementos entregados vs verificados. No equiparar líneas, commits, pruebas o porcentaje nominal con esfuerzo/aceptación; indicar si cambió el alcance. Mantener registro en handoff.
