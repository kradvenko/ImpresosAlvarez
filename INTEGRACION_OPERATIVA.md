# Álvarez Impresores · Interfaz operativa para Álvarez Comercial y Tintero IA

Base 50b246e. Rama preparacion/tintero-lectura. Impresores sigue siendo la fuente oficial. Comercial calculará costos, capacidad, rentabilidad y bonos. Tintero será un proyecto independiente, preferentemente local. Su motor, informes, alertas y futuro acceso desde Administración se reservan para esa etapa. No se añadió conexión saliente, pantalla de IA, proceso residente ni dependencia de los otros dos proyectos.

## Perfiles individuales de la aplicación

El Sr. Víctor (padre) conserva ADMIN, ID 8. Víctor Jr. (hijo, responsable de tecnología) conserva el ID 15 y Recepción. ADMINJR tiene revisión y clave independientes en el mecanismo existente. Cada perfil administrativo requiere un solo titular activo. El ID 16 permanece inactivo para el historial. Se conservan los nombres, la clave del padre, los tipos nativos y las membresías anteriores. La asociación adicional se vincula por ID y se comprueba contra nombre, estado y área. En otro destino, si las identidades difieren, detenerse y validar el catálogo sin reactivar homónimos.

El administrador vigente inicializa por única vez el perfil Administración · Víctor Jr. en Administración → Usuarios → Contraseñas por área. Hasta entonces el inicio por ese perfil está bloqueado. Usar clave personal distinta, comunicarla en privado y no ponerla en scripts, repositorios o mensajes. El selector de acceso habitual diferencia al padre del hijo. Entrar como Recepción mantiene la función de Recepción, sin convertir el acceso del área en administrativo. La identidad técnica de cualquier lector debe ser independiente de estos perfiles humanos.

## Contrato de consulta

Prefijo dbo.IA_Comercial_. Diez vistas del 190 sin cambios y dos complementarias del 200. Las vistas se consultan en vivo; no se replica otra base. Usar id_orden como llave y numero como folio visible. Agregar cada conjunto de detalle por separado antes de relacionarlos, para no multiplicar cantidades, tiempos y personas.

| Sufijo | Grano y uso |
| --- | --- |
| Ordenes | Una por id_orden. Folio, descripción, cantidad, estado, receptor operativo, solicitud, último compromiso no vacío de bitácora, entrega y modalidad. |
| Colaboradores | id_usuario, nombre operativo y estado. Cruzar por ID con LEFT JOIN, conservando referencias históricas aunque no haya alias. No deducir autorización por nombre. |
| Diseno | Estado de Diseño o Plotter, titular actual, inicio, fin y tiempo descontando esperas documentadas de autorización. No presupone un historial completo de visitas. |
| MovimientosDiseno | id_movimiento, momento, actor, acción y responsable operativo. Reconstruir asignaciones en orden de evento. |
| Maquinas | id_maquina, nombre, área y activa. Usar además el nombre registrado al operar para preservar el histórico. |
| Tramos | id_tramo por intervalo de taller, área, actividad, responsable, asignador, registrador, máquina opcional, inicio, fin, cierre y cantidad al terminar. El detalle de equipo comienza con el 190. |
| MovimientosTaller | id_evento, área, actor, responsable anterior y nuevo, instante. Eventos de auditoría; no sumar sus tiempos a los intervalos de Tramos. |
| Participantes | Actividades de Terminado con persona, registrador y fechas de registro y etapa. El alta de una actividad no demuestra el inicio del trabajo individual. |
| ParticipacionTerminado | Una fila por orden cerrada y participante, fracción sobre 1, residuo al último identificador. No dividir por número de actividades ni volver a aplicar el porcentaje. |
| Maquila | Revisión vigente de la orden, una fila por proceso, modalidad, proveedor, envío, compromiso, recepción y estado. Si falta la revisión, la orden es interna. Mantener esta consulta dentro de la empresa. |
| Existencias | Una por insumo activo. Descripción, existencia registrada, unidad, categoría, mínimo y objetivo. Misma fuente que MaterialesDesarrollo.Consultar. No equivale a existencia libre de reservas. |
| Materiales | Un registro por id_movimiento, orden e insumo cuando correspondan, actor, área, tipo, cantidad, antes, después, variación firmada y registro UTC. Sin costo, proveedor de compra, comprobantes ni texto de motivos. |

## Criterios del futuro lector

- Atraso: comparar el compromiso válido con la fecha local de la imprenta. Excluir entregadas y canceladas; distinguir producción pendiente de pedidos por entregar. Leer las fechas históricas de texto como FlujoDisenoPruebas.LeerFecha: yyyy-MM-dd, d/M/yyyy, d-M-yyyy y d/M/yy con cultura mexicana y años 2000 a 2099. Verificar fechas de dos dígitos y valores ambiguos. Ante un dato ausente o inválido, marcar para revisión. No usar la cultura del equipo lector como conversión implícita. Convertir los campos UTC una sola vez.
- Riesgos y cuellos de botella: agrupar órdenes distintas por estado y área; separar espera, ejecución y retraso de proveedor. Usar los eventos de asignación y de inicio disponibles. Sin ruta futura completa, turnos, capacidad nominal, paros o sede física no prometer fechas automáticas ni calcular saturación exacta.
- Tiempos: en Diseño descontar únicamente esperas acreditadas con intervalos consistentes. En taller segundos_efectivos es NULL. El tiempo transcurrido no demuestra trabajo continuo. Los intervalos abiertos quedan en proceso. Para uso de máquina consolidar intervalos solapados por ID. No asignar máquinas retrospectivamente ni exigirlas para trabajos manuales.
- Cantidad: cantidad_final se reconoce solo al cierre de una etapa. No sumar la producción de Impresión y MILI como dos pedidos. Para cantidades únicas consultar Ordenes. Revisar los ciclos de retrabajo. Separar registrador, asignador y ejecutor. No multiplicar la duración total de Terminado por el número de participantes. Usar su participación porcentual ya calculada.
- Maquila: compromiso vencido y recepción pendiente en pedido activo, por proceso. Conciliar modalidades total y parcial con el área y la actividad. Revisar nombres de proceso libres sin equivalencia fiable. Excluir trabajo externo de la atribución interna. Los eventos de operación son trazabilidad, no una segunda fuente de crédito.
- Materiales: usar el saldo al corte y las variaciones por movimiento. No sumar de nuevo movimientos ya reflejados en el saldo. Restar solo variaciones acreditadas, distinguir devoluciones, mermas y ajustes. Un registro sin material nuevo no acredita consumo. No repartir movimientos generales arbitrariamente por folio. Unidad ausente requiere revisión. No mezclar metros, hojas o paquetes. No hay evidencia suficiente para garantizar reservas, consumo por pedido anterior al registro, distribución física por domicilio o necesidades futuras de cada orden.
- Informes futuros: incluir corte, folio, fuente y cobertura. No interpretar una desconexión como inventario cero. Las alertas serán recomendaciones externas para revisión humana. No agregar escrituras desde el lector.

## Seguridad e infraestructura

SQL Server 2017 o superior. Conectar cada consumidor con identidad propia sin privilegios generales o heredados, preferentemente integrada a Windows. IA_ComercialLectura (190) habilita las diez vistas operativas e incluye nombres y proveedores de maquila. IA_InventarioLectura (200) permite consultar únicamente las dos vistas de Inventario. Conceder cada rol por separado. Para menor alcance autorizar SELECT por vista en vez de asignar el rol completo. No conceder escritura, tablas base, ejecución de procedimientos, db_datareader o db_owner. Verificar permisos efectivos de public y demás membresías. Ningún login se aprovisiona automáticamente. Retirar membresías si se retira un consumidor. No compartir la conexión del cliente operativo ni reutilizar accesos de los administradores.

Ejemplos de lectura parametrizada:

~~~sql
SELECT estado,COUNT_BIG(*) pedidos,COUNT(fecha_entrega) con_fecha
FROM dbo.IA_Comercial_Ordenes GROUP BY estado;

SELECT id_orden,area,id_responsable,id_maquina,inicio_utc,fin_utc
FROM dbo.IA_Comercial_Tramos WHERE id_orden=@id_orden ORDER BY id_tramo;

SELECT id_insumo,descripcion,existencia,unidad,minimo
FROM dbo.IA_Comercial_Existencias WHERE minimo IS NOT NULL AND existencia<minimo;

SELECT id_movimiento,id_insumo,id_orden,tipo,variacion
FROM dbo.IA_Comercial_Materiales WHERE id_orden=@id_orden ORDER BY id_movimiento;
~~~

Para los dos domicilios mantener una fuente oficial y enlaces privados autorizados, cifrado y certificado validado. Cliente externo con consultas acotadas, parámetros, tiempos límite y reintentos espaciados. Releer órdenes abiertas y ventanas recientes, reconciliar cambios tardíos por clave. No existe versión de cambio global ni garantía de corte idéntico entre lecturas. En desconexión mostrar antigüedad de la última lectura y suspender nuevas alertas. Si Comercial o Tintero se apagan, la captura sigue independiente. Una estación sin acceso al propio SQL central sigue dependiendo de su red. No se habilitaron réplicas, puertos, red privada ni servidor adicional.

## Integración y reversión para Carlos

1. Comprobar la base de código 50b246e y conservar configuración local. Producción requiere autorización independiente, ventana coordinada y respaldo recuperable comprobado. Verificar primero el 190 pendiente, sin repetirlo si ya está instalado. El único script adicional es SQL/200_ConsultaOperativa.sql. Comparar identidades en el destino antes de ejecutar.
2. Solo con permiso expreso configurar en copia privada @ServidorEsperado, @BaseEsperada y @CambioAutorizado. Usar una conexión exclusiva fuera de transacciones, script 200 después del 190. Si no coinciden las dos identidades detener la entrega. No reutilizar cuentas inactivas. Verificar los dos roles, las 12 vistas, las membresías y los conteos previos. No dar de alta servicios de integración aún.
3. Compilar Release, conservar configuración por estación, actualizar los clientes en conjunto y comprobar el acceso de ambos administradores por separado. Hasta configurar la clave de Jr. su nuevo acceso permanece pendiente.
4. Si falla el 200, se revierte su transacción. Si se revierte el cliente, deshabilitar previamente el acceso administrativo nuevo por el procedimiento autorizado, regresar al binario anterior y retirar permisos de lectura que se hayan concedido a terceros. Conservar objetos aditivos, usuarios e historial y no sobrescribir registros con un respaldo antiguo. En ADATA se conserva el acceso ANTES CONSULTA OPERATIVA. Cualquier reversión de servidor requiere coordinación propia.

## Pruebas y alcance

- Copias locales de ADATA respaldadas y verificadas con checksum y RESTORE VERIFYONLY. 200 ejecutado en ambas; destino sin autorizar rechazado y segunda ejecución idempotente en QA. En la habitual antes y después: 108 usuarios, 54,770 órdenes, 51,903 entregas. El nuevo acceso quedó sin clave inicial.
- Release y arranque aislado. Ventanas reales de Usuarios con perfiles 8 y 15, sesión vigente, consulta, rechazo de clave equivocada y reutilización entre áreas. Se verificó Recepción para el 15 e inactividad del 16. Acceso efímero en QA retirado al cerrar. Comparación de Usuarios antes y después. Se conserva el recorrido de Enviar al siguiente proceso y las pruebas de 190.
- Usuario temporal sin login, con reversión. Dos vistas con Inventario y doce al combinar roles, cero tablas dbo visibles para consulta y cero vistas con permisos de escritura. 54,891 órdenes únicas de QA. 158 existencias activas sin unidad en esa copia. Consumo transitorio de 7 a 5, variación -2, revertido. De 43,245 fechas no nulas, 97 no pasaron la comprobación general ISDATE en DMY. Aplicar el analizador exacto antes de decidir si son válidas. No se corrigieron históricos.
- Pendiente: aplicación autorizada en el destino, inicialización privada del segundo perfil, cliente real de Comercial y motor de Tintero, ensayos conjuntos desde dos estaciones y ambas sedes. No se cambiaron funciones fiscales, servidor ni la captura de los departamentos.

### Ajuste incremental del 200 sobre 5dd83f8
Se mantiene el nombre original admitido y se acepta también la combinación exacta de cuenta VICTOR y alias Sr Víctor solo para el ID 8 activo, de Administración y con la membresía original. El ID 15 se comprueba por separado. No se renombraron usuarios. El único cambio de SQL es la validación. Usar esta revisión en lugar del 200 anterior, nunca las dos. No ejecutar si ya se aplicó correctamente la migración.
Prueba en LocalDB de ADATA con estructura sin filas de las tablas operativas y perfiles ficticios: 190 seguido del 200, repetición del 200 y validación con el alias previo. Se comprobaron doce vistas, dos permisos de consulta del rol de inventario y una sola pertenencia de ADMINJR. Rechazo 52003 sin alta parcial para alias parecido, cuenta distinta, cuenta inactiva, tipo incorrecto, ausencia de ADMIN, segundo administrador de la misma área, identidad de Jr. distinta y otro titular de ADMINJR. La base temporal se retiró. Las pantallas, los permisos definidos en la migración, el 190 y el cliente no cambiaron. Pendientes la ventana autorizada en el servidor y validación final antes de publicar.
