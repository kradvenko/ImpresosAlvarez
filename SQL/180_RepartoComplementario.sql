-- 180: Habilitación independiente para Reparto. Requiere 100 y 170.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51800,N'Confirma el destino y la autorización de Reparto complementario.',1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.ColaboradorOperativo',N'U') IS NULL
       OR OBJECT_ID(N'dbo.ColaboradorDepartamento',N'U') IS NULL
       OR OBJECT_ID(N'dbo.AccesoDepartamento',N'U') IS NULL
        THROW 51801,N'Faltan las estructuras del catálogo de personal del script 100.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.AccesoDepartamento WHERE area=N'REPARTO' AND huella IS NULL)
        THROW 51802,N'Falta la configuración sin acceso de Reparto del script 170.',1;

    -- Ejecutar la inicialización sólo cuando se crea la columna.
    -- Se conserva la autorización anterior, incluso para futuras reactivaciones.
    IF COL_LENGTH(N'dbo.ColaboradorOperativo',N'habilitado_reparto') IS NULL
    BEGIN
        ALTER TABLE dbo.ColaboradorOperativo ADD habilitado_reparto bit NOT NULL
            CONSTRAINT DF_ColaboradorOperativo_Reparto DEFAULT (0) WITH VALUES;
        EXEC sys.sp_executesql N'
            UPDATE p SET habilitado_reparto=1
            FROM dbo.ColaboradorOperativo p
            WHERE EXISTS(SELECT 1 FROM dbo.ColaboradorDepartamento d
              WHERE d.id_usuario=p.id_usuario AND d.area IN(N''RECEPCION'',N''REPARTO''));';
    END;
    IF NOT EXISTS(SELECT 1 FROM sys.columns WHERE object_id=OBJECT_ID(N'dbo.ColaboradorOperativo')
        AND name=N'habilitado_reparto' AND system_type_id=104 AND is_nullable=0)
        THROW 51803,N'La columna de habilitación existente no tiene la definición esperada.',1;
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;