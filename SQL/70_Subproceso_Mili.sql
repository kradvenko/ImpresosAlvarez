-- Not for automatic startup. Set the exact server and database only for an authorized run.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51000,N'Confirma el destino y la autorización antes de habilitar Mili.',1;

DECLARE @trabajo int=OBJECT_ID(N'dbo.TrabajoProduccionPruebas',N'U');
DECLARE @ordenes int=OBJECT_ID(N'dbo.Ordenes',N'U');
IF @trabajo IS NULL OR @ordenes IS NULL OR OBJECT_ID(N'dbo.EventosProduccionPruebas',N'U') IS NULL
    THROW 51001,N'Falta la estructura operativa base.',1;
IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=@ordenes AND name=N'estado'
  AND ((system_type_id IN(167,175) AND max_length>=4) OR (system_type_id IN(231,239) AND max_length>=8) OR max_length=-1))
    THROW 51002,N'El estado original no admite el contrato esperado.',1;
IF EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=@ordenes AND definition LIKE N'%estado%' AND definition NOT LIKE N'%MILI%')
    THROW 51003,N'Revisar las restricciones originales del estado antes de continuar.',1;
IF COL_LENGTH(N'dbo.TrabajoProduccionPruebas',N'tipo_proceso') IS NOT NULL
 AND NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=@trabajo AND name=N'tipo_proceso'
    AND system_type_id=231 AND max_length=120 AND is_nullable=1 AND is_computed=0)
    THROW 51004,N'El tipo de proceso ya existe con otra definición.',1;

BEGIN TRY
 BEGIN TRANSACTION;
 DECLARE @restringeArea TABLE (nombre sysname NOT NULL, definicion nvarchar(max) NOT NULL);
 INSERT @restringeArea SELECT name,definition FROM sys.check_constraints
 WHERE parent_object_id=@trabajo AND definition LIKE N'%area%';
 IF (SELECT COUNT(*) FROM @restringeArea)<>1
    THROW 51005,N'Revisar las restricciones de área existentes.',1;
 DECLARE @previo sysname, @definicion nvarchar(max);
 SELECT @previo=nombre,@definicion=definicion FROM @restringeArea;
 -- SQL Server puede presentar el antiguo IN como expresiones = separadas por OR.
 DECLARE @canon nvarchar(max)=UPPER(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(@definicion,N'[',N''),N']',N''),N'(',N''),N')',N''),N' ',N''),CHAR(9),N''));
 IF @canon NOT IN(N'AREAINN''IMPRESION'',N''TERMINADO''',
    N'AREAINN''TERMINADO'',N''IMPRESION''',N'AREA=N''TERMINADO''ORAREA=N''IMPRESION''',N'AREA=N''IMPRESION''ORAREA=N''TERMINADO''')
  AND @previo<>N'CK_TrabajoProduccion_AreaConMili'
    THROW 51006,N'La restricción de área original no coincide con la ensayada.',1;

 IF @previo<>N'CK_TrabajoProduccion_AreaConMili'
 BEGIN
  DECLARE @quitar nvarchar(max)=N'ALTER TABLE dbo.TrabajoProduccionPruebas DROP CONSTRAINT '+QUOTENAME(@previo)+N';';
  EXEC sys.sp_executesql @quitar;
  ALTER TABLE dbo.TrabajoProduccionPruebas WITH CHECK ADD CONSTRAINT CK_TrabajoProduccion_AreaConMili
    CHECK(area IN(N'IMPRESION',N'MILI',N'TERMINADO'));
 END
 ELSE IF @definicion NOT LIKE N'%MILI%' OR @definicion NOT LIKE N'%IMPRESION%' OR @definicion NOT LIKE N'%TERMINADO%'
   THROW 51007,N'La restricción instalada requiere revisión.',1;

 IF COL_LENGTH(N'dbo.TrabajoProduccionPruebas',N'tipo_proceso') IS NULL
    ALTER TABLE dbo.TrabajoProduccionPruebas ADD tipo_proceso nvarchar(60) NULL;

 COMMIT;
END TRY
BEGIN CATCH
 IF @@TRANCOUNT>0 ROLLBACK;
 THROW;
END CATCH;
