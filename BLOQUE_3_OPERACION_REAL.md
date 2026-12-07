# Tercer bloque de operación real

## Para Carlos

1. Revisar la rama `correcciones/operacion-real-bloque-3`. Parte de `25e12ec` e incluye los dos bloques anteriores y la revisión de la compilación de Carlos.
2. Respaldar la base y conservar la publicación anterior. En una copia verificada confirmar que el bloque 2 ya reconoce Mili y que Mele tiene una sola cuenta activa de Jefatura. Si faltan esos ajustes, aplicar los scripts 70 y 80 según la guía anterior. Si todavía queda pendiente el 90, usar el alta incluida en el 110. El tercer bloque usa claves departamentales.
3. Ejecutar en orden `SQL/100_CatalogoPersonal.sql` y `SQL/110_PersonalInicial.sql` con el servidor, la base y la autorización verificados. El 100 agrega el catálogo, las membresías y las huellas por área. Añade identificadores opcionales de responsables a Diseño y Recepción. El 110 carga los nombres iniciales sobre las cuentas reales. Prioriza los registros originales de GEOVANNY y MYRIAM. La cuenta activa existente de Brandon se reutiliza. Si no existe, se crea su identidad de colaborador con acceso a Terminado por la clave del área. Los nombres y las claves históricas quedan en sus registros originales.
4. Publicar con la configuración aprobada. Entrar inicialmente con el acceso vigente de Administración. Abrir **Administración → Usuarios → Contraseñas por área** y configurar las seis claves definitivas cuando Víctor las tenga disponibles por un canal privado. Configurar Administración al final y comprobar el acceso nuevo. Una vez configurada un área, su clave anterior deja de abrir sesión. Inventario y Contabilidad conservan sus accesos existentes hasta que se decida configurar sus claves compartidas.
5. Comprobar la navegación de Víctor, los cuatro tableros, la cola de Diseño y Plotter, el selector Recibe y el alcance de Jefatura. Al iniciar con una clave compartida se selecciona a la persona que realizará el trabajo. La contraseña identifica el perfil y la selección identifica al colaborador.

## Datos y reversión

- Las contraseñas nuevas se guardan como huellas derivadas con PBKDF2 y sal aleatoria. El módulo permite establecer una contraseña nueva. Los resultados de prueba excluyen las claves. Las credenciales heredadas se conservan durante la transición y quedan fuera del acceso al perfil cuando este activa su clave departamental.
- El catálogo reusa el identificador de `Usuarios`. Las cuentas históricas duplicadas de sistemas anteriores conservan sus filas y movimientos. Si el script 110 reporta una identidad ambigua, verificar su identificador en la restauración antes de completar la carga. El alta de una persona nueva usa el registro existente cuando Administración lo vincula desde la pantalla.
- Inactivar o retirar a alguien conserva las órdenes que ya tiene asignadas. La pantalla informa si tiene trabajo activo antes de guardar. Administración puede corregir una asignación desde el módulo operativo. Los trabajos de Diseño con identidad corroborada siguen al colaborador cuando cambia su nombre. Las asignaciones textuales sin correspondencia inequívoca conservan su texto histórico.
- Para revertir, recuperar la publicación anterior y su configuración. Conservar las tablas y columnas nuevas con los datos de colaboradores, accesos e historial generados. Antes de publicar la versión anterior, comprobar con qué cuentas se podrá entrar en esa versión y documentar cómo continuará el trabajo de los colaboradores incorporados después del cambio. El respaldo anterior solo se restaura en un destino aislado para conciliación cuando la base activa ya tiene operaciones posteriores.

## Entorno de verificación

La compilación y los ensayos se guardan en `D:\ImpresosAlvarez_Desarrollo\verificacion\Bloque3_Git_25e12ec`. La base de ensayo es `ImpresosBD_Integracion_Bloque3` y usa LocalDB. Los formularios fiscales y la configuración de producción están fuera del cambio.

- Las migraciones 100 y 110 se ejecutaron dos veces en la copia aislada. La comprobación de integridad terminó correctamente.
- Se verificaron las listas de Recepción, Diseño, Impresión, Mili y Terminado con los identificadores reales de la copia. Los botones de Usuarios permitieron dar de alta y renombrar a un colaborador. Una orden de Diseño mantuvo el mismo responsable por identificador y conservó el nombre previo en el movimiento de asignación.
- Se verificaron la asignación a varias áreas, el retiro de un área, la advertencia consultable de trabajos activos y la desactivación y reactivación sin cambiar la orden.
- Se cambiaron claves con los botones de Usuarios. El cambio invalidó la clave y la sesión anteriores. Los ocho perfiles de ensayo abrieron por separado los cuatro tableros, con control de visibilidad financiera. Se revisó el acceso de Jefatura a Impresión, Mili, Terminado e Inventario.
- El alta, la edición y el PDF siguieron funcionando en ambos formatos de Recepción. El receptor se conservó vinculado al folio. Pasaron también las transferencias de Impresión a Mili, Terminado y Por entregar, y las dos salidas autorizadas de Mili con sus responsables y tiempos separados.
- Las contraseñas definitivas y la integración de producción requieren autorización y configuración privada.
- El formulario admite claves no vacías de hasta 120 caracteres y conserva los ceros al inicio. Ante un objeto faltante o falta de permiso SQL, el inicio de sesión indica qué revisar. Si ya se configuró la clave de Administración, entrar con el perfil Administración. Durante la transición usar Acceso existente y la clave anterior.

## Archivos afectados

- Identidades y acceso. `AccesosAreaDesarrollo.cs`, `CatalogoPersonal.cs`, `ControlUsuarios.xaml`, `ControlUsuarios.xaml.cs`, `Login.xaml`, `Login.xaml.cs`, `MainWindow.xaml.cs` e `ImpresosAlvarez.csproj`.
- Formatos y seguimiento. `NuevaOrden.xaml`, `NuevaOrden.xaml.cs` y `SeguimientoOrdenes.xaml.cs`.
- Diseño y Plotter. `DisenoOrdenesPendientes.xaml`, `DisenoOrdenesPendientes.xaml.cs`, `FlujoDisenoPruebas.cs` y `ProductividadDiseno.cs`.
- Taller, Mili, Terminado y tableros. `TrabajosImpresion.xaml.cs`, `ProduccionDesarrollo.cs`, `OperacionProduccion.xaml.cs`, `InfoTallerTerminado.xaml.cs`, `TableroImpresion.xaml.cs` y `TableroSupervision.cs`.
- Migraciones y entrega. `SQL/100_CatalogoPersonal.sql`, `SQL/110_PersonalInicial.sql` y esta guía.

## Apertura simultánea y folios

La misma rama incluye la apertura independiente de módulos. Inicio y cambio de sesión, confirmaciones y diálogos puntuales siguen siendo modales. Los tableros pertenecen al menú principal y siguen abiertos al cerrar su selector.

Después de 100 y 110, ensayar `SQL/120_ProteccionFolios.sql` sobre la restauración. Instalar el script y publicar el ejecutable actualizando conjuntamente todas las estaciones emisoras con la operación detenida. Las versiones anteriores de Facturación no conocen las reservas nuevas y deben quedar fuera de servicio antes de reabrir la emisión.

- NORMAL y LONA/VINIL comparten el consecutivo original de `Valores`. Notas, cotizaciones y Venta Directa siguen usando `NumeroNota`. El consecutivo y el alta se confirman en la misma transacción. Si el resultado es incierto, reintentar desde la misma ventana para recuperar el documento ya guardado. Si la ventana ya se cerró, buscar primero el folio en el control correspondiente antes de volver a capturarlo.
- Facturación conserva el contador de cada contribuyente y la serie que genera el formulario original. Aparta el folio antes de firmar y timbrar. Si la preparación falla antes de enviar, el número reservado queda consumido. Si el PAC pudo recibir el comprobante, SQL bloquea otra emisión del mismo contribuyente hasta conciliarla. Los otros contribuyentes mantienen su propio consecutivo.
- Para conciliar una reserva, consultar `dbo.ReservaFactura` por emisor, serie, folio y estado. Revisar el PAC y Control de facturas. Si el CFDI existe, recuperar su XML y conciliar su registro local con el mismo folio. Si hay constancia de que jamás se timbró, un administrador de base autorizado puede marcar la reserva como abandonada. Conservar su folio consumido. El ensayo comprobó los estados con CFDI simulado, sin contactar al PAC.
- El script 120 protege los folios nuevos y deja editables los campos de registros anteriores cuando se conserva el folio. Antes de instalar había 18 grupos de números repetidos en Órdenes, 1,473 en Notas y 171 grupos por contribuyente y número en Facturas, en la copia de desarrollo. La tabla original de Facturas no almacena la serie en esa fila. Para clasificar esos grupos fiscales se requiere comprobar los XML. Los registros anteriores quedaron sin renumerar.
- Para revertir, detener la emisión y conciliar previamente todas las reservas preparadas o enviadas. Recuperar el ejecutable anterior y conservar el contador avanzado, las reservas y las operaciones confirmadas. Los disparadores de protección de folios se mantienen mientras Carlos comprueba la compatibilidad de la versión revertida. Rehabilitar la operación solo tras verificar que la versión activa respeta los consecutivos e historial.

Archivos de esta ampliación. `MainWindow.xaml.cs`, `ControlOrdenes.xaml.cs`, `TablerosAreas.xaml.cs`, `IngresosDesarrollo.cs`, `NuevaOrden.xaml.cs`, `FlujoDisenoPruebas.cs`, `VerCotizaciones.xaml.cs`, `NotaVentaDesarrollo.cs`, `FacturaDigital.xaml.cs`, `ProteccionFolios.cs`, `ImpresosAlvarez.csproj` y `SQL/120_ProteccionFolios.sql`.

La copia independiente de este ensayo usa `ImpresosBD_Integracion_Folios` y está en `D:\ImpresosAlvarez_Desarrollo\verificacion\Folios_Bloque3_95e2478`. La compilación terminó con cero errores. Desde el menú se abrieron al mismo tiempo dos ventanas de Nueva Orden, Notas, Facturación, Corte Diario, Control de órdenes y un tablero. Se conservó el borrador y el menú permaneció disponible al cerrar una ventana. Se ensayaron 15 sesiones de guardado de órdenes y otras 15 de notas, con folios distintos. Pasaron el reintento de la misma operación, la interrupción antes de confirmar, el rechazo de un duplicado directo y la protección de una nota cancelada. Se repitió la prueba de edición y reimpresión en ambos formatos de orden con el mismo folio. Los conteos de duplicados históricos permanecieron iguales.
