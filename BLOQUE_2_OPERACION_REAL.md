# Segundo bloque de operación real

## Integración para Carlos

1. Revisar la rama `correcciones/operacion-real-bloque-2`, basada en `29fca4d`. El cambio `eae9458` del primer bloque ya está integrado en ese historial.
2. Verificar en una restauración que están presentes las estructuras operativas de las entregas anteriores. Aplicar `SQL/70_Subproceso_Mili.sql` antes de publicar el ejecutable. El script requiere indicar servidor, base y autorización explícitos. Agrega `tipo_proceso` a `TrabajoProduccionPruebas` y amplía su restricción de área con `MILI`. Usa una transacción, se puede volver a ejecutar y conserva las filas.
3. Ejecutar `SQL/80_CuentaUnicaMele.sql` en la misma ventana autorizada y con el sistema cerrado. Conserva como Jefatura la cuenta que operaba en Impresión y deja inactiva la cuenta duplicada de Terminado. Ambas conservan su identificador, contraseña e historial. El script devuelve las dos cuentas de Mele y consulta si Brandon existe. Si Brandon figura activo con perfil Terminado o Taller, el selector lo incorpora por nombre. Si está registrado con otro nombre, configurar `Entorno.Colaborador.TERMINADO.Brandon` con su identificador confirmado y un perfil autorizado. Si no existe, dar de alta su cuenta mediante el procedimiento autorizado de personal, con perfil Terminado y una clave entregada por privado. La copia ensayada incluyó a los cuatro receptores y a diez participantes de Terminado, sin una cuenta local identificable como Brandon.
4. Publicar con la configuración de producción aprobada por Carlos. La rama conserva los formularios fiscales y la configuración original del repositorio. La compilación de ensayo usa integración aislada, LocalDB y carpetas del ADATA. `Entorno.EquipoMili` puede limitar el equipo operativo por nombres canónicos separados por punto y coma. Administración y Jefatura conservan su supervisión.
5. Antes de liberar, comprobar los selectores con las cuentas reales, abrir los tableros desde puestos operativos y verificar una ruta de Impresión → Mili → destino. Los tableros son de consulta. Los datos de cobranza de Recepción quedan limitados a Recepción y Administración.

## Reversión

Guardar un respaldo verificable de la base y la publicación previa. Si se revierte la aplicación, conservar la columna y la restricción ampliada cuando existan órdenes o eventos de Mili. Antes de volver a una versión que desconozca esa etapa, terminar y transferir desde la versión que sí la reconoce los folios activos de Mili. Carlos debe validar que la etapa quede vacía y que el historial siga accesible. No eliminar movimientos ni restaurar encima de una base que ya haya recibido operaciones nuevas sin conciliarlas.

Para revertir únicamente el ajuste de Mele, usar los identificadores y estados del respaldo previo. Si las filas siguen en el estado producido por el script 80, restaurar en una transacción los valores previos de `Usuarios.tipo` y `Usuarios.estado` de esas dos cuentas. Conservar las claves y todos los movimientos.

## Verificación

- Migración 70 aplicada dos veces en `ImpresosBD_Integracion_Bloque2`, con comprobación de integridad satisfactoria.
- Cinco recorridos de Impresión y Mili comprobados mediante la lógica de la aplicación. Se verificaron el bloqueo de salida antes de finalizar Mili, el registro de tipo de proceso y la conservación de responsables, tiempos e historial separados.
- Los botones WPF abrieron los cuatro tableros para los ocho perfiles y se verificó la separación del alcance financiero. Se comprobó el cambio de vista TV desde el método que utiliza F11.
- Alta y edición mediante el mismo formulario WPF en NORMAL y LONA/VINIL. Ambos PDF conservan el número de folio y cada alta conserva un único movimiento con el receptor seleccionado.
- Se comprobó el cierre de Terminado con dos participantes y el alcance de Jefatura con una cuenta configurada solo en la copia de ensayo. Inventario queda accesible con los permisos operativos existentes.
- Los binarios, capturas, trazas de ensayo y configuración aislada se conservan en `D:\ImpresosAlvarez_Desarrollo\verificacion\Bloque2_Git_29fca4d`, fuera de Git.
