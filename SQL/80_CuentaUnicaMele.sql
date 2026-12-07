-- Ejecutar únicamente con autorización para la base indicada.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51020,N'Confirma el servidor, la base y la autorización para ajustar las cuentas de Mele.',1;

BEGIN TRY
    BEGIN TRANSACTION;

    DECLARE @Jefatura int, @Historica int, @Total int;
    SELECT @Total=COUNT(*),
        @Jefatura=MAX(CASE WHEN tipo IN(N'IMPRESION',N'JEFE PRODUCCION') AND estado=N'ACTIVO' THEN id_usuario END),
        @Historica=MAX(CASE WHEN tipo=N'TERMINADO' AND estado IN(N'ACTIVO',N'INACTIVO') THEN id_usuario END)
    FROM dbo.Usuarios WITH(UPDLOCK,HOLDLOCK)
    WHERE LTRIM(RTRIM(nombre)) COLLATE Latin1_General_100_CI_AI=N'MELE';

    IF @Total<>2 OR @Jefatura IS NULL OR @Historica IS NULL
        THROW 51021,N'Las cuentas de Mele no coinciden con los dos perfiles verificados. No se aplicó ningún cambio.',1;

    UPDATE dbo.Usuarios
    SET tipo=N'JEFE PRODUCCION'
    WHERE id_usuario=@Jefatura AND tipo=N'IMPRESION' AND estado=N'ACTIVO';

    UPDATE dbo.Usuarios
    SET estado=N'INACTIVO'
    WHERE id_usuario=@Historica AND tipo=N'TERMINADO' AND estado=N'ACTIVO';

    IF NOT EXISTS(SELECT 1 FROM dbo.Usuarios WHERE id_usuario=@Jefatura AND tipo=N'JEFE PRODUCCION' AND estado=N'ACTIVO')
     OR NOT EXISTS(SELECT 1 FROM dbo.Usuarios WHERE id_usuario=@Historica AND tipo=N'TERMINADO' AND estado=N'INACTIVO')
        THROW 51022,N'No se pudo verificar el estado final de las cuentas de Mele.',1;

    COMMIT;
    SELECT id_usuario, tipo, estado FROM dbo.Usuarios WHERE id_usuario IN (@Jefatura,@Historica) ORDER BY id_usuario;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;

-- Consulta separada. El ajuste de Mele conserva todas las cuentas de Terminado.
SELECT id_usuario,nombre,tipo,estado
FROM dbo.Usuarios
WHERE (N' '+REPLACE(REPLACE(LTRIM(RTRIM(nombre)),N'.',N' '),N'-',N' ')+N' ')
    COLLATE Latin1_General_100_CI_AI LIKE N'% Brandon %';
