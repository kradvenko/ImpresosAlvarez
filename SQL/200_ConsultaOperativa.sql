-- 200. Solo tras 190 y autorización independiente. Requiere conexión exclusiva y respaldo comprobado.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
 THROW 52000,N'Confirma servidor, base y autorización.',1;
IF @@TRANCOUNT<>0 OR CONVERT(int,SERVERPROPERTY('ProductMajorVersion'))<14
 THROW 52001,N'Se requiere SQL Server 2017 o superior sin transacciones abiertas.',1;
BEGIN TRY
 BEGIN TRANSACTION;
 IF (SELECT COUNT(*) FROM sys.views WHERE schema_id=SCHEMA_ID('dbo') AND name IN
 ('IA_Comercial_Ordenes','IA_Comercial_Colaboradores','IA_Comercial_Diseno','IA_Comercial_Maquila',
 'IA_Comercial_Maquinas','IA_Comercial_MovimientosDiseno','IA_Comercial_MovimientosTaller',
 'IA_Comercial_Participantes','IA_Comercial_ParticipacionTerminado','IA_Comercial_Tramos'))<>10
 OR NOT EXISTS(SELECT 1 FROM sys.database_principals WHERE name='IA_ComercialLectura' AND type='R')
 THROW 52002,N'Verifica el script 190 antes de continuar.',1;
 -- Identidades conocidas. Detener ante diferencias entre bases. Nunca resolver por coincidencia parcial.
 IF (SELECT COUNT(*) FROM dbo.Usuarios u WITH(UPDLOCK,HOLDLOCK)
  JOIN dbo.ColaboradorOperativo c ON c.id_usuario=u.id_usuario
  JOIN dbo.ColaboradorDepartamento d WITH(UPDLOCK,HOLDLOCK) ON d.id_usuario=u.id_usuario
  WHERE u.estado='ACTIVO' AND
  ((REPLACE(LTRIM(RTRIM(u.nombre)),N'.',N'') COLLATE Latin1_General_100_CI_AI=REPLACE(c.nombre,N'.',N'') AND
    ((u.id_usuario=8 AND c.nombre COLLATE Latin1_General_100_CI_AI=N'VICTOR' AND d.area='ADMIN' AND u.tipo IN ('ADMIN','ADMINISTRACION'))
     OR (u.id_usuario=15 AND REPLACE(c.nombre,N'.',N'') COLLATE Latin1_General_100_CI_AI=N'VICTOR JR' AND d.area='RECEPCION' AND u.tipo='RECEPCION')))
   -- Solo la cuenta VICTOR (8) y el alias exacto de su titular, con la misma área y tipo.
   OR (u.id_usuario=8 AND d.area='ADMIN' AND u.tipo IN ('ADMIN','ADMINISTRACION')
    AND u.nombre COLLATE Latin1_General_100_BIN2=N'VICTOR' AND DATALENGTH(CONVERT(nvarchar(max),u.nombre))=DATALENGTH(N'VICTOR')
    AND c.nombre COLLATE Latin1_General_100_BIN2=N'Sr Víctor' AND DATALENGTH(CONVERT(nvarchar(max),c.nombre))=DATALENGTH(N'Sr Víctor'))))<>2
 OR EXISTS(SELECT 1 FROM dbo.ColaboradorDepartamento WHERE (area='ADMIN' AND id_usuario<>8) OR (area='ADMINJR' AND id_usuario<>15))
 THROW 52003,N'Identidades o permisos distintos. Detener y validar el catálogo.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.AccesoDepartamento WITH(UPDLOCK,HOLDLOCK) WHERE area='ADMINJR')
  INSERT dbo.AccesoDepartamento(area) VALUES(N'ADMINJR');
 ELSE IF NOT EXISTS(SELECT 1 FROM dbo.ColaboradorDepartamento WHERE area='ADMINJR' AND id_usuario=15)
  THROW 52004,N'Perfil existente sin titular verificado.',1;
 IF NOT EXISTS(SELECT 1 FROM dbo.ColaboradorDepartamento WHERE area='ADMINJR' AND id_usuario=15)
  INSERT dbo.ColaboradorDepartamento(area,id_usuario) VALUES('ADMINJR',15);

 -- Misma definición de existencias y unidad de MaterialesDesarrollo.Consultar.
 IF DATABASE_PRINCIPAL_ID(N'IA_InventarioLectura') IS NULL
 BEGIN
  IF OBJECT_ID('dbo.IA_Comercial_Existencias') IS NOT NULL OR OBJECT_ID('dbo.IA_Comercial_Materiales') IS NOT NULL
   THROW 52005,N'Conflicto de nombres de consulta.',1;
  EXEC(N'CREATE ROLE IA_InventarioLectura AUTHORIZATION dbo');
 END
 ELSE IF NOT EXISTS(SELECT 1 FROM sys.database_principals WHERE name='IA_InventarioLectura' AND type='R')
 OR OBJECT_ID('dbo.IA_Comercial_Existencias','V') IS NULL OR OBJECT_ID('dbo.IA_Comercial_Materiales','V') IS NULL
 OR EXISTS(SELECT 1 FROM sys.database_permissions WHERE grantee_principal_id=DATABASE_PRINCIPAL_ID('IA_InventarioLectura')
 AND (class<>1 OR major_id NOT IN(OBJECT_ID('dbo.IA_Comercial_Existencias'),OBJECT_ID('dbo.IA_Comercial_Materiales')) OR permission_name<>'SELECT' OR state<>'G'))
 OR EXISTS(SELECT 1 FROM sys.database_role_members WHERE member_principal_id=DATABASE_PRINCIPAL_ID('IA_InventarioLectura'))
 THROW 52006,N'Revisa el rol y los permisos de consulta de materiales.',1;

 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Existencias AS
 SELECT i.id_insumo,i.descripcion,i.stock existencia,COALESCE(NULLIF(p.unidad,N''''),c.unidad,N'''') unidad,
 COALESCE(c.grupo,g.nombre,N'''') categoria,p.minimo,p.objetivo
 FROM dbo.Insumos i LEFT JOIN dbo.ControlStockPruebas p ON p.id_insumo=i.id_insumo
 LEFT JOIN dbo.Categorias g ON g.id_categoria=i.id_categoria
 LEFT JOIN dbo.CatalogoPapelPruebas c ON c.id_insumo=i.id_insumo WHERE i.estado=N''ACTIVO'';');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Materiales AS
 SELECT m.id_movimiento,m.id_orden,m.id_insumo,m.id_actor,m.area,m.tipo,m.cantidad,
 m.antes,m.despues,m.despues-m.antes variacion,m.instante_utc
 FROM dbo.MovimientoMaterialPruebas m;');
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Existencias TO IA_InventarioLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Materiales TO IA_InventarioLectura;
 IF EXISTS(SELECT id_insumo FROM dbo.IA_Comercial_Existencias GROUP BY id_insumo HAVING COUNT(*)>1)
 THROW 52007,N'Hay más de una ficha por insumo. Verifica el catálogo.',1;
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
END CATCH;