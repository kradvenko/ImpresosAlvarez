# Mejoras operativas de Diseño, Recepción y Usuarios

La referencia publicada que reportó la imprenta es la versión 2.0.0.6. La rama `mejoras/operacion-diseno-y-recepcion` parte de `origin/main` en el commit `284e484`, que contiene el ajuste de Carlos al número de revisión de ClickOnce de 6 a 7. Git contiene la relación exacta de archivos y las diferencias respecto de esa base. El esquema fiscal queda excluido de la entrega.

| Área | Funcionamiento de referencia | Cambio en esta entrega |
| --- | --- | --- |
| Diseño | Una ventana con cola, responsables, búsqueda, tipos de diseño, productividad, detalle, historial, reimpresión, materiales y envío mediante Seguimiento. | Selección de trabajos concentra la cola y Trabajos asignados muestra las solapas por responsable. Ambas reutilizan los mismos filtros, orden, guías y refresco. Se exponen Iniciar y Finalizar mediante las transiciones que ya existían. Plotter conserva su vista operativa independiente en el filtro Vista. |
| Envío desde Diseño y Plotter | El botón abre el cuadro original de Seguimiento con los controles de destino y autorización. El flujo puede cerrar una orden asignada sin usar Iniciar o Finalizar antes de enviar. | La ventana de asignados conserva el mismo botón, controlador, permisos, condiciones, destinatarios y cuadro de Seguimiento. La cola conserva el acceso existente cuando el envío está habilitado para una orden histórica. |
| Ruta | `Ordenes.ruta` ya se copiaba al repetir una orden y aparecía en el PDF NORMAL. Los planes antiguos podían estar en esa misma columna. | Barra en ambas ventanas para consultar, editar, guardar y copiar. Se comprueba que el folio siga en Diseño y que la ruta leída siga vigente antes de guardarla. Los planes antiguos se conservan en su historial antes de cambiar la ruta del folio. El PDF LONA/VINIL también imprime la ruta vigente. |
| Control de órdenes | El formulario cargaba ambas notas. La edición de LONA/VINIL omitía el guardado de los campos comunes. | NORMAL y LONA/VINIL guardan `notas_recepcion` y `otros_4` mediante la edición existente, con el mismo folio y registro de cambios. |
| Reparto | El selector de entrega utilizaba a colaboradores activos de Recepción. | El selector incorpora a colaboradores activos de Reparto, cuya identidad se registra con el mismo mecanismo de entrega. Recepción conserva la operación. Reparto carece de inicio de sesión, permisos operativos, tablero y credencial de área. |
| Usuarios | El catálogo permitía crear, editar, vincular, cambiar el estado y gestionar claves de las áreas con acceso. | Solapas Activos e Inactivos y acciones de desactivar y reactivar. La desactivación avisa sobre órdenes abiertas. La reactivación conserva identificador y relaciones históricas. La administración de claves mantiene sus áreas anteriores. |
| PDF | Prioridad guardada en la orden. LONA/VINIL tenía sus marcas impresas originales. | Etiqueta URGENTE en el encabezado únicamente cuando corresponde, incluida la reimpresión. La plantilla LONA/VINIL conserva sus marcas impresas originales. |

## Integración para Carlos

1. Revisar la rama y comparar los cambios con la versión publicada. Verificar especialmente los puntos de personalización local del formulario y los accesos del menú.
2. Confirmar que el catálogo del script 100 y las actualizaciones operativas ya requeridas por 2.0.0.6 están aplicados. Para esta entrega solo se añade `SQL/170_Reparto.sql`.
3. Autorizar el destino en una copia del script, con el nombre devuelto por `SERVERPROPERTY('ServerName')`, la base exacta y `@CambioAutorizado=1`. Ejecutar primero en la copia de ensayo. El script solo incorpora la clasificación Reparto y la restricción que impide darle una credencial de área. No crea colaboradores ni actualiza registros históricos.
4. Con la autorización de producción y un respaldo verificado, aplicar el 170 antes de publicar la aplicación. Comprobar que `REPARTO` existe una sola vez y que su huella permanece vacía. Publicar con el procedimiento de Carlos.
5. Registrar los colaboradores reales desde Administración, asignándoles Reparto. Probar la selección desde Recepción con el flujo de entrega habitual.

## Reversión

Volver a la compilación anterior y a su acceso directo para revertir la aplicación. Mantener el catálogo aditivo y los registros de entrega que ya se hayan generado. Si se requiere revertir la estructura, Carlos debe verificar si existen membresías de Reparto y evaluar la reversión frente al respaldo, preservando entregas y registros históricos. Las notas, rutas y asignaciones que se guardaron durante el uso son datos operativos y deben conservarse.

## Verificación en desarrollo

- Release compiló. Se comprobó el arranque de la compilación de ADATA hasta el inicio de sesión aislado con la base de integración habitual.
- Se reprodujo el fallo de notas de LONA/VINIL en la versión de referencia. En la versión actualizada se guardaron y eliminaron las notas de una orden NORMAL y una LONA/VINIL, y se confirmaron en otra lectura del folio.
- Con sesión de Diseño se probaron ambas ventanas abiertas, búsqueda, filtros por tipo, asignación, retorno a la cola, reasignación entre Jorge, Mireya y Giovanni, inicio, cierre y envío desde los controles reales de WPF. El cuadro ofreció Impresión, Mili, Terminado y Por entregar en Diseño, y Terminado y Por entregar en Plotter. Se confirmó cada destino. Los envíos directos desde una orden asignada siguieron disponibles.
- Se comprobó el recorrido de Impresión a Mili, Terminado y Por entregar mediante los servicios operativos existentes. Seguimiento conservó las cinco etapas en su historial. Este recorrido de Taller se probó a nivel de servicio.
- Se guardó y editó una ruta, se comprobó su sincronización entre ventanas y se verificó que siguiera en el mismo folio después del envío, en la orden repetida y en el PDF.
- Se probó la desactivación y reactivación de Reparto desde Usuarios, con el mismo identificador. Desde Seguimiento y con sesión de Recepción se registró una entrega a nombre del colaborador ficticio de Reparto. El perfil de Reparto rechazó la autorización de acceso.
- En la regresión de interfaz se verificaron el refresco del tablero de Diseño, entrada y salida de Vista TV, folio único al reintentar el guardado, conservación y reasignación de la orden de un diseñador desactivado, su historial y posterior reactivación. También se comprobó que Reparto no aparece en Inicio de sesión.
- Se generaron y comprobaron PDF de una hoja carta con prioridad Normal y Urgente, con las dos copias originales en el documento NORMAL y las marcas originales en LONA/VINIL. Se inspeccionaron los documentos renderizados. Quedan pendientes la prueba en impresora física y entre dos computadoras.
- El respaldo de la base habitual de desarrollo se guardó en C:, se verificó con checksum, se restauró en una copia aislada y se comprobó la integridad con DBCC CHECKDB. El script 170 pasó una segunda ejecución en ensayo y se verificó también en la base habitual de desarrollo. Su aplicación en producción queda pendiente de autorización.
- Las capturas comparativas y PDF ficticios están en `artifacts/evidencia` de la copia de trabajo del ADATA. Las credenciales y los datos de prueba permanecen fuera del paquete para integración.

## Validación previa a la entrega · 14 de diciembre de 2026

Se repitió la prueba con un diseñador y una orden ficticios en LocalDB. Tras desactivar al colaborador, el selector de nuevas asignaciones dejó de ofrecerlo. Su orden activa siguió visible y se reasignó desde Trabajos asignados. El historial conservó la participación anterior. Al reactivar el mismo registro, el colaborador volvió a estar disponible en el selector.

### Pruebas pendientes

- Impresión física. Imprimir los PDF NORMAL y LONA/VINIL con ambas prioridades en la impresora habitual y comprobar legibilidad, alineación y una hoja carta por documento.
- Simultaneidad entre dos computadoras. En un entorno de pruebas compartido, abrir Selección de trabajos y Trabajos asignados en estaciones distintas. Asignar, reasignar y desasignar un folio ficticio. Verificar que cada estación refleje el cambio y que dos intentos simultáneos no dupliquen la asignación.

El único SQL de esta entrega es [170_Reparto.sql en Drive](https://drive.google.com/file/d/116ZBCakMtwDi3PgRK5YDP9Iaqb7fGB-c/view?usp=drivesdk). Se aplicó y verificó en desarrollo. Su aplicación en producción requiere autorización separada.

## Regla permanente

Antes de cambiar un módulo, registrar sus funciones, permisos, referencias visuales y flujos actuales. Tras el cambio, comparar visualmente y probar desde los perfiles pertinentes tanto las funciones previas como las nuevas. En particular, cualquier separación de Diseño reutiliza el envío original de Seguimiento con sus destinos, botones, validaciones, condiciones y comportamiento. Registrar evidencia y distinguir cada recorrido ejecutado de los pendientes antes de aprobar o publicar.
