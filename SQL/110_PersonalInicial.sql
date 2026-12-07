SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
    THROW 51045,N'Confirma el destino y la autorización de la carga inicial.',1;
IF OBJECT_ID(N'dbo.ColaboradorOperativo',N'U') IS NULL OR COL_LENGTH(N'dbo.FlujoDisenoPruebas',N'id_responsable_operativo') IS NULL
    THROW 51046,N'Aplica primero la migración 100.',1;

BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS(SELECT 1 FROM dbo.ColaboradorOperativo WITH(UPDLOCK,HOLDLOCK))
    BEGIN
        DECLARE @Inicial TABLE(nombre nvarchar(50) COLLATE Latin1_General_100_CI_AI PRIMARY KEY,
            anterior nvarchar(50), tipo nvarchar(50), id int NULL);
        INSERT @Inicial(nombre,anterior,tipo) VALUES
          (N'Aide',N'AIDE',N'RECEPCION'),(N'Lidia',N'LIDIA',N'RECEPCION'),
          (N'Víctor Jr.',N'VICTOR JR',N'RECEPCION'),(N'Víctor',N'VICTOR',N'ADMIN'),
          (N'Jorge',N'JORGE ARENAS',N'DISEÑO'),(N'Mireya',N'MIREYA',N'DISEÑO'),
          (N'Giovanni',N'GEOVANNY',N'DISEÑO'),(N'Esmeralda',N'ESMERALDA',N'IMPRESION'),
          (N'Mele',N'MELE',N'JEFE PRODUCCION'),(N'Héctor',N'HECTOR',N'IMPRESION'),
          (N'Myriam',N'MYRIAM',N'IMPRESION'),(N'Alejandra',N'ALEJANDRA',N'IMPRESION'),
          (N'Esther',N'ESTHER',N'TERMINADO'),(N'Don Jorge',N'DON JORGE',N'TERMINADO'),
          (N'Don Luis',N'DON LUIS',N'TERMINADO'),(N'Brandon',N'BRANDON',N'TERMINADO'),
          (N'Antonio',N'ANTONIO',N'TERMINADO'),(N'Jassiel',N'JASSIEL',N'TERMINADO');

        UPDATE p SET id=c.id_usuario FROM @Inicial p
        CROSS APPLY(SELECT MIN(u.id_usuario) id_usuario FROM dbo.Usuarios u
          WHERE u.estado=N'ACTIVO' AND LTRIM(RTRIM(u.nombre)) COLLATE Latin1_General_100_CI_AI=p.anterior
          AND (u.tipo=p.tipo OR (p.tipo=N'ADMIN' AND u.tipo=N'ADMINISTRACION'))
          HAVING COUNT(*)=1) c;

        -- Si ya se dio de alta a Brandon en el bloque 2, se conserva su registro.
        IF EXISTS(SELECT 1 FROM @Inicial WHERE nombre=N'Brandon' AND id IS NULL)
        BEGIN
            DECLARE @Brandon int, @Candidatos int;
            SELECT @Brandon=MIN(CASE WHEN tipo IN(N'TERMINADO',N'TALLER') AND estado=N'ACTIVO' THEN id_usuario END),
                @Candidatos=COUNT(*) FROM dbo.Usuarios WITH(UPDLOCK,HOLDLOCK)
            WHERE (N' '+REPLACE(REPLACE(REPLACE(LTRIM(RTRIM(nombre)),N'.',N' '),N'-',N' '),N',',N' ')+N' ')
                 COLLATE Latin1_General_100_CI_AI LIKE N'% Brandon %';
            IF @Candidatos=0
            BEGIN
                INSERT dbo.Usuarios(nombre,pass,tipo,estado) VALUES(N'Brandon',N'',N'COLABORADOR',N'ACTIVO');
                SET @Brandon=CONVERT(int,SCOPE_IDENTITY());
            END;
            IF @Candidatos>1 OR @Brandon IS NULL
                THROW 51048,N'Confirma el identificador de Brandon antes de cargar el catálogo.',1;
            UPDATE @Inicial SET id=@Brandon WHERE nombre=N'Brandon';
        END;
        IF EXISTS(SELECT 1 FROM @Inicial WHERE id IS NULL)
        BEGIN
            SELECT nombre,anterior,tipo FROM @Inicial WHERE id IS NULL;
            THROW 51047,N'Faltan cuentas inequívocas para el personal inicial. Revisa el resultado.',1;
        END;
        INSERT dbo.ColaboradorOperativo(id_usuario,nombre) SELECT id,nombre FROM @Inicial;
        DECLARE @Areas TABLE(area nvarchar(12), nombre nvarchar(50) COLLATE Latin1_General_100_CI_AI);
        INSERT @Areas VALUES
          (N'RECEPCION',N'Aide'),(N'RECEPCION',N'Lidia'),(N'RECEPCION',N'Víctor Jr.'),(N'RECEPCION',N'Víctor'),
          (N'DISENO',N'Jorge'),(N'DISENO',N'Mireya'),(N'DISENO',N'Giovanni'),
          (N'IMPRESION',N'Esmeralda'),(N'IMPRESION',N'Mele'),(N'IMPRESION',N'Héctor'),(N'IMPRESION',N'Myriam'),(N'IMPRESION',N'Alejandra'),
          (N'TERMINADO',N'Esmeralda'),(N'TERMINADO',N'Mele'),(N'TERMINADO',N'Héctor'),(N'TERMINADO',N'Myriam'),(N'TERMINADO',N'Alejandra'),
          (N'TERMINADO',N'Esther'),(N'TERMINADO',N'Don Jorge'),(N'TERMINADO',N'Don Luis'),(N'TERMINADO',N'Brandon'),
          (N'TERMINADO',N'Antonio'),(N'TERMINADO',N'Jassiel'),(N'MELE',N'Mele'),(N'ADMIN',N'Víctor');
        INSERT dbo.ColaboradorDepartamento(area,id_usuario)
          SELECT a.area,p.id FROM @Areas a JOIN @Inicial p ON p.nombre=a.nombre;

        -- Conserva registros y accesos existentes de estas dos áreas. Los homónimos se vinculan desde Usuarios.
        ;WITH existentes AS (
          SELECT u.id_usuario,u.tipo,LTRIM(RTRIM(u.nombre)) COLLATE Latin1_General_100_CI_AI nombre,
            COUNT(*) OVER(PARTITION BY LTRIM(RTRIM(u.nombre)) COLLATE Latin1_General_100_CI_AI) cantidad
          FROM dbo.Usuarios u WHERE u.tipo IN(N'INVENTARIO',N'CONTABILIDAD') AND u.estado=N'ACTIVO'
        )
        INSERT dbo.ColaboradorOperativo(id_usuario,nombre)
          SELECT e.id_usuario,e.nombre FROM existentes e WHERE e.cantidad=1 AND e.nombre<>N''
            AND NOT EXISTS(SELECT 1 FROM dbo.ColaboradorOperativo p WHERE p.nombre=e.nombre OR p.id_usuario=e.id_usuario);
        INSERT dbo.ColaboradorDepartamento(area,id_usuario)
          SELECT u.tipo,p.id_usuario FROM dbo.ColaboradorOperativo p JOIN dbo.Usuarios u ON u.id_usuario=p.id_usuario
          WHERE u.tipo IN(N'INVENTARIO',N'CONTABILIDAD') AND u.estado=N'ACTIVO';

        -- Solo vincula asignaciones textuales inequívocas. Conserva los nombres y movimientos históricos.
        UPDATE f SET id_responsable_operativo=p.id
        FROM dbo.FlujoDisenoPruebas f JOIN @Inicial p ON p.tipo=N'DISEÑO'
        AND f.responsable COLLATE Latin1_General_100_CI_AI IN(p.nombre,p.anterior)
        WHERE f.id_responsable_operativo IS NULL;
    END;
    COMMIT;
    SELECT area,COUNT(*) colaboradores FROM dbo.ColaboradorDepartamento GROUP BY area ORDER BY area;
END TRY
BEGIN CATCH
    IF XACT_STATE()<>0 ROLLBACK;
    THROW;
END CATCH;
