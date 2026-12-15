# Integración de Diseño gráfico y Plotter

## Uso

En el menú de Diseño quedan dos accesos operativos, **Selección de trabajos** y **Trabajos asignados**. Cada ventana tiene su propio selector **Vista** para cambiar entre Diseño gráfico y Plotter sin cerrarla. Ambas pueden permanecer abiertas, incluso mostrando procesos distintos.

Selección conserva la cola compacta y Trabajos asignados las solapas por responsable. Los filtros, búsqueda, rutas, fechas, prioridades y operaciones utilizan los componentes existentes. El catálogo activo determina a quién se puede asignar, y el historial conserva a los responsables anteriores. La consulta vigente determina a qué proceso pertenece cada folio.

**Enviar al siguiente proceso** conserva sus permisos, validaciones y comportamiento. Plotter mantiene Terminado y Por entregar. Diseño gráfico mantiene los destinos de la versión de referencia. El envío directo desde una orden asignada sigue disponible.

## Integración y reversión

- Rama `mejoras/operacion-plotter`, sobre la revisión de Carlos `e5f545c`. El parche consolidado de esta entrega incluye la mejora de Plotter y su integración definitiva. Sustituye el paquete preliminar `b10dd25`.
- Integrar el commit definitivo indicado en `ARCHIVOS.txt`. Verificar ambos accesos con un folio ficticio en la copia de pruebas. Esta actualización no requiere scripts SQL.
- Para revertir en ADATA, abrir **Abrir Impresos Alvarez - ANTES OPERACION PLOTTER.lnk**, que conserva la compilación estable anterior a esta mejora. En caso de reversión de una publicación, restablecer el cliente anterior y conservar los datos operativos.

## Evidencia y pruebas

Las capturas corresponden a las ventanas reales del entorno aislado. La evidencia contiene el menú y las dos ventanas en cada vista. Cualquier nombre marcado como ficticio procede del catálogo de ensayo.

- Se verificaron los dos accesos operativos del menú. Ambas ventanas permanecieron abiertas y cada selector cambió de proceso seis veces sin cambiar el otro ni abrir una ventana adicional.
- Se compararon los identificadores exactos de los folios del modelo anterior con la corrección en 40 combinaciones de Plotter y 16 de Diseño gráfico. Los diez folios de Plotter preexistentes de la muestra coincidieron en el filtro Todos. No hubo folios duplicados entre la cola y las solapas.
- Con sesión de Diseño y órdenes ficticias de Plotter se comprobó el alta y traslado, la búsqueda por folio y el filtro por tipo, la asignación y reasignación entre Jorge, Giovanni y Mireya, la desasignación, el inicio y la finalización. Se consultó, agregó, editó y copió Ruta, se recuperó al repetir una orden y se comprobó en el PDF regenerado. El tablero reflejó la orden nueva.
- Se confirmó Terminado y Por entregar mediante el botón original. Se probó un envío después de finalizar y otro directamente desde una orden asignada. La comparación de código verificó que la condición y el controlador de envío son idénticos a los de referencia.
- La regresión de Diseño gráfico comprobó asignación, inicio, cierre y destinos vigentes. El recorrido de servicios por Impresión, Mili y Terminado mantuvo el historial hasta Recepción, donde se comprobó la entrega con Reparto.
- Se verificó el arranque de la compilación final con la base habitual de pruebas de ADATA.
- Se confirmó que Giovanni, Jorge y Mireya son los tres diseñadores activos del catálogo habitual de pruebas de ADATA.
- La regresión de interfaz confirmó el refresco del tablero, la entrada y salida de Vista TV y la reasignación sin pérdida del historial tras la baja de un diseñador ficticio.

Quedan pendientes la prueba física de impresión y la simultaneidad desde dos computadoras.
