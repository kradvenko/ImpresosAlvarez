-- Requiere las migraciones operativas anteriores y un destino autorizado.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51040,N'Confirma el destino y la autorización del catálogo de personal.',1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF OBJECT_ID(N'dbo.Usuarios',N'U') IS NULL OR OBJECT_ID(N'dbo.FlujoDisenoPruebas',N'U') IS NULL
        THROW 51041,N'Faltan las estructuras operativas previas.',1;

    IF OBJECT_ID(N'dbo.AccesoDepartamento',N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.AccesoDepartamento(
            area nvarchar(12) NOT NULL CONSTRAINT PK_AccesoDepartamento PRIMARY KEY,
            huella varchar(100) NULL,
            revision uniqueidentifier NOT NULL CONSTRAINT DF_AccesoDepartamento_Revision DEFAULT NEWID(),
            cambiado_utc datetime2(0) NULL,
            id_modificado_por int NULL REFERENCES dbo.Usuarios(id_usuario)
        );
        INSERT dbo.AccesoDepartamento(area) VALUES
            (N'RECEPCION'),(N'DISENO'),(N'IMPRESION'),(N'TERMINADO'),(N'INVENTARIO'),(N'CONTABILIDAD'),(N'MELE'),(N'ADMIN');
    END;
    IF OBJECT_ID(N'dbo.ColaboradorOperativo',N'U') IS NULL
        CREATE TABLE dbo.ColaboradorOperativo(
            id_usuario int NOT NULL CONSTRAINT PK_ColaboradorOperativo PRIMARY KEY REFERENCES dbo.Usuarios(id_usuario),
            nombre nvarchar(50) COLLATE Latin1_General_100_CI_AI NOT NULL CONSTRAINT UQ_ColaboradorOperativo_Nombre UNIQUE
        );
    IF OBJECT_ID(N'dbo.ColaboradorDepartamento',N'U') IS NULL
        CREATE TABLE dbo.ColaboradorDepartamento(
            id_usuario int NOT NULL REFERENCES dbo.ColaboradorOperativo(id_usuario),
            area nvarchar(12) NOT NULL REFERENCES dbo.AccesoDepartamento(area),
            CONSTRAINT PK_ColaboradorDepartamento PRIMARY KEY(area,id_usuario)
        );
    IF COL_LENGTH(N'dbo.FlujoDisenoPruebas',N'id_responsable_operativo') IS NULL
        ALTER TABLE dbo.FlujoDisenoPruebas ADD id_responsable_operativo int NULL
            CONSTRAINT FK_FlujoDiseno_ResponsableOperativo REFERENCES dbo.Usuarios(id_usuario);
    IF COL_LENGTH(N'dbo.Ordenes',N'id_receptor_operativo') IS NULL
        ALTER TABLE dbo.Ordenes ADD id_receptor_operativo int NULL
            CONSTRAINT FK_Ordenes_ReceptorOperativo REFERENCES dbo.Usuarios(id_usuario);
    IF COL_LENGTH(N'dbo.MovimientosDisenoPruebas',N'id_responsable_operativo') IS NULL
        ALTER TABLE dbo.MovimientosDisenoPruebas ADD id_responsable_operativo int NULL
            CONSTRAINT FK_MovimientosDiseno_ResponsableOperativo REFERENCES dbo.Usuarios(id_usuario);
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
