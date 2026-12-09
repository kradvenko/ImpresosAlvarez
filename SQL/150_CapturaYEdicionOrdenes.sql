-- Quinto bloque. Producción requiere confirmar servidor, base y autorización.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado sysname=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR CONVERT(nvarchar(128),SERVERPROPERTY('ServerName'))<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
    THROW 51500,N'Confirma el destino y autoriza el cambio antes de continuar.',1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.OrdenLonaDetalle',N'U') IS NULL
        CREATE TABLE dbo.OrdenLonaDetalle(
            id_orden int NOT NULL CONSTRAINT PK_OrdenLonaDetalle PRIMARY KEY REFERENCES dbo.Ordenes(id_orden),
            lona bit NOT NULL, vinil bit NOT NULL, otro bit NOT NULL,
            medida_otro nvarchar(100) NULL, observaciones_otro nvarchar(500) NULL,
            otros_vinil nvarchar(500) NULL, correo nvarchar(254) NULL,
            CONSTRAINT CK_OrdenLonaDetalle_Material CHECK(lona=1 OR vinil=1 OR otro=1)
        );
    IF OBJECT_ID(N'dbo.EdicionOrden',N'U') IS NULL
        CREATE TABLE dbo.EdicionOrden(
            id_edicion bigint IDENTITY NOT NULL CONSTRAINT PK_EdicionOrden PRIMARY KEY,
            id_orden int NOT NULL REFERENCES dbo.Ordenes(id_orden), id_usuario int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
            fecha_utc datetime2(0) NOT NULL CONSTRAINT DF_EdicionOrden_Fecha DEFAULT SYSUTCDATETIME(),
            campo nvarchar(80) NOT NULL, anterior nvarchar(max) NULL, nuevo nvarchar(max) NULL
        );
    IF OBJECT_ID(N'dbo.ReactivacionOrden',N'U') IS NULL
        CREATE TABLE dbo.ReactivacionOrden(
            id_reactivacion bigint IDENTITY NOT NULL CONSTRAINT PK_ReactivacionOrden PRIMARY KEY,
            id_orden int NOT NULL REFERENCES dbo.Ordenes(id_orden), id_usuario int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
            fecha_utc datetime2(0) NOT NULL CONSTRAINT DF_ReactivacionOrden_Fecha DEFAULT SYSUTCDATETIME(),
            cancelada_utc datetime2(0) NOT NULL, id_cancelador int NOT NULL,
            motivo_cancelacion nvarchar(400) NOT NULL, motivo_reactivacion nvarchar(400) NOT NULL,
            estado_restaurado nvarchar(30) NOT NULL
        );
    IF COL_LENGTH(N'dbo.CancelacionOrden',N'reactivada_utc') IS NULL
        ALTER TABLE dbo.CancelacionOrden ADD reactivada_utc datetime2(0) NULL;
    IF OBJECT_ID(N'dbo.MovimientoAdministrativoOrden',N'U') IS NULL
        CREATE TABLE dbo.MovimientoAdministrativoOrden(
            id_movimiento bigint IDENTITY NOT NULL CONSTRAINT PK_MovimientoAdministrativoOrden PRIMARY KEY,
            id_orden int NOT NULL REFERENCES dbo.Ordenes(id_orden), id_usuario int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
            fecha_utc datetime2(0) NOT NULL CONSTRAINT DF_MovimientoAdministrativoOrden_Fecha DEFAULT SYSUTCDATETIME(),
            origen nvarchar(30) NOT NULL, destino nvarchar(30) NOT NULL,
            id_responsable int NULL, inicio_utc datetime2(0) NULL, fin_utc datetime2(0) NULL,
            detalle nvarchar(max) NULL
        );
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
