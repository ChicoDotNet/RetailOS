# I12.P4 / P6a — Alta inicial y documentación continua

## Alcance
Base dev 35081c4 (PR #29 integrado). Alta rápida opcional de existencia inicial positiva: misma transacción SQLite que departamento, producto, precio Menudeo, almacén por defecto, movimiento Opening, saldo y outbox. Cantidad en unidad de almacén; piezas enteras; cero/vacío no crea movimiento. Permisos ManageCatalog y RecordInventory; identidad/sucursal derivadas de sesión. Colisión de SKU revierte toda el alta. No modifica productos existentes ni genera CFDI. Alta CSV existente no registra existencias aún.

Catálogos: 168 nuevas plantillas, total 201 únicas para cinco giros prioritarios; pollería comparte cortes de pollo. No se inventan GTIN, marcas, precios, costos ni claves fiscales. Los restantes descriptores no son paquetes descargables. Las plantillas son referencias genéricas curadas, no fuentes comerciales verificadas.

## Verificación
- CI de dev tras squash #29: run 46356362133 success.
- Commit de pruebas de apertura 4db1abc: run 46356454691 failure (detalle no inspeccionado, no afirmar RED semántico).
- Implementación bcbd433: run 46356521512 success, incluye nuevas pruebas de apertura y rechazo de piezas fraccionarias.
- Documentación de producción: runs 46356607268, 46356664290, 46356733613, 46356798261, 46356857053 success.
- Gate XML 0dc3360: run 46357037536 failure; 307/309 métodos explícitos documentados. Detectó dos faltantes en tests; corregidos en fba6abd. Resultado posterior pendiente de observar.
- Catálogo ampliado a784e7a: ejecución 46357169748 failure; no declarar validación hasta inspeccionar resultado posterior con corrección XML.
- QA interactivo, físico y uso real no realizados en esta sesión; no promover a main.

## QA manual
1. En Windows, usar datos sintéticos y respaldar antes de probar. Ejecutar scripts/run-hybrid.ps1.
2. Iniciar sesión propietario, Catálogo > Alta rápida > Configurar giros. Seleccionar cinco giros y verificar 201 plantillas, sin alta automática.
3. Elegir Limón; costo 15, precio 25, existencia inicial 3.75 kg; confirmar alta; revisar catálogo, precio, inventario y kárdex Opening.
4. Repetir SKU con cantidad distinta: debe rechazarse y conservar 3.75 kg. Probar lápiz con .5 piezas y cantidad negativa: rechazar sin crear producto.
5. Probar alta con 0 y vacía: producto y precio sin movimiento. Reiniciar, comprobar persistencia. Abrir caja de entrenamiento, consultar y probar venta con datos sintéticos. Validar stock.
6. Verificar selección masiva CSV y que desactivar un giro no borra el catálogo comercial.
7. Ejecutar `pwsh -File scripts/verify.ps1` y revisar CI del SHA final.

## Deuda y siguientes cortes
Mayoreo/umbral y descuentos en alta asistida; importación inicial masiva con transacción e idempotencia; relación persistente maestro-producto y detección de existentes sin depender de SKU editable (definir semántica de variantes); paquetes versionados con firma, ClickOnce híbrido; catálogo de marcas/GTIN de fuentes autorizadas; MultiCaja y especialización. Marketplace multicomercio/driver fuera del foco inmediato.

## SCRUMban
Estado: candidato feature; avance demostrable: alta atómica validada en CI del commit bcbd433, ampliación de catálogo y gate XML en código. Próximo resultado: mayoreo, asociación maestro y apertura masiva. Bloqueos: CI final y QA físico; no SDK local en sesión; fuentes GTIN y empaque comercial pendientes.

## Cierre posterior
PR #30 integrado a dev por squash 5d3d458. CI final del candidato: 46357432720 y 46357411757 success; CI del integrado 46361672788 success. La corrección XML 46357229842 success. Continuar en I12-pricing-and-master.md. QA físico todavía pendiente.
