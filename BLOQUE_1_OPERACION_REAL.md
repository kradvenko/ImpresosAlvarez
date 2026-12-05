# Bloque 1 de correcciones operativas de Impresos Álvarez

## Integración

- La aplicación reconoce el tipo existente ADMINISTRACION como ADMIN. El mapeo es de sesión y conserva los tipos y las claves de la base. Los perfiles departamentales mantienen sus permisos. Confirmar este alcance al revisar la publicación.
- Los selectores de Diseño y de Impresión usan cuentas activas en Usuarios. El acceso genérico del departamento queda fuera de la lista de responsables. Si no coincide el alias con el nombre de la cuenta, configurar en la instalación un identificador real por cada persona. Ejemplos de claves son Entorno.Colaborador.DISENO.Giovanni y Entorno.Colaborador.IMPRESION.Miriam. Sus valores son los id_usuario confirmados. Una cuenta con nombre parecido o una cuenta genérica no sirve de sustituto.
- La incorporación se hace por folio al asignar o tomar un trabajo activo. Se comprueba el departamento actual y que el folio no esté cancelado. El alta del flujo y la asignación comparten una transacción. Si existen tiempos anteriores en la etapa, el sistema conserva la operación original y pide revisar el caso. No se necesita una carga masiva ni una migración de estructura adicional.
- Las notas y cotizaciones usan C:\Impresos\Cotizaciones\<folio>.pdf en producción y una carpeta dentro de la instalación en pruebas. Corte Diario abre el PDF existente si es legible. Regenerar un PDF desde esa opción no crea otro folio ni modifica cobros. Se conservan los formatos de las notas y los documentos fiscales quedan fuera de esta corrección.

## Recuperación de PDFs anteriores

En cada computadora, revisar en solo lectura C:\Impresos\Documentos y C:\Impresos\Cotizaciones. Identificar nombres de nota como Cotizacion_, CotizacionReimpresion_ u OrdenNotaVenta_ seguidos de un folio. Los archivos con nombre ambiguo requieren verificar su tipo y folio antes de incluirlos.

Registrar ruta original, folio, tamaño y SHA-256. Respaldar los candidatos y verificar de nuevo los hashes. Para cada folio, comparar todos los candidatos y el archivo que ya exista en el destino. Si las huellas coinciden, basta conservar una copia en el destino. Si difieren, detener ese caso y conservar ambas versiones para revisión. Tras la autorización, copiar los archivos aprobados como <folio>.pdf sin sobrescribir. Comprobar los hashes de las copias. Mantener los originales hasta que el usuario apruebe el resultado.

## Reversión

Conservar el instalador anterior en ClickOnce y la configuración anterior de la aplicación. Si se revierte la publicación, conservar los registros ya generados. Antes de volver a una versión anterior, comprobar cómo continuarán los folios que ya quedaron incorporados al flujo. Los archivos rescatados siguen su propio inventario de respaldo y verificación.

## Verificación en ADATA

- Se restauró una copia independiente de integración y se probó con autenticación de Windows contra LocalDB. Giovanni y Miriam se habilitaron únicamente en esa copia de ensayo.
- Se verificó la navegación de Administración, el ajuste del texto a 1366 × 768 y que Impresión conserve sus restricciones. Diseño, Plotter e Impresión se probaron a través de la lógica de la aplicación, incluyendo alta del flujo, asignación y conservación de los tiempos al reasignar. Se comprobó el rechazo de una incorporación repetida y la reversión transaccional.
- El equipo revisado no tiene la carpeta C:\Impresos\Documentos. Los folios 47083 y 47090 no aparecieron en Cotizaciones de este equipo. Falta hacer el inventario en el equipo que generó esos archivos antes de proponer cualquier traslado.
- Queda pendiente que el equipo de la imprenta confirme las cuentas reales de Giovanni y Miriam, aplique la configuración que corresponda a Mele y confirme la actualización de los tableros y la apertura de notas reales tras publicar.
