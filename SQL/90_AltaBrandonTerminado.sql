-- Ejecutar en una sesión privada. La clave inicial solo se muestra cuando se crea o reactiva la cuenta.
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado
 OR DB_NAME()<>@BaseEsperada
    THROW 51030,N'Confirma el servidor, la base y la autorización para habilitar a Brandon.',1;

DECLARE @Id int, @Tipo nvarchar(50), @Estado nvarchar(50), @Clave nvarchar(32), @Coincidencias int;
BEGIN TRY
    BEGIN TRANSACTION;

    SELECT @Coincidencias=COUNT(*), @Id=MAX(id_usuario), @Tipo=MAX(tipo), @Estado=MAX(estado)
    FROM dbo.Usuarios WITH(UPDLOCK,HOLDLOCK)
    WHERE (N' '+REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(nombre)),N'.',N' '),N'-',N' '),N',',N' ')+N' ')
        COLLATE Latin1_General_100_CI_AI LIKE N'% Brandon %';

    IF @Coincidencias>1
        THROW 51031,N'Hay más de un candidato con nombre Brandon. Identifica su cuenta antes de continuar.',1;

    IF @Coincidencias=1 AND NOT ((@Estado=N'ACTIVO' AND @Tipo IN(N'TERMINADO',N'TALLER'))
                                 OR (@Estado=N'INACTIVO' AND @Tipo=N'TERMINADO'))
        THROW 51032,N'La cuenta existente tiene otro perfil o estado. Se conserva tal como está.',1;

    IF @Coincidencias=0 OR @Estado=N'INACTIVO'
    BEGIN
        SET @Clave=N'Ia!'+CONVERT(varchar(28),CRYPT_GEN_RANDOM(14),2);
        IF @Clave IS NULL OR LEN(@Clave)<>31 OR EXISTS(SELECT 1 FROM dbo.Usuarios WITH(UPDLOCK,HOLDLOCK) WHERE pass=@Clave)
            THROW 51033,N'No se pudo generar una clave inicial única. No se hizo ningún cambio.',1;

        IF @Coincidencias=0
        BEGIN
            INSERT dbo.Usuarios(nombre,pass,tipo,estado) VALUES(N'Brandon',@Clave,N'TERMINADO',N'ACTIVO');
            SET @Id=CONVERT(int,SCOPE_IDENTITY());
        END
        ELSE
            UPDATE dbo.Usuarios SET estado=N'ACTIVO',pass=@Clave WHERE id_usuario=@Id;
    END;

    IF NOT EXISTS(SELECT 1 FROM dbo.Usuarios WHERE id_usuario=@Id AND tipo IN(N'TERMINADO',N'TALLER')
        AND estado=N'ACTIVO' AND (@Clave IS NULL OR CONVERT(varbinary(200),pass)=CONVERT(varbinary(200),@Clave)))
        THROW 51034,N'No se pudo verificar el acceso asignado a Brandon.',1;

    COMMIT;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;

SELECT id_usuario,nombre,tipo,estado,@Clave AS clave_inicial_privada
FROM dbo.Usuarios WHERE id_usuario=@Id;
