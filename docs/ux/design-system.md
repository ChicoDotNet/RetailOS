# UX/CX — contrato de diseño inicial

Principio: hacer que el software poderoso resulte obvio. Referencias Fluent 2, Windows 11, WCAG 2.2 AA para web y accesibilidad equivalente nativa. La marca debe ser propia. No copiar assets de competidores.

## Superficies
| Superficie | Host candidato | Patrón |
|---|---|---|
| Shell, navegación, configuración | WinUI 3 | NavigationView, accesos favoritos y estado |
| Caja, cobro, arqueo, captura masiva | WinForms | MVP pasivo, teclado/tacto, grillas virtualizadas |
| BI, promociones, administración | React/WebView2 | Fluent UI v9, recursos locales, accesibilidad web |
| Portal corporativo | React web | Misma semántica y tokens |
| Pantalla cliente | WebView2 o nativa | Solo carrito/total, sin datos administrativos |

I04 valida interoperabilidad por ventanas/procesos; no se exige embebido WinUI en WinForms sin soporte probado. Mantener foco y lector de pantalla entre hosts. WebView2 no navega orígenes arbitrarios ni expone puente privilegiado; allowlist y mensajes validados.

## Sistema visual
Tokens semánticos compartidos: surface/background, foreground, accent, success, warning, danger, border, focus; claro/oscuro/sistema y alto contraste del SO. Candidatos ASBN cobalt #005EB8, navy #101A2E, graphite #15171C, ivory #F7F3EA; validar contraste antes de congelar. Segoe UI Variable/Segoe UI, escala de texto y espaciado 4/8/12/16/24/32; iconos coherentes con texto cuando ambiguos. Densidad compacta/normal/táctil; objetivos táctiles 44×44 DIP cuando viable. Sin rotación automática de temas durante operación. Estado nunca indicado solo por color.

## Flujo de caja
Abrir turno → buscar/escanear → validar peso/cantidad y precio → cobrar → confirmar commit → ticket. Alternos: suspensión, pago mixto, rechazo, pago incierto, devolución autorizada, impresora sin papel y offline. Siempre mostrar si operación está confirmada o pendiente; no confundir ticket con CFDI. Comandos frecuentes por teclado; objetivo ≤3 pasos para acciones frecuentes, no para toda venta compleja. No perder carrito al cambiar vista. Ctrl+K reservado para paleta de comandos autorizados, shortcuts configurables y visibles.

## Puertas de calidad
Bloqueantes: tarea, claridad, agencia, feedback, prevención, recuperación y accesibilidad; evaluar además eficiencia, consistencia, respuesta, desempeño, jerarquía, acabado, confianza y continuidad. Cada pantalla debe diseñar estados vacío, carga, error, permiso insuficiente, offline, éxito y recuperación. Validar teclado completo, foco visible, contraste, escala 100–200%, Narrator/UI Automation, datos realistas y dispositivos modestos. Medir tiempos de tarea y errores con piloto antes de fijar mejora comercial. Cada PR UX registra reglas ASBN-UX aplicables, resultado y excepciones con dueño; no declarar PASS sin evidencia.
