# I12.P4b/c — Mayoreo automático, vínculo maestro y apertura masiva

## Alcance y criterios
Base dev 5d3d458 (PR #30, CI 46361672788 success). Precio de mayoreo opcional y cantidad mínima en la misma lista que menudeo; al alcanzar el umbral, el resolver usa el precio para toda la línea. Precio positivo <= menudeo, dos decimales y cantidad mínima positiva, entera en pza. Se conserva piso de margen (alta rápida 30%) y política de autorización existente; no se implementa autorización nueva, descuento manual de caja ya existía ni promociones complejas I21. Alta individual con apertura y mayoreo atómica.

Nueva columna nullable MasterTemplateId en CatalogProducts, migración AddMasterAssociation e índice único (TenantId, MasterTemplateId). Primera política: un producto primario por plantilla genérica por tenant; variantes se crean manualmente sin vínculo (se requiere modelo explícito de variantes en un corte posterior). La asociación no depende del SKU editable; se preserva al editar producto y en historial. No se infieren asociaciones históricas. El buscador identifica coincidencia por vínculo o SKU legado; rechazo en persistencia de duplicados. WinUI permite quitar asociación del borrador antes de crear; selección masiva omite plantillas detectadas existentes (búsqueda limitada a 500 registros; guard definitivo en persistencia).

Importación CSV anterior de siete columnas sigue aceptada. Formato extendido exacto:
```csv
sku,nombre,departamento,unidad,codigo,costo,precio,plantilla,existencia,mayoreo,cantidad_mayoreo
LIM-01,Limón,Frutería,kg,,10,20,mx.generic.lemon,3.5,18,2
HB-01,Lápiz,Papelería,pza,,2,5,mx.generic.pencil-hb,12,4,6
```
Datos sintéticos, precios netos MXN. Plantilla, existencia y par mayoreo/cantidad opcionales; vacío/cero de existencia no genera movimiento. Validación previa, autorización RecordInventory si hay apertura; almacén por defecto único para lote, saldo y kárdex/outbox por producto. El lote es atómico con productos, departamentos, precios y existencias; una colisión cancela todo. No actualiza inventario existente. Requiere seleccionar lista de precios; si no existe, crear Menudeo desde alta rápida o listas. Borradores de plantilla incluyen columna de identidad y dejan costo/precio sin inventar.

## Evidencia
- Base integrada: PR #30, SHA 5d3d458, CI 46361672788 success.
- Pruebas nuevas: ac28b8e (contratos de mayoreo y vínculo; CI 46361777031 failure; causa concreta no inspeccionada).
- Implementación af8ef0d; UI a47256f; pruebas de lote 2d3e678; CSV 892f202; detección existentes y prueba de acumulación en POS e71ccf4. CI de candidato pendiente de confirmar al redactar.
- Todos los métodos públicos nuevos explícitos cuentan con XML; gate Roslyn permanece en verify.ps1. No afirmar PASS sin log.
- No SDK/QA físico en esta sesión; no despliegue ni promoción main.

## QA manual (datos sintéticos)
1. Respaldar, actualizar desde dev anterior, iniciar Windows con run-hybrid.ps1; comprobar que migración conserva datos.
2. Seleccionar Frutería y plantilla Limón. SKU LIM-01, costo 10, menudeo 20, mayoreo 18 desde 2 kg, apertura 3.5 kg. Guardar y consultar cantidad 1 y 2. En caja de entrenamiento acumular unidades de una línea y bajar cantidad para verificar repricing.
3. Intentar precio mayor que menudeo o umbral fraccionario para piezas; rechazar. Verificar que descuento o margen insuficiente siga requiriendo autorización.
4. Cambiar SKU desde catálogo (precios quedan sujetos al control de versión existente y pueden requerir nueva regla). Buscar plantilla nuevamente: muestra producto existente. Desactivar giro y comprobar que el producto permanece.
5. Preparar CSV de plantillas nuevas; completar costo, precio y columnas opcionales. Seleccionar lista y previsualizar; confirmar. Verificar saldos, kárdex, precios y que repetir el mismo archivo no duplique stock. Introducir una cantidad fraccionaria de piezas: rechazo de lote completo.
6. Ejecutar verify.ps1, verificar CI y revisar permisos, aislamiento y respaldos.

## Siguientes cortes
P5: paquete declarativo versionado, autenticidad, compatibilidad, descarga/caché/rollback y ClickOnce para escritorio híbrido. P6b: fuentes legítimas y GTIN; modelo explícito de variantes y vínculos históricos autorizados. I13 MultiCaja y especialización. Marketplace multicomercio diferido.

## SCRUMban
Estado: candidato de feature; avance: funcionalidad y pruebas publicadas, CI del corte anterior verde; siguiente: verificar nuevo CI, corregir y continuar P5; bloqueos: aceptación física, fuente GTIN, firma/hosting de ClickOnce y paquetes.

## Evidencia adicional
PR [#32](https://github.com/ChicoDotNet/RetailOS/pull/32), candidato a dev. CI de motor/migración af8ef0d (46361850781) y UI a47256f (46361933167): success observado. Pruebas de lote sin implementación 2d3e678 (46362018434): failure observado, causa no inspeccionada. CI de CSV 892f202, detección e71ccf4 y revisión final todavía en curso al consultar. No promover hasta verificar el HEAD remoto.

## Cierre de regresión
CI 46362471940: XML 316/316; compilación WinUI falló CS0103 en IndustryBatch_Click (catalogService no enlazado) y error XAML secundario WMC9999. Corrección 3fa7779; runs 46362939713 y 46362945412 success. CSV 892f202 también tenía success 46362109171. PR #32 continúa con incrementos P5 apilados para no esperar CI; no se promueve hasta comprobar HEAD.
