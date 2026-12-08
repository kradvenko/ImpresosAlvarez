SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR CONVERT(nvarchar(256),SERVERPROPERTY('ServerName'))<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
    THROW 51130,N'Confirma el destino y la autorización para registrar sesiones compartidas.',1;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @Sesiones TABLE(nombre nvarchar(50) PRIMARY KEY);
    INSERT @Sesiones VALUES (N'Sesión de Impresión y Mili'),(N'Sesión de Terminado');
    IF EXISTS(
        SELECT s.nombre FROM @Sesiones s JOIN dbo.Usuarios u WITH(UPDLOCK,HOLDLOCK) ON u.nombre=s.nombre
        GROUP BY s.nombre
        HAVING COUNT(*)<>1 OR SUM(CASE WHEN u.tipo=N'SESION AREA' AND u.estado=N'INACTIVO' AND u.pass=N'' THEN 1 ELSE 0 END)<>1
    )
        THROW 51131,N'Hay un registro incompatible con una de las sesiones compartidas.',1;
    INSERT dbo.Usuarios(nombre,pass,tipo,estado)
    SELECT s.nombre,N'',N'SESION AREA',N'INACTIVO' FROM @Sesiones s
    WHERE NOT EXISTS(SELECT 1 FROM dbo.Usuarios u WITH(UPDLOCK,HOLDLOCK) WHERE u.nombre=s.nombre);
    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
