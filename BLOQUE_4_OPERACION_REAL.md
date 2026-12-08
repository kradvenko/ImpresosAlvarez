# Cuarto bloque de operación real

## Integración para Carlos

La rama se creó desde `origin/main` e incluye el ajuste local de claves cortas y mensajes de conexión. La configuración de publicación y los formularios fiscales siguen en los archivos de Carlos. El ejecutable de ensayo usa un archivo de configuración separado.

1. Revisar los commits de `correcciones/operacion-real-bloque-4` con la versión que se va a publicar. Compilar con las librerías Syncfusion y demás dependencias que usa la solución.
2. En una copia aislada, ejecutar `SQL/130_SesionesCompartidas.sql` con el nombre del servidor y de la base comprobados. El script agrega dos identidades inactivas de auditoría al catálogo original. Las contraseñas compartidas existentes siguen en `AccesoDepartamento` y se mantienen con sus perfiles vigentes.
3. Para producción, respaldar y verificar la base en una ventana coordinada. Obtener autorización independiente antes de ejecutar el 130. Publicar después de verificar las identidades de auditoría. Los dos registros permiten que el historial identifique una sesión compartida y que los trabajos sigan atribuidos a los colaboradores reales.
4. Para revertir la aplicación, volver al ejecutable anterior. Conservar las identidades de auditoría y los movimientos registrados por ellas. Si se necesita restaurar la base, ensayar la restauración en paralelo y conciliar las operaciones posteriores al respaldo.

Recepción muestra los campos y límites que reporta Entity Framework al rechazar una captura. Las transacciones y guardas de folios siguen protegiendo los consecutivos. Las repeticiones LONA/VINIL conservan el otro acabado y las notas de recepción.

Diseño y Plotter permiten asignar, desasignar y reasignar con el catálogo de Diseño. Impresión y Mili usan el desplegable Responsable y conservan los motivos de los relevos. El tablero calcula los minutos de cada responsable a partir del inicio, el final y los movimientos de asignación. Terminado conserva el registro de participantes, actividades y persona que registra la finalización.

Seguimiento de Órdenes muestra los trabajos LONA/VINIL en una ficha de consulta con los colores de Nueva Orden, fechas, datos de recepción, opciones marcadas por separado y notas. Los importes se muestran a Recepción y Administración. La ficha NORMAL, los historiales y las transferencias conservan su implementación. Este ajuste visual no requiere una migración adicional.

## Verificaciones en desarrollo

- Base independiente restaurada en ADATA y configuración de integración local. El script 130 se ejecutó dos veces y conservó dos identidades de auditoría. `DBCC CHECKDB` terminó sin errores.
- Recepción validó ambas modalidades, Receptor, PDF, edición, reimpresión y repetición de una orden anterior. Se reprodujo la excepción con 21 caracteres en `Ordenes.lona_acabado_otro`, cuyo máximo es 20. El formulario conservó lo capturado y guardó al corregir el valor.
- Los servicios operativos verificaron asignación, devolución a cola y reasignación sin perfil administrativo para Diseño, Plotter, Impresión y Mili. También se comprobaron los tiempos independientes tras un relevo y dos participantes en Terminado.
- En las ventanas WPF de Impresión y Mili se comprobaron el desplegable Responsable y los botones de asignar, desasignar, iniciar, reasignar y finalizar. La sesión compartida de Terminado abrió su pantalla y los cuatro tableros desde el menú.
- La consulta del tablero verificó tiempos de más de un responsable en cada flujo. Quedan pendientes la comprobación visual de su refresco y la prueba de los botones de Diseño y Plotter en pantalla. Las operaciones de Diseño y Plotter pasaron por el servicio con un perfil operativo.
- La prueba de 15 sesiones concurrentes comprobó folios únicos y reintentos de órdenes y notas. La prueba fiscal fue simulada. La prueba de ventanas conservó el borrador y permitió usar el menú mientras coexistían dos órdenes, otros módulos y un tablero.
- La compilación de desarrollo registró cero errores y 132 advertencias heredadas.
- El ajuste de Seguimiento compiló sin errores. La prueba de la ficha WPF en memoria comprobó sus campos de solo lectura, las 20 marcas, las fechas y el regreso a NORMAL. Se verificó la visibilidad de importes con Recepción, Administración, Diseño, Impresión y Terminado.

## Archivos

- Recepción: `NuevaOrden.xaml.cs` y `OrdenesAnteriores.xaml.cs`.
- Diseño y Plotter: `DisenoOrdenesPendientes.xaml.cs` y `FlujoDisenoPruebas.cs`.
- Taller, auditoría y tablero: `AccesosAreaDesarrollo.cs`, `ProduccionDesarrollo.cs`, `TrabajosImpresion.xaml`, `TrabajosImpresion.xaml.cs` y `TableroSupervision.cs`.
- SQL: nuevo archivo `130_SesionesCompartidas.sql`.
- Seguimiento LONA/VINIL: `SeguimientoOrdenes.xaml` y `SeguimientoOrdenes.xaml.cs`.
- El commit de preparación también actualiza `Login.xaml.cs`, `CatalogoPersonal.cs` y `BLOQUE_3_OPERACION_REAL.md` para conservar el ajuste de claves cortas y diagnóstico de conexión.
