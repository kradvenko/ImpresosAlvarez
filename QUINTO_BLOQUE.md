# Quinto bloque · Impresos Álvarez

## Revisiones y alcance

- Etapa 1 y punto de restauración independiente: ab5ff63, rama mejoras/quinto-bloque-etapa-1.
- Etapa 2: rama mejoras/quinto-bloque-etapa-2, basada en ab5ff63. Esta etapa conserva el remedio fiscal 9d18a46.
- Facturación, timbrado, PAC, complementos, correo fiscal, procedimientos fiscales y scripts 120/130 se conservan. El 140 queda excluido.

| Cambio | Resultado y comprobación |
|---|---|
| 1. WhatsApp | Captura alfanumérica reutilizando el dato de contacto, visible en edición, Seguimiento y PDF. Probado con un contacto ficticio que combina letras y números. |
| 2. Selección | Casillas independientes para Lona, Vinil y Otro. Desmarcar deshabilita el apartado en captura y conserva sus valores. Verificadas las siete combinaciones. |
| 3. Otro material | Tipo de material, medida y observaciones en captura, edición, ficha y PDF. Validado como material único y combinado. |
| 4. Otros en Vinil | Campo libre disponible en captura, edición, ficha y PDF. Validado con una orden de prueba. |
| 5. PDF por materiales | Solo aparecen los apartados seleccionados. Las pruebas de extracción de texto compararon el contenido para las siete combinaciones. |
| 6. Papel carta | Los siete escenarios generaron una página de 612 × 792 puntos. Un desbordamiento se informa y el folio queda guardado para reimprimir. |
| 7. Cantidad | Campo en negrita y tamaño mayor en LONA/VINIL. Se verificó su presencia en el PDF. |
| 8. Distribución | Conserva las dos primeras filas de LONA/VINIL y reduce la altura de sus recuadros. El botón Órdenes anteriores conserva su ubicación. El ajuste visual queda disponible para revisión en las estaciones. |
| 9. Generación y ruta | Alta, edición y reimpresión conservaron el folio y el directorio del generador de órdenes. El reintento devolvió la orden ya guardada. |
| 10. Compatibilidad | Se probaron NORMAL, LONA/VINIL, pedidos anteriores, reimpresión y validaciones. Los históricos sin casillas toman sus apartados de los campos originales. |
| 11. Cancelar y reactivar | Confirmado mediante los botones con sesión de Recepción. El folio volvió a su estado previo y se conservaron los registros. |
| 12. Editar | Se habilitaron orden anterior, receptor, tipo de diseño y fechas. Pruebas de alta y edición confirmaron la auditoría de la fecha de entrega y la reimpresión con el mismo folio. |
| 13. Movimiento libre | El recorrido ficticio pasó por Diseño, Plotter, Impresión y Recepción, incluso desde una etapa incompleta. Se conserva el historial de traslado y los tiempos existentes. |
| 14. Mili | Asignar, desasignar, reasignar, iniciar, finalizar y enviar probados en el flujo reutilizado. También se verificó la búsqueda por folio y la apertura de Materiales desde su botón. |
| 15. Diseño a Mili | El recorrido llegó a Mili sin crear un registro de Impresión. Plotter conserva Terminado y Por entregar como destinos del panel operativo. |
| 16. Terminado | Se registraron y corrigieron participantes y actividades. La división es interna y el registrador de la finalización se conserva por separado. |
| 17. Prioridades | Se verificó que los paneles operativos ordenen por vencimiento, hoy, próximas y demás fechas, respetando el filtro. |
| 18. Finalizadas primero | Verificado en Impresión, Mili y Terminado con dos registros finalizados con horas distintas y órdenes activas de diferentes plazos. |
| 19. Tableros TV | Se verificaron las lecturas de las cuatro áreas, el detalle diario y F11. Las tarjetas muestran órdenes y cantidades. El detalle de TV omite importes y bonos. |
| 20. Productividad y bonos | Se verificaron reparto y redondeo, entrega, validación de cobro, autorización, registro manual de pago y conservación de la tasa autorizada. Plotter estima m² solo con material único identificado, dimensiones válidas con unidad explícita y cantidad positiva. |
| 21. Estabilidad | Se repitió la regresión en ADATA. Los tres paneles devolvieron el control de la interfaz en menos de 0.1 ms al iniciar la lectura. Se simularon 15 guardados simultáneos por cada familia de folios. |
| 22. Ventanas independientes | Se verificaron dos ventanas de Nueva Orden, Ctrl+M, conservación de borradores, apertura y cierre independiente de módulos. Los accesos y la modalidad fiscal de Carlos se conservan. |

## Correcciones de las pruebas del quinto bloque

Base de esta revisión `edec040`. El punto anterior `ab5ff63` sigue en su rama independiente.

| Corrección | Resultado |
| --- | --- |
| 1. Seguimiento en Recepción | Se recuperó Enviar por área y se agregó Mili con historial propio. Recepción y Administración reutilizan el traslado administrativo sin exigir cierre ni responsable. Diseño usa el tipo de orden como destino habitual. Su menú contextual permite elegir explícitamente Diseño gráfico o Plotter. En Por entregar se puede devolver a la bandeja de Recepción desde el menú contextual. Se pulsaron los cinco botones principales con el perfil de Recepción. |
| 2. Botón de Diseño | Se retiró Enviar a Mili del panel operativo. Mili sigue en Enviar al siguiente proceso. |
| 3. Destinos de Diseño | Se verificaron Impresión, Mili, Terminado y Por entregar desde el diálogo de Seguimiento. Plotter ofreció Terminado y Por entregar. Se conservan los controles operativos, el historial y la ruta de archivos. |
| 4. Destinos de Impresión | El selector ofrece Mili, Terminado y Por entregar. Mili ofrece Terminado y Por entregar. Terminado envía a Por entregar. Se confirmó cada destino desde su diálogo y se verificaron las respuestas en la base aislada. |
| 5. Actividades de Terminado | Las casillas conservan su catálogo dinámico y cada participante tiene un campo de texto. Se registraron tres actividades libres de dos personas, se corrigió una y se comprobó el reparto del 100%. El panel operativo conserva la privacidad de porcentajes e importes. |
| 6. Ventanas de Recepción | La propiedad WPF Owner ligaba el orden visual de los módulos al menú. Las ventanas operativas son independientes y mantienen la referencia de sesión por separado. Los diálogos modales conservan su propietario. Nueva Orden, Notas Pendientes y Seguimiento se activaron sin minimizar y conservaron el borrador. Ctrl+M se comprobó. |
| 7. Facultades compartidas | Impresión, Terminado y Jefatura abrieron los paneles independientes de Impresión, Mili y Terminado con sus perfiles. Se comprobó que Administración y Contabilidad permanecen fuera de esos perfiles. Se probaron también las sesiones de Recepción, Diseño y Administración. |
| 8. PDF de LONA/VINIL | Se reutilizó `Imagenes/FormatoOrdenLonaVinil.pdf`, con sus encabezados negros, recuadros y casillas. Los siete ejemplos ficticios se generaron y revisaron en carta de una página. Los materiales omitidos dejan espacio para los datos y observaciones. La captura digital, la nomenclatura y el generador de rutas se conservaron. |

En adelante, Administración dispone de las mejoras operativas de todas las áreas. Recepción dispone de las de su área y Diseño de las de Diseño gráfico y Plotter. Impresión, Terminado y Jefatura de Producción comparten las facultades operativas de Impresión, Mili y Terminado. Estas facultades conservan los límites de destino de cada proceso y los permisos de finanzas y bonos.

La compilación Release registró **0 errores y 134 advertencias**, el mismo total que `edec040`. Los ensayos se ejecutaron desde ADATA contra `ImpresosBD_Integracion_QuintoFolios` en LocalDB. Se consultaron los cuatro tableros y la evidencia diaria. Las pruebas previas de folios simultáneos se mantienen como referencia. Esta revisión conserva los scripts 150 y 160 tal como fueron ejecutados en desarrollo y deja ambos pendientes en producción. Drive conserva los mismos dos archivos.

Para revertir la aplicación de pruebas, dirigir el acceso habitual a `D:/ImpresosAlvarez_Desarrollo/verificacion/Bloque4_41f35c0/Pruebas_QuintoBloque_Etapa2_r2/ImpresosAlvarez.exe` o compilar `edec040`. Esta reversión de la corrección no requiere restaurar la base ni retirar los scripts 150 y 160.

## SQL y publicación

Orden exacto: SQL/150_CapturaYEdicionOrdenes.sql y luego SQL/160_BonosOperativos.sql.

- 150 crea OrdenLonaDetalle, EdicionOrden, ReactivacionOrden y MovimientoAdministrativoOrden. Añade reactivada_utc a CancelacionOrden, que debe existir de la actualización anterior.
- 160 crea ConfigBonoOperativo, BonoOrdenOperativo y DetalleBonoOrdenOperativo. Inserta la tasa del 1% solo cuando falta el registro inicial.
- Ambos scripts tienen la barrera de servidor, base y confirmación cerrada por defecto. Carlos debe rellenar esas variables sobre una copia de ejecución después de comprobar el destino, el respaldo y la autorización específica y preservar los scripts originales en Git.
- Antes de compilar y publicar, verificar la instalación previa de las funciones operativas, en particular CancelacionOrden, el campo tipo_diseno, medio de contacto de orden, el catálogo de colaboradores, el flujo Mili, las protecciones de órdenes y notas y las sesiones compartidas. El 140 permanece excluido.
- Los scripts de Drive son [150_CapturaYEdicionOrdenes.sql](https://drive.google.com/file/d/1DshoNC_oJk-jCjJ8JCV2pCLlzciS6G4m/view) y [160_BonosOperativos.sql](https://drive.google.com/file/d/1wWg9iRGX7emW7DjBjtJo03pFEhl91Fm9/view).
- Se aplicaron 150 y 160 dos veces en ImpresosBD_Integracion_QuintoFolios y se verificaron las tablas y que la tasa inicial se conserve. Se aplicaron luego solo en ImpresosBD_Integracion_Bloque4, base local de la copia de pruebas del ADATA. Producción queda pendiente de autorización expresa.
- Antes de revertir, conservar el publicador anterior y el respaldo. Los objetos nuevos son aditivos. Conservar los registros de auditoría y bonos. Si ya se reactivaron órdenes, la compilación anterior trata las filas históricas de CancelacionOrden como cancelaciones vigentes. En ese caso, no revertir el ejecutable antiguo sin ensayar primero una versión de reversión que filtre reactivada_utc IS NULL. Restaurar un respaldo completo solo en un ensayo o cuando se haya conciliado cualquier información capturada desde el respaldo.
- Usar la rama de GitHub para el código y esta guía. Drive contiene únicamente los archivos .sql de la etapa.

## Pruebas y límites

- Release terminó con 0 errores y 134 advertencias del proyecto.
- La copia de laboratorio utilizó LocalDB y folios ficticios. Se probaron NORMAL y las siete combinaciones de LONA/VINIL desde los formularios. El PDF fue carta en una página, incluyó WhatsApp y solo los materiales seleccionados. Se comprobó reintento, validaciones, reimpresión y edición sin duplicar folio.
- Se comprobó cancelación y reactivación mediante los botones con perfil de Recepción, la auditoría de cambios de fecha y la transferencia administrativa por Diseño, Plotter, Impresión y Recepción.
- Pasaron las operaciones de asignación, desasignación, reasignación, inicio, cierre y transferencia de Mili en el flujo reutilizado, el envío directo Diseño–Mili y la finalización y corrección de participantes de Terminado.
- Las consultas de los cuatro tableros y el detalle diario se ensayaron localmente. Se probó que el reparto de un importe de 1,000 conserve los 1,000 atribuidos y que el bono del 1% conserve los 10 exactos.
- En una orden ficticia se completó la entrega, se confirmó el cobro, se autorizó el bono y se registró su pago manual. Cambiar la tasa no modificó el bono autorizado.
- Se verificaron las equivalencias de Plotter entre m, cm y mm, los decimales, los datos ambiguos y las combinaciones de materiales. Se ejecutó la consulta final en la copia desechable y se comprobó que el tablero omite importes.
- El cobro automático solo acredita una nota pagada, vinculada exclusivamente a la orden y con pagos suficientes. Los demás casos quedan pendientes de validación administrativa. El registro de pago del bono es manual y no emite un pago.
- Se verificaron las prioridades y filtros en las tablas de Impresión, Mili y Terminado, con dos trabajos finalizados y tres plazos. Se volvió a probar la navegación, Ctrl+M y el borrador con varias ventanas. La mediana de bloqueo se mantuvo por debajo de 0.1 ms en los tres paneles. El ensayo final guardó 15 órdenes y 15 notas en tandas separadas de 4.000 y 1.881 segundos, con folios únicos, reintentos idempotentes y reversión de una operación incompleta. Queda pendiente una medición de red y hardware con las estaciones físicas y pantallas instaladas.
- Principal de pruebas en ADATA: D:/ImpresosAlvarez_Desarrollo/Abrir Impresos Alvarez - PRUEBAS.lnk.

## Archivos de integración

- M · ImpresosAlvarez/ControlOrdenes.xaml
- M · ImpresosAlvarez/ControlOrdenes.xaml.cs
- M · ImpresosAlvarez/DisenoOrdenesPendientes.xaml
- M · ImpresosAlvarez/DisenoOrdenesPendientes.xaml.cs
- M · ImpresosAlvarez/FlujoDisenoPruebas.cs
- M · ImpresosAlvarez/HistorialSeguimiento.cs
- M · ImpresosAlvarez/ImpresosAlvarez.csproj
- M · ImpresosAlvarez/MainWindow.xaml
- M · ImpresosAlvarez/MainWindow.xaml.cs
- M · ImpresosAlvarez/NuevaOrden.xaml
- M · ImpresosAlvarez/NuevaOrden.xaml.cs
- M · ImpresosAlvarez/OrdenLonaPdf.cs
- M · ImpresosAlvarez/OrdenesAnteriores.xaml.cs
- M · ImpresosAlvarez/ProduccionDesarrollo.cs
- M · ImpresosAlvarez/SeguimientoOrdenes.xaml
- M · ImpresosAlvarez/SeguimientoOrdenes.xaml.cs
- M · ImpresosAlvarez/TableroSupervision.cs
- M · ImpresosAlvarez/TrabajosImpresion.xaml.cs
- M · ImpresosAlvarez/TrabajosTerminado.xaml.cs
- A · ImpresosAlvarez/BonosOperativos.cs
- A · ImpresosAlvarez/DetalleLona.cs
- A · ImpresosAlvarez/EvidenciaProductiva.cs
- A · QUINTO_BLOQUE.md
- A · SQL/150_CapturaYEdicionOrdenes.sql
- A · SQL/160_BonosOperativos.sql

## Corrección de visibilidad en Diseño y Plotter

- La lectura anterior descartaba una orden cuyo destino en Ordenes era DISEÑO cuando su registro secundario todavía decía Recepción. El estado de Ordenes decide si la orden pertenece a la cola. Las órdenes con ese desfase aparecen sin responsable y pendientes de incorporar. La asignación reutiliza el registro compatible en la misma transacción y conserva sus movimientos previos. Cuando existen tiempos o responsables previos incompatibles, la asignación sigue protegida.
- La corrección conserva las vistas independientes de Diseño gráfico y Plotter y la consulta del tablero. Se reprodujo la exclusión con la versión anterior y se comprobó el refresco automático con folios ficticios en el ADATA.
- Se probaron los recorridos Recepción, Diseño, Impresión, Mili, Terminado y Por entregar, y Recepción, Plotter y Por entregar. Se conservaron folios e historial.
- No requiere scripts nuevos ni repetir el 150 o el 160. Ambos se aplicaron previamente en producción. Facturación conserva su implementación. Para revertir esta corrección se puede publicar nuevamente la compilación anterior o devolver el acceso del ADATA a Pruebas_QuintoBloque_Etapa2_PDF_Final.
