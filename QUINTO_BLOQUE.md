# Quinto bloque · Impresos Álvarez

## Revisiones y alcance

- Etapa 1 y punto de restauración independiente: ab5ff63, rama mejoras/quinto-bloque-etapa-1.
- Etapa 2: rama mejoras/quinto-bloque-etapa-2, basada en ab5ff63. Esta etapa conserva el remedio fiscal 9d18a46.
- Facturación, timbrado, PAC, complementos, correo fiscal, procedimientos fiscales y scripts 120/130 se conservan. El 140 queda excluido.

| Cambios | Entrega |
|---|---|
| 1–4 | WhatsApp alfanumérico en LONA/VINIL, selección independiente de Lona/Vinil/Otro, campos de Otro y Otros de Vinil. Históricos inferidos de campos originales cuando aún carecen del detalle explícito. |
| 5–10 | PDF carta de una página, cantidad destacada y apartados de materiales seleccionados. Conserva la ruta y nombres del generador de órdenes. Si la información no cabe con fuente legible, el sistema avisa y conserva la orden guardada. Reimpresión y reintento conservan su folio. |
| 11–12 | Recepción y Administración pueden cancelar y reactivar con motivo. El estado anterior se restituye y los eventos se conservan. La edición habilita referencias, fecha, receptor y clasificación y verifica conflictos entre formularios abiertos. Los campos modificados se auditan. |
| 13 | Traslado administrativo libre dentro de Seguimiento, con autorización operativa, historial de origen y destino y conservación de tiempos observados. Salir de un área administrativamente no la acredita como trabajo finalizado. |
| 14–16 | Mili usa la ventana operativa de taller con su estado y registro separados. Diseño puede enviar a Mili sin crear una etapa de Impresión. Plotter conserva Terminado y Por entregar como destinos operativos. Terminado conserva participantes, correcciones y el registrador de la finalización. Las participaciones se dividen internamente en partes iguales. |
| 17–19 | Prioridades por fecha comprometida. Impresión, Mili y Terminado ponen las finalizadas pendientes de envío arriba. Los tableros conservan la carga y alertas y rotan un detalle por colaborador con folio, trabajo, cantidad y actividad. La televisión no muestra importes ni bonos. |
| 20 | Panel de Administración para valor atribuido y bonos. Usa Ordenes.total, la misma fuente que TOTAL de Seguimiento. El campo no desglosa el IVA, por lo que no se presume si lo incluye. La utilidad al 20% es una estimación. Solo se acredita evidencia registrada y se distribuyen centavos exactos. Los bonos autorizados guardan importe, tasa y distribución. |
| 21–22 | La etapa 1 queda incorporada y separada en GitHub. Refresco operativo en segundo plano y ventanas independientes con Ctrl+M. |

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
