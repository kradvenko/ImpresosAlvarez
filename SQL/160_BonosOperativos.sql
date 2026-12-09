-- Quinto bloque. Bonos operativos. No accede a objetos fiscales.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado sysname=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR CONVERT(nvarchar(128),SERVERPROPERTY('ServerName'))<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
    THROW 51600,N'Confirma el servidor, la base y la autorización.',1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.ConfigBonoOperativo',N'U') IS NULL
        CREATE TABLE dbo.ConfigBonoOperativo(
            id tinyint NOT NULL CONSTRAINT PK_ConfigBonoOperativo PRIMARY KEY CHECK(id=1),
            porcentaje decimal(7,4) NOT NULL CHECK(porcentaje BETWEEN 0 AND 100),
            id_usuario int NULL REFERENCES dbo.Usuarios(id_usuario),
            fecha_utc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME()
        );
    IF NOT EXISTS(SELECT 1 FROM dbo.ConfigBonoOperativo WITH(UPDLOCK,HOLDLOCK) WHERE id=1)
        INSERT dbo.ConfigBonoOperativo(id,porcentaje) VALUES(1,1);
    IF OBJECT_ID(N'dbo.BonoOrdenOperativo',N'U') IS NULL
        CREATE TABLE dbo.BonoOrdenOperativo(
            id_orden int NOT NULL CONSTRAINT PK_BonoOrdenOperativo PRIMARY KEY REFERENCES dbo.Ordenes(id_orden),
            total_orden decimal(18,2) NOT NULL, porcentaje decimal(7,4) NOT NULL, total_bono decimal(18,2) NOT NULL,
            id_autoriza int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
            autorizado_utc datetime2(0) NOT NULL DEFAULT SYSUTCDATETIME(), evidencia_cobro nvarchar(350) NOT NULL,
            id_registra_pago int NULL REFERENCES dbo.Usuarios(id_usuario),
            pagado_utc datetime2(0) NULL, referencia_pago nvarchar(350) NULL
        );
    IF OBJECT_ID(N'dbo.DetalleBonoOrdenOperativo',N'U') IS NULL
        CREATE TABLE dbo.DetalleBonoOrdenOperativo(
            id_orden int NOT NULL REFERENCES dbo.BonoOrdenOperativo(id_orden),
            area nvarchar(20) NOT NULL, id_colaborador int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
            valor_atribuido decimal(18,2) NOT NULL, bono decimal(18,2) NOT NULL,
            CONSTRAINT PK_DetalleBonoOrdenOperativo PRIMARY KEY(id_orden,area,id_colaborador)
        );
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
