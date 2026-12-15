# Operación de Plotter

## Alcance

La rama `mejoras/operacion-plotter` parte de `e5f545c`, revisión de Carlos en `origin/main`. Desde el menú de Diseño se abren dos ventanas de Plotter que pueden permanecer abiertas simultáneamente. Selección muestra la cola en filas compactas y Trabajos asignados reúne los folios en solapas por responsable. Las personas elegibles se toman del catálogo activo. Una orden ya asignada conserva a su responsable aunque este se desactive.

Ambas ventanas reutilizan los filtros, semáforos, búsqueda, detalle, historial, reimpresión y edición de Ruta. La consulta original determina si el folio pertenece a Plotter o a Diseño gráfico. El filtro de estado permite recuperar históricos y trabajos terminados. El envío existente conserva los permisos y sus dos destinos, Terminado y Por entregar.

## Integración y reversión

1. Revisar las diferencias de la rama, incorporar el commit aprobado y publicar el cliente mediante el procedimiento habitual. Esta actualización se integra por encima de la entrega previa de Diseño y Recepción.
2. Validar el menú y las dos ventanas de Plotter con un folio de ensayo. No hay scripts SQL para esta entrega.
3. Para revertir, restablecer la compilación anterior del cliente. Al revertir la rama, conservar las órdenes, tiempos, responsables y rutas guardados por la operación habitual.

## Pruebas y limitaciones

- Release compila en ADATA. Se comparó la lista exacta de folios del modelo anterior con la unión de las dos ventanas nuevas en 40 combinaciones de estado y clasificación de Plotter. Los seis folios preexistentes de la muestra coinciden en el filtro Todos, sin duplicados. Las 16 combinaciones de las ventanas de Diseño gráfico también coinciden.
- En la copia aislada se crearon dos órdenes LONA/VINIL. Se comprobó el envío por la operación existente de Recepción y por la acción de traslado de Seguimiento, junto con la aparición en la cola y el tablero.
- En los controles de las ventanas reales se comprobó búsqueda y filtro por clasificación, selección, asignación, desasignación, reasignación entre Jorge, Giovanni y Mireya, inicio, finalización y actualización de ambas ventanas. Se guardó, copió y editó una ruta, se recuperó al repetir la orden y se comprobó en el PDF regenerado.
- Desde los controles originales se confirmaron Terminado y Por entregar. El primer recorrido conservó el folio y la ruta; el segundo confirmó que un trabajo asignado puede enviarse directamente. La comprobación del código constató que la condición y el controlador del botón de envío son idénticos a los de referencia.
- Las capturas del modelo anterior y ambas ventanas nuevas están en la evidencia de ADATA. Los nombres adicionales identificados como ficticios en las capturas pertenecen al catálogo aislado de ensayo.
- La regresión funcional de Diseño gráfico incluyó asignación, inicio, finalización y envío. Se confirmó el recorrido de Impresión a Mili, Terminado y Por entregar a nivel de servicios, su historial y una entrega desde Recepción. La compilación preparada para el acceso habitual de ADATA abrió el inicio de sesión aislado.
- Queda pendiente la simultaneidad desde dos computadoras y la impresión física.
