# Segundo bloque de operación real

## Integración para Carlos

1. Revisar la rama `correcciones/operacion-real-bloque-2`, basada en `29fca4d`. El cambio `eae9458` del primer bloque ya está integrado en ese historial.
2. Verificar en una restauración que están presentes las estructuras operativas de las entregas anteriores. Aplicar `SQL/70_Subproceso_Mili.sql` antes de publicar el ejecutable. El script requiere indicar servidor, base y autorización explícitos. Agrega `tipo_proceso` a `TrabajoProduccionPruebas` y amplía su restricción de área con `MILI`. Usa una transacción, se puede volver a ejecutar y conserva las filas.
3. Ejecutar `SQL/80_CuentaUnicaMele.sql` y luego `SQL/90_AltaBrandonTerminado.sql` en la misma ventana autorizada y con el sistema cerrado. El 80 conserva como Jefatura la cuenta de Mele que operaba en Impresión e inactiva el duplicado de Terminado, conservando identificadores, contraseñas e historial. El 90 conserva la cuenta existente de Brandon si está activa con perfil Terminado o Taller. Si no encuentra un candidato, crea una cuenta de Terminado. Si el único candidato es una cuenta inactiva de Terminado, la reactiva con una clave inicial nueva. Los casos ambiguos o con perfiles diferentes se detienen sin cambios. Ejecutar el 90 en una sesión privada y entregar la clave inicial únicamente a Brandon por un canal privado cuando el script la muestre. Evitar copiarla a GitHub, capturas o bitácoras. Si la cuenta usa un nombre distinto, confirmar el identificador antes de darla de alta y configurarlo con `Entorno.Colaborador.TERMINADO.Brandon`.
4. Publicar con la configuración de producción aprobada por Carlos. La rama conserva los formularios fiscales y la configuración original del repositorio. La compilación de ensayo usa integración aislada, LocalDB y carpetas del ADATA. `Entorno.EquipoMili` puede limitar el equipo operativo por nombres canónicos separados por punto y coma. Administración y Jefatura conservan su supervisión.
5. Antes de liberar, comprobar los selectores con las cuentas reales, abrir los tableros desde puestos operativos y verificar una ruta de Impresión → Mili → destino. Los tableros son de consulta. Los datos de cobranza de Recepción quedan limitados a Recepción y Administración.

## Reversión

Guardar un respaldo verificable de la base y la publicación previa. Si se revierte la aplicación, conservar la columna y la restricción ampliada cuando existan órdenes o eventos de Mili. Antes de volver a una versión que desconozca esa etapa, terminar y transferir desde la versión que sí la reconoce los folios activos de Mili. Carlos debe validar que la etapa quede vacía y que el historial siga accesible. No eliminar movimientos ni restaurar encima de una base que ya haya recibido operaciones nuevas sin conciliarlas.

Para revertir únicamente el ajuste de Mele, usar los identificadores y estados del respaldo previo. Si las filas siguen en el estado producido por el script 80, restaurar en una transacción los valores previos de `Usuarios.tipo` y `Usuarios.estado` de esas dos cuentas. Conservar las claves y todos los movimientos.

Para revertir el alta de Brandon, inactivar el identificador devuelto por el script 90 si fue dado de alta o reactivado en esa ejecución. Si se reutilizó una cuenta ya activa, el script no cambió sus datos. Conservar su fila y los movimientos que se hayan registrado.

## Verificación

- Migración 70 aplicada dos veces en `ImpresosBD_Integracion_Bloque2`, con comprobación de integridad satisfactoria.
- Cinco recorridos de Impresión y Mili comprobados mediante la lógica de la aplicación. Se verificaron el bloqueo de salida antes de finalizar Mili, el registro de tipo de proceso y la conservación de responsables, tiempos e historial separados.
- Los botones WPF abrieron los cuatro tableros para los ocho perfiles y se verificó la separación del alcance financiero. Se comprobó el cambio de vista TV desde el método que utiliza F11.
- Alta y edición mediante el mismo formulario WPF en NORMAL y LONA/VINIL. Ambos PDF conservan el número de folio y cada alta conserva un único movimiento con el receptor seleccionado.
- Se comprobó el cierre de Terminado con dos participantes y el alcance de Jefatura con una cuenta configurada solo en la copia de ensayo. Inventario queda accesible con los permisos operativos existentes.
- En la copia aislada, el script 90 dio de alta a Brandon y la segunda ejecución conservó su cuenta. Se verificó el inicio de sesión mediante la lógica de la aplicación, la aparición en el selector de Terminado y la ausencia de permisos operativos de Impresión.
- Los binarios, capturas, trazas de ensayo y configuración aislada se conservan en `D:\ImpresosAlvarez_Desarrollo\verificacion\Bloque2_Git_29fca4d`, fuera de Git.
