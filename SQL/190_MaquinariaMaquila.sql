-- 190 | SQL Server 2017+ | Ejecutar en una conexión exclusiva, previa autorización y respaldo.
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ServidorEsperado nvarchar(256)=NULL, @BaseEsperada sysname=NULL, @CambioAutorizado bit=0;
IF @CambioAutorizado<>1 OR @ServidorEsperado IS NULL OR @BaseEsperada IS NULL
 OR ISNULL(CONVERT(nvarchar(256),SERVERPROPERTY('ServerName')),N'')<>@ServidorEsperado OR DB_NAME()<>@BaseEsperada
 THROW 51900,N'Confirma el destino y la autorización.',1;
IF @@TRANCOUNT<>0 OR CONVERT(int,SERVERPROPERTY('ProductMajorVersion'))<14
 THROW 51901,N'Se requiere SQL Server 2017 o superior sin transacciones abiertas.',1;
BEGIN TRY
 BEGIN TRANSACTION;
 IF OBJECT_ID('dbo.MaquinaOperativa','U') IS NULL
 BEGIN
  CREATE TABLE dbo.MaquinaOperativa(
   id_maquina int IDENTITY PRIMARY KEY, nombre nvarchar(50) NOT NULL CHECK(LEN(nombre)>0),
   area nvarchar(20) NOT NULL CHECK(area IN(N'IMPRESION',N'MILI',N'DISEÑO',N'PLOTTER',N'TERMINADO')),
   activa bit NOT NULL DEFAULT 1, version_fila rowversion, UNIQUE(area,nombre));
  INSERT dbo.MaquinaOperativa(nombre,area) VALUES
  ('GTO','IMPRESION'),('RYOBI','IMPRESION'),('QUICK','IMPRESION'),('SORM','IMPRESION'),('MILI','MILI');
 END;
 IF OBJECT_ID('dbo.TramoOperativo','U') IS NULL
 BEGIN
  CREATE TABLE dbo.TramoOperativo(
   id_tramo bigint IDENTITY PRIMARY KEY,id_orden int NOT NULL REFERENCES dbo.Ordenes(id_orden),
   area nvarchar(20) NOT NULL, actividad nvarchar(60) NOT NULL,
   id_responsable int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
   id_asigna int NULL REFERENCES dbo.Usuarios(id_usuario),id_registra int NOT NULL REFERENCES dbo.Usuarios(id_usuario),
   id_maquina int NULL REFERENCES dbo.MaquinaOperativa(id_maquina),maquina nvarchar(50) NULL,
   inicio_utc datetime2(7) NOT NULL,fin_utc datetime2(7) NULL, cantidad int NULL,
   cierre nvarchar(32) NULL, CHECK(fin_utc>=inicio_utc));
  CREATE UNIQUE INDEX UX_TramoAbierto ON dbo.TramoOperativo(id_orden,area) WHERE fin_utc IS NULL;
 END;
 IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.TramoOperativo') AND name='IX_TramoFolioArea')
  CREATE INDEX IX_TramoFolioArea ON dbo.TramoOperativo(id_orden,area,id_tramo) INCLUDE(id_responsable,id_asigna);
 IF OBJECT_ID('dbo.ControlMaquila','U') IS NULL
 BEGIN
  CREATE TABLE dbo.ControlMaquila(
   id_orden int NOT NULL REFERENCES dbo.Ordenes(id_orden),revision int NOT NULL,
   modalidad nvarchar(10) NOT NULL CHECK(modalidad IN ('Interna','Parcial','Total')),
   id_actor int NOT NULL REFERENCES dbo.Usuarios(id_usuario),fecha_utc datetime2 NOT NULL DEFAULT SYSUTCDATETIME(),
   PRIMARY KEY(id_orden,revision));
  CREATE TABLE dbo.ProcesoMaquila(
   id_orden int NOT NULL,revision int NOT NULL,area nvarchar(20) NOT NULL,
   proceso nvarchar(60) NOT NULL CHECK(LEN(proceso)>0),proveedor nvarchar(120) NOT NULL CHECK(LEN(proveedor)>0),
   envio date NULL,compromiso date NULL,recepcion date NULL,
   estado AS CASE WHEN recepcion IS NOT NULL THEN N'Recibida' WHEN envio IS NOT NULL THEN N'Enviada' ELSE N'Pendiente' END,
   PRIMARY KEY(id_orden,revision,area,proceso),
   FOREIGN KEY(id_orden,revision) REFERENCES dbo.ControlMaquila(id_orden,revision),
   CHECK(recepcion IS NULL OR (envio IS NOT NULL AND recepcion>=envio)));
 END;
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Maquila AS
SELECT c.id_orden,c.modalidad,c.revision,c.id_actor,c.fecha_utc,p.area,p.proceso,p.proveedor,p.envio,p.compromiso,p.recepcion,p.estado
 FROM dbo.ControlMaquila c LEFT JOIN dbo.ProcesoMaquila p ON p.id_orden=c.id_orden AND p.revision=c.revision
 WHERE NOT EXISTS(SELECT 1 FROM dbo.ControlMaquila n WHERE n.id_orden=c.id_orden AND n.revision>c.revision);');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Ordenes AS
SELECT o.id_orden,o.numero,o.nombre_trabajo,o.cantidad,o.estado,o.id_receptor_operativo,o.fecha_solicita,b.fecha_entrega,o.fecha_entregado,
 ISNULL(c.modalidad,N''Interna'') modalidad
 FROM dbo.Ordenes o OUTER APPLY(SELECT TOP(1) fecha_entrega FROM dbo.Bitacora b WHERE b.id_orden=o.id_orden
 AND NULLIF(b.fecha_entrega,N'''') IS NOT NULL ORDER BY id_bitacora DESC)b
 OUTER APPLY(SELECT TOP(1) modalidad FROM dbo.ControlMaquila c WHERE c.id_orden=o.id_orden ORDER BY revision DESC)c;');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Maquinas AS
SELECT id_maquina,nombre,area,activa FROM dbo.MaquinaOperativa;');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Colaboradores AS
SELECT c.id_usuario,c.nombre,u.estado FROM dbo.ColaboradorOperativo c JOIN dbo.Usuarios u ON u.id_usuario=c.id_usuario;');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Tramos AS
SELECT t.id_tramo,t.id_orden,t.area,t.actividad,t.id_responsable,t.id_asigna,t.id_registra,t.id_maquina,t.maquina,
 t.inicio_utc,t.fin_utc,t.cierre,CASE WHEN t.cierre=N''Terminar'' THEN t.cantidad END cantidad_final,
 DATEDIFF_BIG(second,t.inicio_utc,t.fin_utc) segundos_transcurridos,CAST(NULL AS bigint) segundos_efectivos
 FROM dbo.TramoOperativo t JOIN dbo.Ordenes o ON o.id_orden=t.id_orden WHERE o.estado<>N''CANCELADA'' AND NOT EXISTS (SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=t.id_orden AND
 (m.modalidad=N''Total'' OR (m.area=t.area AND (m.proceso=t.actividad OR m.proceso=N''Toda el área''))));');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Participantes AS
SELECT a.id_actividad,a.id_orden,a.actividad,a.id_colaborador,a.id_registro,a.alta_utc,a.fin_utc,p.inicio_utc inicio_etapa_utc,p.fin_utc fin_etapa_utc
 FROM dbo.ActividadTerminadoPruebas a LEFT JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=a.id_orden AND p.area=N''TERMINADO'' WHERE NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=a.id_orden
 AND (m.modalidad=N''Total'' OR (m.area=N''TERMINADO'' AND m.proceso IN(a.actividad,N''Toda el área''))));');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_Diseno AS
SELECT f.id_orden,f.area,f.estado,f.responsable,f.id_responsable_operativo,f.iniciada_utc,f.terminada_utc,
 DATEDIFF_BIG(second,f.iniciada_utc,f.terminada_utc) segundos_transcurridos,
 CASE WHEN f.terminada_utc IS NOT NULL AND pausa.abierta=0 THEN
 DATEDIFF_BIG(second,f.iniciada_utc,f.terminada_utc)-pausa.segundos END segundos_sin_espera
 FROM dbo.FlujoDisenoPruebas f OUTER APPLY(SELECT ISNULL(SUM(intervalo.seg),0) segundos,COUNT(*)-COUNT(e.fin_utc) abierta FROM dbo.EsperaAutorizacionDisenoPruebas e
 CROSS APPLY(SELECT DATEDIFF_BIG(second,CASE WHEN e.inicio_utc<f.iniciada_utc THEN f.iniciada_utc ELSE e.inicio_utc END,
 CASE WHEN e.fin_utc>f.terminada_utc THEN f.terminada_utc ELSE e.fin_utc END) seg) intervalo WHERE e.id_orden=f.id_orden
 AND e.inicio_utc<f.terminada_utc AND (e.fin_utc IS NULL OR e.fin_utc>f.iniciada_utc)) pausa
 WHERE NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=f.id_orden
 AND (m.modalidad=N''Total'' OR m.area=CASE WHEN f.area=N''Plotter'' THEN N''PLOTTER'' ELSE N''DISEÑO'' END));');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_MovimientosDiseno AS
SELECT d.id_movimiento,d.id_orden,d.momento_utc,d.id_usuario,d.accion,d.id_responsable_operativo
 FROM dbo.MovimientosDisenoPruebas d JOIN dbo.IA_Comercial_Diseno f ON f.id_orden=d.id_orden
 WHERE d.accion IN (''Asignar'',''Reasignar'',''Desasignar'',''Tomar'',''Iniciar'',''Terminar'',''Cerrar al enviar'');');
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_MovimientosTaller AS
SELECT id_evento,id_orden,area,id_actor,accion,id_anterior,id_nuevo,instante_utc
 FROM dbo.EventosProduccionPruebas e WHERE NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=e.id_orden
 AND (m.modalidad=N''Total'' OR (m.area=e.area AND m.proceso IN (N''Toda el área'',(SELECT p.tipo_proceso FROM dbo.TrabajoProduccionPruebas p WHERE p.id_orden=e.id_orden AND p.area=e.area))))) AND accion IN (''Asignar'',''Reasignar'',''Desasignar'',''Tomar'',''Iniciar'',''Terminar'',N''Cambiar máquina'');');
 IF DATABASE_PRINCIPAL_ID(N'IA_ComercialLectura') IS NULL EXEC(N'CREATE ROLE IA_ComercialLectura');
 IF NOT EXISTS(SELECT 1 FROM sys.database_principals WHERE name=N'IA_ComercialLectura' AND type='R') THROW 51902,N'Conflicto de rol.',1;
 -- Una fila por persona y orden; conserva la regla de CuotaParticipante (residuo al último ID).
 EXEC(N'CREATE OR ALTER VIEW dbo.IA_Comercial_ParticipacionTerminado AS
 WITH personas AS (
  SELECT DISTINCT id_orden,id_colaborador FROM dbo.IA_Comercial_Participantes
  WHERE fin_etapa_utc IS NOT NULL AND fin_utc IS NOT NULL
 ), reparto AS (
  SELECT id_orden,id_colaborador,COUNT(*) OVER(PARTITION BY id_orden) participantes,
   ROW_NUMBER() OVER(PARTITION BY id_orden ORDER BY id_colaborador) posicion FROM personas
 )
 SELECT id_orden,id_colaborador,participantes,
  CONVERT(decimal(16,12),CASE WHEN posicion=participantes THEN 1-cuota*(participantes-1) ELSE cuota END) participacion
 FROM reparto CROSS APPLY(SELECT CONVERT(decimal(16,12),CONVERT(decimal(18,14),1)/participantes) cuota) q;');
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_ParticipacionTerminado TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Maquila TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Ordenes TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Maquinas TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Colaboradores TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Tramos TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Participantes TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_Diseno TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_MovimientosDiseno TO IA_ComercialLectura;
 GRANT SELECT ON OBJECT::dbo.IA_Comercial_MovimientosTaller TO IA_ComercialLectura;
 COMMIT;
END TRY
BEGIN CATCH
 IF XACT_STATE()<>0 ROLLBACK;
 THROW;
END CATCH;
