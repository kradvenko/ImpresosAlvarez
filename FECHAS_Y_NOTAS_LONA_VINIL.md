# Fechas de entrega y descripciones de notas LONA/VINIL

Rama `mejoras/fechas-y-notas-lona-vinil`, base `a49029c`, revisión de Carlos en GitHub.

## Cambios

- Las dos ventanas operativas de Diseño gráfico y Plotter incluyen un calendario compacto junto a Ruta. El botón Guardar fecha modifica la fecha del folio elegido, incluso cuando no existía una fecha comprometida. Reutiliza Bitacora y el registro de EdicionOrden de Recepción. Ante un cambio concurrente de fecha se solicita volver a seleccionar el folio. Los perfiles de producción que no tienen autorización de edición quedan excluidos.
- Recepción permite levantar órdenes sin una fecha de entrega comprometida. Se conserva la fecha obligatoria de solicitud. Las órdenes vencidas, de hoy, vigentes y sin fecha mantienen sus semáforos y pueden continuar por los recorridos existentes.
- Seguimiento muestra la fecha vigente en NORMAL y LONA/VINIL. Control de órdenes y la generación y reimpresión del PDF consultan la fecha almacenada. Los dos registros de Bitacora usados por las consultas operativas se actualizan con el mecanismo de edición previamente existente. Los movimientos históricos de cierre conservan la fecha que tenían al cerrar.
- Notas de venta utiliza los campos seleccionados del detalle LONA/VINIL. Otro material imprime su tipo y medida. Se omiten campos vacíos y datos de materiales desmarcados. Si existen varios materiales se separa la información de cada uno. El usuario mantiene la edición manual antes de generar la nota. La fórmula automática de una orden NORMAL es la misma de la revisión base.

## Integración y reversión

No hay scripts nuevos de SQL. Esta mejora utiliza las estructuras ya instaladas, incluyendo los scripts operativos anteriores y la tabla EdicionOrden del script 150. No es necesario reinstalar esos scripts. Carlos puede integrar el commit definitivo indicado en ARCHIVOS.txt y publicar por su procedimiento habitual después de la autorización correspondiente.

Para regresar a la versión anterior en ADATA, utilizar el acceso **Abrir Impresos Alvarez - ANTES FECHAS Y NOTAS.lnk**. Conservar las fechas guardadas, el historial y las notas emitidas. La reversión del cliente no requiere borrar registros ni modificar el esquema.

## Pruebas y limitaciones

Los resultados de ensayo se obtienen exclusivamente de LocalDB y folios ficticios. Las fotografías corresponden a formularios reales y PDF generados por el sistema. Las pruebas de impresión física y operación desde dos computadoras siguen pendientes.

### Restricción investigada

La condición obligatoria de fecha estaba en el alta de Recepción. En el código de asignaciones, inicio, finalización, transferencias y entregas y en las restricciones SQL inspeccionadas de la copia de desarrollo no se encontró una condición que rechace una operación por vencimiento o por ausencia de fecha. En particular, la consulta de la copia habitual identificó 59 folios anteriores sin fecha con tiempos históricos y 36 anteriores sin fecha sin tiempos históricos. La incorporación existente puede rechazar los primeros por sus tiempos de otra etapa, para conservar su operación original. Es una condición distinta de la fecha y se conserva conforme al alcance de esta entrega.

### Notas de venta

Se guardaron notas ficticias desde los formularios de Recepción y se verificaron sus conceptos persistidos y PDF. Ejemplos de la compilación final, con dos piezas y total de 200 en cada nota:

- 45425, LONA ECO 2X0.7 MTS — ECOSOLVENTE — B Y O.
- 45426, VINIL ECO — 1.20 X 0.80 M — MATE — UV.
- 45427, JAZ — ESTAMPADO DE PRENDAS — 5X5 CM Y 13X13 CM, con edición manual posterior antes de guardar.
- 45428, orden NORMAL con la fórmula de descripción vigente.

Se comprobó además una descripción de materiales múltiples con las medidas y la impresión agrupadas por el material al que pertenecen.

### Fechas de entrega y recorridos

- Se establecieron fechas en órdenes que inicialmente no tenían ninguna, tanto en Diseño gráfico como en Plotter. Se guardaron cambios repetidos desde Selección y Trabajos asignados. Se comprobaron el registro de auditoría de fecha, el semáforo de la fila y el refresco del tablero. La fecha apareció en Seguimiento y Control de órdenes y en el PDF regenerado.
- Se verificó la modificación desde el servicio de Administración con una sesión vigente y se rechazó el mismo intento con los perfiles de Impresión (compartido con Mili) y Terminado.
- Se probaron ocho folios ficticios, cuatro por modalidad, con fecha vencida, vigente, de hoy y sin fecha. Con los controles operativos de Diseño y Plotter se les asignó, reasignó, desasignó, inició y finalizó. En Diseño gráfico se recorrieron además los servicios de Impresión, Mili y Terminado, y se comprobó la entrega desde Seguimiento. En Plotter se confirmó el envío directo a Por entregar y la entrega. Las fechas, prioridades, folios y rutas de dichas órdenes permanecieron iguales durante sus recorridos.
- En otra ejecución del sistema se verificó que las fechas seguían registradas. Se probaron dos órdenes ficticias en el estado anterior a su incorporación al nuevo flujo, una vencida y otra sin fecha; ambas admitieron asignación y conservaron su fecha.
- Se verificó el inicio del ejecutable de ADATA con la configuración habitual y se conservó la compilación anterior como punto de reversión.
- La regresión de interfaz comprobó folio único, tablero, entrada y salida de Vista TV, reasignación de una orden de un colaborador inactivo conservando su historial, reactivación y exclusión del perfil Reparto del inicio de sesión. Las funciones y validaciones originales de transferencia se conservaron.
