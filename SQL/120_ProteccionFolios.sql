-- Instalar con todas las estaciones cerradas. No renumera documentos históricos.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
    THROW 51050,N'Confirma el servidor, la base y la autorización para proteger los folios.',1;

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.OperacionGuardado',N'U') IS NULL
        CREATE TABLE dbo.OperacionGuardado(
            familia varchar(5) NOT NULL,
            solicitud uniqueidentifier NOT NULL,
            id_documento int NOT NULL,
            folio nvarchar(50) NOT NULL,
            CONSTRAINT PK_OperacionGuardado PRIMARY KEY(familia,solicitud)
        );

    IF OBJECT_ID(N'dbo.ReservaFactura',N'U') IS NULL
        CREATE TABLE dbo.ReservaFactura(
            solicitud uniqueidentifier NOT NULL CONSTRAINT PK_ReservaFactura PRIMARY KEY,
            id_contribuyente int NOT NULL REFERENCES dbo.Contribuyentes(id_contribuyente),
            serie nvarchar(24) NOT NULL,
            folio int NOT NULL,
            estado varchar(10) NOT NULL CONSTRAINT CK_ReservaFactura_Estado CHECK(estado IN('PREPARADA','ENVIADA','GUARDADA','ABANDONADA')),
            creada_utc datetime2(0) NOT NULL CONSTRAINT DF_ReservaFactura_Creada DEFAULT SYSUTCDATETIME(),
            cambiada_utc datetime2(0) NULL,
            id_factura int NULL REFERENCES dbo.Facturas(id_factura),
            CONSTRAINT UQ_ReservaFactura_Folio UNIQUE(id_contribuyente,folio)
        );

    IF OBJECT_ID(N'dbo.IA_ProtegerFolioOrdenes',N'TR') IS NULL
        EXEC(N'CREATE TRIGGER dbo.IA_ProtegerFolioOrdenes ON dbo.Ordenes AFTER INSERT, UPDATE AS BEGIN SET NOCOUNT ON; END;');
    EXEC(N'ALTER TRIGGER dbo.IA_ProtegerFolioOrdenes ON dbo.Ordenes
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(
        SELECT 1 FROM inserted i LEFT JOIN deleted d ON d.id_orden=i.id_orden
        JOIN dbo.Ordenes o WITH(UPDLOCK,HOLDLOCK) ON o.id_orden<>i.id_orden AND o.numero=i.numero
        WHERE i.numero>0 AND (d.id_orden IS NULL OR d.numero IS NULL OR NOT (d.numero=i.numero))
    )
        THROW 51051,N''El folio ya existe. Conserva el documento original y actualiza el consecutivo.'',1;
END;');

    IF OBJECT_ID(N'dbo.IA_ProtegerFolioNotas',N'TR') IS NULL
        EXEC(N'CREATE TRIGGER dbo.IA_ProtegerFolioNotas ON dbo.Notas AFTER INSERT, UPDATE AS BEGIN SET NOCOUNT ON; END;');
    EXEC(N'ALTER TRIGGER dbo.IA_ProtegerFolioNotas ON dbo.Notas
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(
        SELECT 1 FROM inserted i LEFT JOIN deleted d ON d.id_nota=i.id_nota
        JOIN dbo.Notas o WITH(UPDLOCK,HOLDLOCK) ON o.id_nota<>i.id_nota AND (o.numero=i.numero OR (CASE WHEN LEN(LTRIM(RTRIM(o.numero))) BETWEEN 1 AND 10 AND LTRIM(RTRIM(o.numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N''%[^0-9]%'' THEN CONVERT(bigint,LTRIM(RTRIM(o.numero))) END)=(CASE WHEN LEN(LTRIM(RTRIM(i.numero))) BETWEEN 1 AND 10 AND LTRIM(RTRIM(i.numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N''%[^0-9]%'' THEN CONVERT(bigint,LTRIM(RTRIM(i.numero))) END))
        WHERE NULLIF(LTRIM(RTRIM(i.numero)),N'''') IS NOT NULL AND (d.id_nota IS NULL OR d.numero IS NULL OR NOT (d.numero=i.numero))
    )
        THROW 51052,N''El folio ya existe. Conserva el documento original y actualiza el consecutivo.'',1;
END;');

    IF OBJECT_ID(N'dbo.IA_ProtegerFolioFacturas',N'TR') IS NULL
        EXEC(N'CREATE TRIGGER dbo.IA_ProtegerFolioFacturas ON dbo.Facturas AFTER INSERT, UPDATE AS BEGIN SET NOCOUNT ON; END;');
    EXEC(N'ALTER TRIGGER dbo.IA_ProtegerFolioFacturas ON dbo.Facturas
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF EXISTS(
        SELECT 1 FROM inserted i LEFT JOIN deleted d ON d.id_factura=i.id_factura
        JOIN dbo.Facturas o WITH(UPDLOCK,HOLDLOCK) ON o.id_factura<>i.id_factura AND (o.numero=i.numero OR (CASE WHEN LEN(LTRIM(RTRIM(o.numero))) BETWEEN 1 AND 10 AND LTRIM(RTRIM(o.numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N''%[^0-9]%'' THEN CONVERT(bigint,LTRIM(RTRIM(o.numero))) END)=(CASE WHEN LEN(LTRIM(RTRIM(i.numero))) BETWEEN 1 AND 10 AND LTRIM(RTRIM(i.numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N''%[^0-9]%'' THEN CONVERT(bigint,LTRIM(RTRIM(i.numero))) END)) AND o.id_contribuyente=i.id_contribuyente
        WHERE NULLIF(LTRIM(RTRIM(i.numero)),N'''') IS NOT NULL AND (d.id_factura IS NULL OR d.numero IS NULL OR NOT (d.numero=i.numero AND d.id_contribuyente=i.id_contribuyente))
    )
        THROW 51053,N''El folio ya existe. Conserva el documento original y actualiza el consecutivo.'',1;
END;');

    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
