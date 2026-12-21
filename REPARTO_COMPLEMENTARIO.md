# Reparto como función complementaria

Base de integración: main 0cd358e (incluye d8e21b4). Rama mejoras/reparto-complementario.

## Uso

En Administración → Usuarios, seleccionar el colaborador, marcar o retirar Habilitado para Reparto y pulsar Guardar colaborador. La columna Reparto refleja el estado y el filtro Habilitados para Reparto permite consultarlos. El área principal y otras membresías de acceso se mantienen. Un colaborador inactivo queda fuera del selector de entrega; al reactivarlo, recupera la habilitación que tenía guardada. El historial de entregas conserva el id_usuario original.

Seguimiento de órdenes consulta los colaboradores activos y habilitados, refresca la lista mientras se elige a la persona y comprueba la habilitación nuevamente dentro de la transacción de entrega. Las operaciones de entrega conservan los permisos de Recepción y Administración. No se configura una contraseña ni acceso de sesión para Reparto.

## SQL

180_RepartoComplementario.sql agrega únicamente dbo.ColaboradorOperativo.habilitado_reparto bit NOT NULL DEFAULT 0. Requiere los catálogos de los scripts 100 y 170. Al instalarlo, activa una sola vez las identidades ya registradas en Recepción o Reparto para conservar las autorizaciones anteriores; los inactivos sólo podrán aparecer tras reactivarse. Las membresías antiguas de Reparto se conservan. La columna es independiente de ellas y de todos los perfiles.

El script usa instrucciones compatibles con SQL Server 2017. El ensayo se ejecutó en LocalDB, no en un servidor 2017 remoto. Es repetible y preserva las desactivaciones posteriores. Tiene guardas de destino y autorización; para una futura ejecución de producción, completar los valores de servidor, base y autorización sólo después de verificar la identidad de SQL, contar con respaldo y autorización expresa. Instalar el script antes de publicar el cliente.

Script de consulta en Drive: https://drive.google.com/file/d/1kNiDj8C4A01d3eV_ZCoD-ejys-AWQWQw/view
SHA-256: E847DB0073E61CFA1763F7F6E480F75459C1E697C281902801644B8524D21213

## Verificación

- Compilación Release exitosa sobre main de Carlos.
- En la base aislada ImpresosBD_Integracion_MejorasOperativas, nueve autorizaciones anteriores heredadas. Mediante la interfaz se habilitaron y deshabilitaron perfiles de Recepción, Diseño, Impresión, Terminado, Inventario, Jefatura, Administración y Reparto. Contabilidad se comprobó con un colaborador ficticio porque en esta copia no había uno activo. Se cotejaron identidad, tipo, estado, contraseña almacenada (por hash, sin mostrarla) y membresías de las cuentas existentes; no se duplicaron usuarios.
- Se comprobó la casilla, filtro, desactivación/reactivación, exclusión de inactivos, y que Reparto no aparezca como acceso de sesión ni contraseña por área.
- Desde Seguimiento se registró una orden NORMAL ficticia entregada por Jorge (Diseño) y se verificó su registro histórico después de retirar la habilitación. Se verificó que el selector abierto refleje las altas y bajas. Se registró además una orden LONA/VINIL ficticia del flujo anterior entregada por un colaborador de Terminado. Se comprobó el rechazo transaccional de la autorización revocada.
- Se reejecutó el script dentro de una transacción de ensayo y se comprobó que no restaure una autorización deshabilitada; se revirtió únicamente esa modificación de prueba.
- Se aplicó el script 180 en la base habitual ImpresosBD_Integracion_Bloque4 tras respaldarla. Cuatro colaboradores habilitados heredados, los cuatro activos. Se conservaron 108 usuarios, 38 membresías y 51,903 registros de entrega. Los respaldos de ambas bases se verificaron con RESTORE VERIFYONLY WITH CHECKSUM en C:\Users\personal\Documents\Codex\2026-12-21\Respaldo_Reparto.
- Capturas de las pantallas WPF reales disponibles en el paquete de ADATA. Facturación, CFDI, timbrado, folios fiscales y base de producción quedaron intactos.

## Reversión

El acceso Abrir Impresos Alvarez - ANTES REPARTO COMPLEMENTARIO.lnk abre la compilación anterior. Al revertir el cliente, su selector antiguo vuelve a utilizar los criterios previos; la columna nueva y sus habilitaciones permanecen en la base para recuperar la actualización. Conservar los registros de entrega posteriores. No eliminar la columna ni restaurar una base sobre datos más recientes por una reversión de cliente.