# Fechas de entrega y descripciones de notas LONA/VINIL

Rama `mejoras/fechas-y-notas-lona-vinil`, base `a49029c`, revisión de Carlos en GitHub.

## Cambios

- Las dos ventanas operativas de Diseño gráfico y Plotter incluyen un calendario compacto junto a Ruta. El botón Guardar fecha modifica la fecha del folio elegido, incluso cuando no existía una fecha comprometida. Reutiliza Bitacora y el registro de EdicionOrden de Recepción. Ante un cambio concurrente de fecha se solicita volver a seleccionar el folio. Los perfiles de producción que no tienen autorización de edición quedan excluidos.
- Recepción solicita una fecha de entrega comprometida al capturar una orden nueva, además de la fecha de solicitud. El campo permanece inicialmente vacío para evitar compromisos ficticios. Las órdenes existentes vencidas, de hoy, vigentes o sin fecha pueden continuar por sus recorridos y conservar sus semáforos.
- Seguimiento muestra la fecha vigente en NORMAL y LONA/VINIL. Control de órdenes y la generación y reimpresión del PDF consultan la fecha almacenada. Los dos registros de Bitacora usados por las consultas operativas se actualizan con el mecanismo de edición previamente existente. Los movimientos históricos de cierre conservan la fecha que tenían al cerrar.
- Notas de venta utiliza los campos seleccionados del detalle LONA/VINIL. Otro material imprime su tipo y medida. Se omiten campos vacíos y datos de materiales desmarcados. Si existen varios materiales se separa la información de cada uno. El usuario mantiene la edición manual antes de generar la nota. La fórmula automática de una orden NORMAL es la misma de la revisión base.

## Integración y reversión

No hay scripts nuevos de SQL. Esta mejora utiliza las estructuras ya instaladas, incluyendo los scripts operativos anteriores y la tabla EdicionOrden del script 150. No es necesario reinstalar esos scripts. Carlos puede integrar el commit definitivo indicado en ARCHIVOS.txt y publicar por su procedimiento habitual después de la autorización correspondiente.

Para regresar a la versión anterior en ADATA, utilizar el acceso **Abrir Impresos Alvarez - ANTES FECHAS Y NOTAS.lnk**. Conservar las fechas guardadas, el historial y las notas emitidas. La reversión del cliente no requiere borrar registros ni modificar el esquema.

## Pruebas y limitaciones

Los resultados de ensayo se obtienen exclusivamente de LocalDB y folios ficticios. Las fotografías corresponden a formularios reales y PDF generados por el sistema. Las pruebas de impresión física y operación desde dos computadoras siguen pendientes.

### Restricción investigada

La condición obligatoria de fecha estaba en el alta de Recepción. En el código de asignaciones, inicio, finalización, transferencias y entregas y en las restricciones SQL inspeccionadas de la copia de desarrollo no se encontró una condición que rechace una operación por vencimiento o por ausencia de fecha. En particular, la consulta de la copia habitual identificó 59 folios anteriores sin fecha con tiempos históricos y 36 anteriores sin fecha sin tiempos históricos. El complemento retira el rechazo 51033 causado únicamente por registros antiguos de Diseño e Impresión. La incorporación crea su etapa operativa dentro de la transacción existente, conserva los registros originales y mantiene la comprobación del departamento vigente, cancelación, identidad y ausencia de una etapa operativa duplicada. No se modifica masivamente ningún folio.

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

## Complemento de ordenamiento y continuidad de órdenes anteriores

El commit 3498d48 queda como antecedente directo. El orden común utiliza la fecha de entrega de Bitacora, con preferencia por el registro vinculado al flujo cuando existe. Ordena primero la fecha más antigua, después hoy, las fechas futuras y al final las órdenes sin fecha. En coincidencia de fecha antepone URGENTE y luego el identificador más antiguo. En Impresión, Mili y Terminado mantiene el grupo de trabajos finalizados pendientes de traslado arriba, con el mismo orden dentro del grupo. Los semáforos, días hábiles y filtros se reutilizan. Seguimiento refresca las listas operativas y conserva la búsqueda/selección cuando corresponda.

Los registros históricos de Diseño y de Impresión continúan consultándose junto al historial operativo incorporado. Las órdenes entregadas, canceladas y fuera de su etapa no se incorporan. Las operaciones anteriores a esta actualización conservan sus permisos y destinos. El historial administrativo preexistente de traslado no se modifica.

### Resultado de pruebas del complemento

Compilación Release completada, cero errores. Ensayo en LocalDB, base ImpresosBD_Integracion_MejorasOperativas, con órdenes explícitamente ficticias y sin conexión al servidor real.

- Ocho órdenes NORMAL y ocho LONA/VINIL con dos atrasos distintos, fechas iguales con prioridad urgente, hoy, fechas posteriores y ausencia de fecha. Se comprobó el orden en los controles visibles de Selección de trabajos, solapa Jorge (Diseño y Plotter), Trabajos en Impresión, Mili, Terminado y Seguimiento de Recepción, Impresión, Mili y Terminado. Se comprobó el orden del origen de datos de los tableros de Recepción, Diseño/Plotter, Impresión y Terminado, con las pantallas reales abiertas y capturadas también en modo TV.
- Cambio de fecha desde Trabajos asignados en Diseño y Plotter: se comprobó la nueva posición y su retorno a la posición original. Se comprobaron además 1 y 2 días hábiles reales, y el grupo de trabajos finalizados arriba de los activos en Terminado, ordenado por fecha.
- Se asignaron los lotes mediante los botones de su módulo. Las órdenes sin fecha se iniciaron, finalizaron y transfirieron mediante la interfaz de Diseño/Plotter. Para comprobar las listas de las demás áreas se usó el traslado administrativo existente sobre los mismos folios ficticios. El recorrido productivo completo por los servicios existentes y la entrega final ya fueron comprobados en el commit antecedente.
- Se prepararon tres órdenes ficticias con antecedentes: Diseño, Plotter e Impresión. Mediante la interfaz se incorporaron, asignaron, iniciaron, finalizaron y enviaron a Por entregar. Se cotejaron los datos originales de responsable, fechas, horas y notas con la fila previa y se confirmó su conservación. No se tocaron las 59 órdenes antiguas reales.
- Se repitió la prueba de notas de venta en la compilación final: Lona 45429, Vinil 45430, Otro 45431 y NORMAL 45432, con los conceptos esperados persistidos y PDF de las operaciones ficticias. Se mantuvo la edición manual.
- Las capturas del complemento incluyen las listas y solapas, los cuatro tableros y su estado TV, semáforos, días hábiles y evidencia de cierre y traslado. Las capturas son renderizados de las ventanas reales WPF, no diseños simulados.

### Entrega

No se necesitan scripts nuevos, instalación de estructura ni cambios de datos para producción. El paquete incremental se genera desde a49029c hasta el commit definitivo local e incluye las mejoras acumuladas. Carlos puede aplicar el conjunto después de revisión y autorización de publicación. Si requiere reversión, el commit 3498d48 y el acceso previo de ADATA permiten volver al punto anterior al complemento. Conserva el historial de las operaciones realizadas. Permanecen pendientes impresión física y dos estaciones simultáneas; no se realizó una operación real ni modificación fiscal.