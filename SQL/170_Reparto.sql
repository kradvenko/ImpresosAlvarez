SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51700,N'Confirma el destino y autoriza el catálogo de Reparto.',1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.AccesoDepartamento',N'U') IS NULL OR OBJECT_ID(N'dbo.ColaboradorDepartamento',N'U') IS NULL
        THROW 51701,N'Falta el catálogo de personal del script 100.',1;
    IF EXISTS(SELECT 1 FROM dbo.AccesoDepartamento WITH(UPDLOCK,HOLDLOCK) WHERE area=N'REPARTO' AND huella IS NOT NULL)
        THROW 51702,N'Reparto ya tiene una credencial configurada. Revisa el catálogo antes de continuar.',1;
    IF NOT EXISTS(SELECT 1 FROM dbo.AccesoDepartamento WITH(UPDLOCK,HOLDLOCK) WHERE area=N'REPARTO')
        INSERT dbo.AccesoDepartamento(area) VALUES(N'REPARTO');
    IF OBJECT_ID(N'dbo.CK_AccesoDepartamento_RepartoSinClave',N'C') IS NULL
        ALTER TABLE dbo.AccesoDepartamento WITH CHECK ADD CONSTRAINT CK_AccesoDepartamento_RepartoSinClave
        CHECK(area<>N'REPARTO' OR huella IS NULL);
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
