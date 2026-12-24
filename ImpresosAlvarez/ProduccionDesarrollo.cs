using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using ImpresosAlvarez.Entity;

namespace ImpresosAlvarez
{
    internal static class ProduccionDesarrollo
    {
        internal const string Jefe = "JEFE PRODUCCION";
        internal const string Mili = "MILI";
        internal static readonly string[] ProcesosMili = { "Foliado", "Perforado", "Marca de doblez", "Combinación de procesos", "Otros" };
        internal static bool EsJefe(Usuarios u) => u?.tipo == Jefe;
        internal static bool EsPerfilTaller(Usuarios u) =>
            u != null && (EsJefe(u) || u.tipo == "TALLER" || u.tipo == "IMPRESION" || u.tipo == "TERMINADO");

        internal static bool PuedeOperar(Usuarios u, string area) =>
            (area == "IMPRESION" || area == Mili || area == "TERMINADO") &&
            (u?.tipo == "ADMIN" || EsPerfilTaller(u));

        internal static bool PuedeOperarMili(Usuarios u) => PuedeOperar(u, Mili);

        internal static bool PuedeTransferir(Usuarios u, string origen) => u != null &&
            (u.tipo == "ADMIN" || u.tipo == "RECEPCION" ||
             (origen=="DISEÑO" && Login.ActorDeDiseno(u)!=null) ||
             (origen == Mili && PuedeOperarMili(u)) ||
             ((origen == "IMPRESION" || origen == "TERMINADO") && PuedeOperar(u, origen)));

        internal static SqlConnection Conexion()=>EntornoAprobado.Conexion();

        internal static Usuarios Autenticar(string huella)
        {
            using (var c = Conexion())
            using (var cmd = new SqlCommand(@"
SELECT a.id_usuario,a.alias,CASE WHEN a.jefe=1 THEN N'JEFE PRODUCCION'
  WHEN a.impresion=1 AND a.terminado=1 THEN N'TALLER' WHEN a.impresion=1 THEN N'IMPRESION' ELSE N'TERMINADO' END
FROM dbo.AccesoProduccionPruebas a JOIN dbo.Usuarios u ON u.id_usuario=a.id_usuario
WHERE a.huella COLLATE Latin1_General_100_BIN2=@huella AND u.estado=N'ACTIVO';", c))
            {
                cmd.Parameters.Add("@huella", SqlDbType.VarChar, 60).Value = huella;
                c.Open();
                using (var r = cmd.ExecuteReader())
                    return r.Read() ? new Usuarios { id_usuario = r.GetInt32(0), nombre = r.GetString(1), tipo = r.GetString(2), estado = "ACTIVO" } : null;
            }
        }

        internal static List<Persona> Personal(string area)
        {
            string departamento=area==Mili?"IMPRESION":area;
            var jefes=new HashSet<int>(AccesosAreaDesarrollo.Personal("MELE").Select(p=>p.Id));
            return AccesosAreaDesarrollo.Personal(departamento)
                .Select(p=>new Persona{Id=p.Id,Nombre=p.Nombre,Supervisa=jefes.Contains(p.Id)}).ToList();
        }

        internal static List<Fila> Consultar(string area)
        {
            var lista = new List<Fila>();
            using (var c = Conexion())
            using (var cmd = new SqlCommand($@"
SELECT o.id_orden,o.numero,o.nombre_trabajo,o.especificaciones,o.estado,o.prioridad,ISNULL(c.nombre,N''),COALESCE(NULLIF(LTRIM(RTRIM(propia.fecha_entrega)),N''),b.fecha_entrega),
       p.origen,p.ingreso_utc,p.inicio_utc,p.fin_utc,p.id_responsable,COALESCE(a.alias,u.nombre,N''),p.maquina,CASE WHEN p.id_orden IS NOT NULL THEN CONVERT(binary(8),p.version_fila) END,p.notas,
       (SELECT COUNT(*) FROM dbo.ActividadTerminadoPruebas x WHERE x.id_orden=p.id_orden AND p.area=N'TERMINADO'),
       (SELECT COUNT(*) FROM dbo.ActividadTerminadoPruebas x WHERE x.id_orden=p.id_orden AND p.area=N'TERMINADO' AND x.fin_utc IS NOT NULL),
       o.solicitante,o.quien_recibio,o.cantidad,o.inicio_impresion,{(area == Mili ? "p.tipo_proceso" : "CAST(NULL AS nvarchar(60))")}
FROM dbo.Ordenes o
LEFT JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=o.id_orden AND p.area=@area
LEFT JOIN dbo.FlujoDisenoPruebas fd ON fd.id_orden=o.id_orden
LEFT JOIN dbo.Bitacora propia ON propia.id_bitacora=fd.id_bitacora
LEFT JOIN dbo.Clientes c ON c.id_cliente=o.id_cliente
LEFT JOIN dbo.Usuarios u ON u.id_usuario=p.id_responsable
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} a ON a.id_usuario=p.id_responsable
OUTER APPLY(SELECT TOP(1) b.fecha_entrega FROM dbo.Bitacora b WHERE b.id_orden=o.id_orden
 AND NULLIF(LTRIM(RTRIM(b.fecha_entrega)),N'') IS NOT NULL ORDER BY b.id_bitacora DESC)b
WHERE o.estado=@area OR p.fin_utc IS NOT NULL;", c))
            {
                cmd.Parameters.Add("@area", SqlDbType.NVarChar, 12).Value = area;
                c.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                        lista.Add(new Fila {
                            Id = r.GetInt32(0), Folio = r.GetDouble(1).ToString("0.##"), Trabajo = Texto(r,2),
                            Especificaciones = Texto(r,3), Etapa = Texto(r,4), Prioridad = Texto(r,5),
                            Cliente = Texto(r,6), FechaEntrega = FlujoDisenoPruebas.LeerFecha(Texto(r,7)), Origen = Texto(r,8),
                            Ingreso = Fecha(r,9), Inicio = Fecha(r,10), Fin = Fecha(r,11),
                            ResponsableId = r.IsDBNull(12) ? (int?)null : r.GetInt32(12), Responsable = Texto(r,13),
                            Maquina = Texto(r,14), Version = r.IsDBNull(9) || r.IsDBNull(15) ? null : (byte[])r[15], Notas = Texto(r,16),
                            Actividades = r.GetInt32(17), Completadas = r.GetInt32(18),
                            Solicita = Texto(r,19), Recibio = Texto(r,20), Cantidad = r.IsDBNull(21) ? (int?)null : r.GetInt32(21),
                            IngresoOriginal = Texto(r,22), TipoProceso = Texto(r,23)
                        });
                }
            }
            return lista;
        }

        internal static bool Cambiar(Fila fila, string area, Usuarios actor, string accion, int? nuevo, string detalle, string maquina, string proceso = null)
        {
            bool incorporar = fila != null && fila.Version == null && (area == "IMPRESION" || area == Mili) &&
                fila.Etapa == area && (accion == "Asignar" || accion == "Tomar" || (accion=="Iniciar" && nuevo.HasValue));
            if (fila == null || (fila.Version == null && !incorporar) || !PuedeOperar(actor, area) || !AccesosAreaDesarrollo.Vigente(actor)) return false;
            if (area == Mili && !PuedeOperarMili(actor))
                throw new InvalidOperationException("El colaborador no está autorizado para operar Mili.");
            bool encargado = EsJefe(actor) || actor.tipo == "ADMIN";
            bool etapaImpresion = area == "IMPRESION" || area == Mili;
            if (!encargado && (accion == "Corregir" ||
                (!etapaImpresion && (accion == "Asignar" || accion == "Desasignar" || accion == "Reasignar"))))
                throw new InvalidOperationException("La corrección requiere Jefatura de Producción o Administración.");
            if (accion == "Tomar") nuevo = actor.id_usuario;
            if (accion=="Iniciar" && fila.ResponsableId.HasValue) nuevo=null;
            bool asignarAlInicio=etapaImpresion && accion=="Iniciar" && nuevo.HasValue;
            if ((accion == "Desasignar" || accion == "Reasignar" || accion == "Corregir") && string.IsNullOrWhiteSpace(detalle))
                throw new InvalidOperationException("Escribe el motivo de la corrección.");
            if ((asignarAlInicio || accion == "Asignar" || accion == "Reasignar" || accion == "Tomar") &&
                !Personal(area).Exists(p => p.Id == nuevo))
                throw new InvalidOperationException("Selecciona un colaborador autorizado para esta área.");

            if (area == Mili && accion == "Iniciar" && !ProcesosMili.Contains(proceso))
                throw new InvalidOperationException("Selecciona el tipo de proceso de Mili.");
            bool operarAsignada = etapaImpresion;
            bool iniciarLibre = asignarAlInicio || etapaImpresion && accion == "Iniciar" && actor.tipo != "ADMIN" &&
                Personal(area).Any(p => p.Id == actor.id_usuario);
            string condicion, cambio;
            switch (accion)
            {
                case "Asignar":
                case "Tomar":
                    condicion = "id_responsable IS NULL AND fin_utc IS NULL";
                    cambio = "id_responsable=@nuevo"; break;
                case "Desasignar":
                    condicion = "id_responsable IS NOT NULL AND fin_utc IS NULL";
                    cambio = "id_responsable=NULL"; break;
                case "Reasignar":
                    condicion = "id_responsable<>@nuevo AND fin_utc IS NULL";
                    cambio = "id_responsable=@nuevo"; break;
                case "Iniciar":
                    condicion = "(id_responsable=@actor OR (@operarAsignada=1 AND id_responsable IS NOT NULL) OR (@iniciarLibre=1 AND id_responsable IS NULL)) AND inicio_utc IS NULL AND fin_utc IS NULL";
                    cambio = "id_responsable=COALESCE(id_responsable,@nuevo,@actor),inicio_utc=SYSUTCDATETIME(),maquina=@maquina,notas=COALESCE(@detalle,notas)" +
                        (area == Mili ? ",tipo_proceso=@proceso" : ""); break;
                case "Terminar":
                    condicion = "(id_responsable=@actor OR (@operarAsignada=1 AND id_responsable IS NOT NULL)) AND inicio_utc IS NOT NULL AND fin_utc IS NULL AND (@area<>N'TERMINADO' OR NOT EXISTS(SELECT 1 FROM dbo.ActividadTerminadoPruebas WHERE id_orden=@id AND fin_utc IS NULL))";
                    cambio = "fin_utc=SYSUTCDATETIME(),notas=COALESCE(@detalle,notas)"; break;
                case "Cambiar máquina":
                    if (!etapaImpresion) return false;
                    condicion="inicio_utc IS NOT NULL AND fin_utc IS NULL AND ISNULL(maquina,N'')<>ISNULL(@maquina,N'')";
                    cambio="maquina=@maquina"; break;
                case "Corregir":
                    condicion = "fin_utc IS NULL";
                    cambio = "maquina=COALESCE(@maquina,maquina),notas=@detalle"; break;
                default: throw new InvalidOperationException("Acción de producción desconocida.");
            }

            using(var c=Conexion())
            {
                c.Open();
                using(var tx=c.BeginTransaction())
                using(var cmd=c.CreateCommand())
                {
                    cmd.Transaction=tx;
                    cmd.Parameters.Add("@id",SqlDbType.Int).Value=fila.Id;
                    cmd.Parameters.Add("@area",SqlDbType.NVarChar,12).Value=area;
                    bool registrar=etapaImpresion && accion!="Corregir";
                    cmd.Parameters.Add("@anterior",SqlDbType.Int).Value=(object)fila.ResponsableId??DBNull.Value;
                    var version = incorporar ? FlujoDisenoPruebas.IncorporarAlAsignar(c, tx, fila.Id, area, actor.id_usuario,
                        AccesosAreaDesarrollo.EsSesionCompartida(actor)) : fila.Version;
                    cmd.Parameters.Add("@version",SqlDbType.Binary,8).Value=version;
                    cmd.Parameters.Add("@operarAsignada",SqlDbType.Bit).Value=operarAsignada;
                    cmd.Parameters.Add("@iniciarLibre",SqlDbType.Bit).Value=iniciarLibre;
                    cmd.Parameters.Add("@accion",SqlDbType.NVarChar,24).Value=accion;
                    cmd.Parameters.Add("@actor",SqlDbType.Int).Value=actor.id_usuario;
                    cmd.Parameters.Add("@nuevo",SqlDbType.Int).Value=(object)nuevo??DBNull.Value;
                    AgregarTexto(cmd,"@detalle",300,detalle);
                    AgregarTexto(cmd,"@maquina",50,maquina);
                    AgregarTexto(cmd,"@proceso",60,proceso);
                    cmd.CommandText=@"
IF @accion IN (N'Iniciar',N'Cambiar máquina',N'Corregir') AND @maquina IS NOT NULL
 AND NOT EXISTS(SELECT 1 FROM dbo.MaquinaOperativa WITH(HOLDLOCK) WHERE area=@area AND nombre=@maquina AND activa=1)
 AND NOT EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@id AND area=@area AND maquina=@maquina)
 THROW 51903,N'La máquina ya no está disponible en esta área.',1;
DECLARE @cambiadas TABLE(anterior int,nuevo int);
UPDATE dbo.TrabajoProduccionPruebas SET "+cambio+@"
OUTPUT deleted.id_responsable,inserted.id_responsable INTO @cambiadas
WHERE id_orden=@id AND area=@area AND version_fila=@version AND "+condicion+@"
AND EXISTS(SELECT 1 FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND estado=@area);
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,id_anterior,id_nuevo,motivo)
SELECT @id,@area,@actor,@accion,anterior,nuevo,@detalle FROM @cambiadas;
SELECT COUNT(*) FROM @cambiadas;";
                    bool ok=(int)cmd.ExecuteScalar()==1;
                    if (ok && registrar) TallerOperativo.Registrar(cmd);
                    if (ok) tx.Commit();
                    return ok;
                }
            }
        }

        internal static List<string> Historial(int folio, string area)
        {
            var lista = new List<string>();
            using(var c=Conexion())
            using(var cmd=new SqlCommand($@"
SELECT e.instante_utc,COALESCE(a.alias,u.nombre,N''),e.accion,COALESCE(ant.alias,N''),COALESCE(nuevo.alias,N''),e.motivo
FROM dbo.EventosProduccionPruebas e JOIN dbo.Usuarios u ON u.id_usuario=e.id_actor
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} a ON a.id_usuario=e.id_actor
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} ant ON ant.id_usuario=e.id_anterior
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} nuevo ON nuevo.id_usuario=e.id_nuevo
WHERE e.id_orden=@id AND e.area=@area ORDER BY e.id_evento DESC;",c))
            {
                cmd.Parameters.Add("@id",SqlDbType.Int).Value=folio;
                cmd.Parameters.Add("@area",SqlDbType.NVarChar,12).Value=area;
                c.Open();
                using(var r=cmd.ExecuteReader())
                    while(r.Read())lista.Add(Fecha(r,0)?.ToString("dd/MM/yyyy HH:mm:ss")+" · "+Texto(r,1)+" · "+Texto(r,2)
                        +(Texto(r,3)==Texto(r,4)?"":" · "+(Texto(r,3)==""?"Sin responsable":Texto(r,3))+" → "+Texto(r,4))
                        +(r.IsDBNull(5)?"":" · "+Texto(r,5)));
                if(area=="IMPRESION")
                {
                    cmd.CommandText=@"SELECT u.nombre,i.fecha_inicio,i.hora_inicio,i.fecha_fin,i.hora_fin
FROM dbo.Impresion i LEFT JOIN dbo.Usuarios u ON u.id_usuario=i.id_usuario
WHERE i.id_orden=@id ORDER BY i.id_impresion DESC;";
                    using(var r=cmd.ExecuteReader())
                        while(r.Read())lista.Add(Texto(r,0)+" · registro anterior "+Texto(r,1)+" "+Texto(r,2)+" · fin "+Texto(r,3)+" "+Texto(r,4));
                }
            }
            return lista;
        }

        internal static List<TiempoResponsable> TiemposTaller(DateTime dia)
        {
            var resultados = new List<TiempoResponsable>();
            using (var c = Conexion())
            using (var cmd = new SqlCommand($@"
;WITH etapas AS (
 SELECT p.id_orden,p.area,p.id_responsable,p.inicio_utc,p.fin_utc
 FROM dbo.TrabajoProduccionPruebas p
 JOIN dbo.Ordenes o ON o.id_orden=p.id_orden
 WHERE p.area IN(N'IMPRESION',N'MILI') AND p.fin_utc>=@desde AND p.fin_utc<@hasta
 AND p.inicio_utc IS NOT NULL AND p.fin_utc>=p.inicio_utc
 AND NOT EXISTS(SELECT 1 FROM dbo.CancelacionOrden x WHERE x.id_orden=o.id_orden AND x.reactivada_utc IS NULL)
), reasignaciones AS (
 SELECT p.id_orden,p.area,e.id_evento,e.id_anterior,e.id_nuevo,e.instante_utc
 FROM etapas p JOIN dbo.EventosProduccionPruebas e ON e.id_orden=p.id_orden AND e.area=p.area
 WHERE e.accion IN(N'Asignar',N'Tomar',N'Reasignar',N'Desasignar')
 AND e.instante_utc>=p.inicio_utc AND e.instante_utc<=p.fin_utc
 AND e.id_evento>ISNULL((SELECT MAX(i.id_evento) FROM dbo.EventosProduccionPruebas i
  WHERE i.id_orden=p.id_orden AND i.area=p.area AND i.accion=N'Iniciar' AND i.instante_utc<=p.fin_utc),0)
), tramos AS (
 SELECT p.id_orden,p.area,CASE WHEN primer.id_evento IS NULL THEN p.id_responsable ELSE primer.id_anterior END AS id_usuario,
 p.inicio_utc AS inicio,COALESCE(primer.instante_utc,p.fin_utc) AS fin
 FROM etapas p OUTER APPLY(SELECT TOP(1) e.id_evento,e.id_anterior,e.instante_utc
  FROM reasignaciones e WHERE e.id_orden=p.id_orden AND e.area=p.area ORDER BY e.id_evento) primer
 UNION ALL
 SELECT p.id_orden,p.area,e.id_nuevo,e.instante_utc,COALESCE(siguiente.instante_utc,p.fin_utc)
 FROM etapas p JOIN reasignaciones e ON e.id_orden=p.id_orden AND e.area=p.area
 OUTER APPLY(SELECT TOP(1) r.instante_utc FROM reasignaciones r
  WHERE r.id_orden=e.id_orden AND r.area=e.area AND r.id_evento>e.id_evento ORDER BY r.id_evento) siguiente
)
SELECT t.area,COALESCE(a.alias,u.nombre),SUM(CONVERT(bigint,DATEDIFF(second,t.inicio,t.fin)))
FROM tramos t JOIN dbo.Usuarios u ON u.id_usuario=t.id_usuario
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} a ON a.id_usuario=t.id_usuario
WHERE NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=t.id_orden AND
 (m.modalidad=N'Total' OR (m.area=t.area AND m.proceso IN(N'Toda el área',
 (SELECT tipo_proceso FROM dbo.TrabajoProduccionPruebas WHERE id_orden=t.id_orden AND area=t.area)))))
 AND t.fin>t.inicio AND u.tipo<>N'SESION AREA'
GROUP BY t.area,COALESCE(a.alias,u.nombre);", c))
            {
                cmd.Parameters.Add("@desde", SqlDbType.DateTime2).Value = dia.Date.ToUniversalTime();
                cmd.Parameters.Add("@hasta", SqlDbType.DateTime2).Value = dia.Date.AddDays(1).ToUniversalTime();
                c.Open();
                using (var r = cmd.ExecuteReader())
                    while (r.Read())
                        resultados.Add(new TiempoResponsable { Area = r.GetString(0), Nombre = r.GetString(1),
                            Minutos = r.GetInt64(2) / 60.0 });
            }
            return resultados;
        }

        internal sealed class TiempoResponsable
        {
            internal string Area { get; set; }
            internal string Nombre { get; set; }
            internal double Minutos { get; set; }
        }

        internal static List<Acabado> Acabados(int id)
        {
            var lista=new List<Acabado>();
            using(var c=Conexion())
            using(var cmd=new SqlCommand($@"SELECT a.id_actividad,a.actividad,p.alias,a.fin_utc
FROM dbo.ActividadTerminadoPruebas a JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} p ON p.id_usuario=a.id_colaborador
WHERE a.id_orden=@id ORDER BY a.id_actividad;",c))
            {
                cmd.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Open();
                using(var r=cmd.ExecuteReader())while(r.Read())lista.Add(new Acabado{Id=r.GetInt32(0),Nombre=Texto(r,1),Colaborador=Texto(r,2),Fin=Fecha(r,3)});
            }
            return lista;
        }

        internal static bool RegistrarAcabado(Fila fila, Usuarios actor, int? colaborador, string actividad, int? idActividad)
        {
            if(fila?.Version==null || !PuedeOperar(actor,"TERMINADO") || !AccesosAreaDesarrollo.Vigente(actor))return false;
            if(!idActividad.HasValue && (string.IsNullOrWhiteSpace(actividad) || !ParticipantesTerminado().Exists(p=>p.Id==colaborador)))
                throw new InvalidOperationException("Indica la actividad y el colaborador.");
            using(var c=Conexion())
            {
                c.Open();
                using(var tx=c.BeginTransaction())
                using(var cmd=c.CreateCommand())
                {
                    cmd.Transaction=tx;
                    cmd.Parameters.Add("@id",SqlDbType.Int).Value=fila.Id;
                    cmd.Parameters.Add("@actor",SqlDbType.Int).Value=actor.id_usuario;
                    cmd.Parameters.Add("@persona",SqlDbType.Int).Value=(object)colaborador??DBNull.Value;
                    cmd.Parameters.Add("@actividad",SqlDbType.Int).Value=(object)idActividad??DBNull.Value;
                    cmd.Parameters.Add("@jefe",SqlDbType.Bit).Value=EsJefe(actor)||actor.tipo=="ADMIN";
                    AgregarTexto(cmd,"@nombre",50,actividad);
                    cmd.CommandText=@"
DECLARE @existe int=0;
SELECT @existe=1 FROM dbo.TrabajoProduccionPruebas p WITH(UPDLOCK,HOLDLOCK)
WHERE p.id_orden=@id AND p.area=N'TERMINADO' AND p.fin_utc IS NULL
 AND EXISTS(SELECT 1 FROM dbo.Ordenes o WHERE o.id_orden=@id AND o.estado=N'TERMINADO');
IF @existe=0 BEGIN SELECT 0; RETURN; END;
IF @actividad IS NULL
BEGIN
 INSERT dbo.ActividadTerminadoPruebas(id_orden,actividad,id_colaborador,id_registro)
 SELECT @id,@nombre,@persona,@actor WHERE NOT EXISTS(
 SELECT 1 FROM dbo.ActividadTerminadoPruebas WHERE id_orden=@id AND actividad=@nombre AND id_colaborador=@persona);
END
ELSE
BEGIN
 UPDATE dbo.ActividadTerminadoPruebas SET fin_utc=SYSUTCDATETIME()
 WHERE id_actividad=@actividad AND id_orden=@id AND fin_utc IS NULL AND (id_colaborador=@actor OR @jefe=1);
END;
IF @@ROWCOUNT<>1 BEGIN SELECT 0; RETURN; END;
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,id_nuevo,motivo)
VALUES(@id,N'TERMINADO',@actor,CASE WHEN @actividad IS NULL THEN N'Agregar acabado' ELSE N'Finalizar acabado' END,@persona,@nombre);
SELECT 1;";
                    bool ok=(int)cmd.ExecuteScalar()==1;
                    tx.Commit();
                    return ok;
                }
            }
        }

        internal static List<Persona> ParticipantesTerminado() => Personal("TERMINADO");

        internal static bool IniciarTerminado(Fila fila, Usuarios actor)
        {
            ValidarTerminado(actor);
            using (var c=Conexion())
            using (var cmd=c.CreateCommand())
            {
                ParametrosTerminado(cmd,fila,actor);
                cmd.CommandText=@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
UPDATE dbo.TrabajoProduccionPruebas SET inicio_utc=SYSUTCDATETIME()
WHERE id_orden=@id AND area=N'TERMINADO' AND version_fila=@version
 AND inicio_utc IS NULL AND fin_utc IS NULL AND EXISTS
 (SELECT 1 FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND estado=N'TERMINADO');
DECLARE @cambio int=@@ROWCOUNT;
IF @cambio=1 INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion) VALUES(@id,N'TERMINADO',@actor,N'Iniciar');
COMMIT;
SELECT @cambio;";
                c.Open();
                return (int)cmd.ExecuteScalar()==1;
            }
        }

        internal static bool GuardarTerminado(Fila fila, Usuarios actor, int registrador,
            Dictionary<int,string[]> actividades, string notas, bool corregir) =>
            GuardarFinalizacionTerminado(fila, actor, registrador, actividades, notas, corregir, null, null);

        internal static bool GuardarTerminadoHistorico(Fila fila, Usuarios actor, int registrador,
            Dictionary<int,string[]> actividades, string notas, int idOriginal, DateTime? inicioUtc) =>
            GuardarFinalizacionTerminado(fila, actor, registrador, actividades, notas, false, idOriginal, inicioUtc);

        private static bool GuardarFinalizacionTerminado(Fila fila, Usuarios actor, int registrador,
            Dictionary<int,string[]> actividades, string notas, bool corregir, int? idOriginal, DateTime? inicioUtc)
        {
            ValidarTerminado(actor);
            if (!Personal("TERMINADO").Any(p=>p.Id==registrador))
                throw new InvalidOperationException("Selecciona quién registra la finalización.");
            var permitidos=ParticipantesTerminado();
            if (actividades.Count==0 || actividades.Any(p=>!permitidos.Any(q=>q.Id==p.Key) ||
                p.Value.Length==0 || p.Value.Any(a=>string.IsNullOrWhiteSpace(a)||a.Length>50)))
                throw new InvalidOperationException("Registra al menos un participante y una actividad de hasta 50 caracteres por actividad.");
            using (var c=Conexion())
            {
                c.Open();
                using (var tx=c.BeginTransaction())
                using (var cmd=c.CreateCommand())
                {
                    cmd.Transaction=tx;
                    if (idOriginal.HasValue)
                    {
                        cmd.Parameters.Add("@id",SqlDbType.Int).Value=fila.Id;
                        cmd.Parameters.Add("@actor",SqlDbType.Int).Value=actor.id_usuario;
                        cmd.Parameters.Add("@legado",SqlDbType.Int).Value=idOriginal.Value;
                        cmd.Parameters.Add("@inicio",SqlDbType.DateTime2).Value=(object)inicioUtc??DBNull.Value;
                        cmd.Parameters.Add("@fechaFin",SqlDbType.NVarChar,25).Value=DateTime.Now.ToString("dd/MM/yyyy");
                        cmd.Parameters.Add("@horaFin",SqlDbType.NVarChar,25).Value=DateTime.Now.ToString("HH:mm:ss");
                        cmd.CommandText=@"
UPDATE t SET fecha_fin=@fechaFin,hora_fin=@horaFin FROM dbo.Terminado t
JOIN dbo.Ordenes o WITH(UPDLOCK,HOLDLOCK) ON o.id_orden=t.id_orden
WHERE t.id_terminado=@legado AND o.id_orden=@id AND o.estado=N'TERMINADO'
 AND NULLIF(LTRIM(RTRIM(t.fecha_inicio)),N'') IS NOT NULL AND NULLIF(LTRIM(RTRIM(t.fecha_fin)),N'') IS NULL
 AND NOT EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND area=N'TERMINADO');
IF @@ROWCOUNT<>1 BEGIN SELECT NULL; RETURN; END;
INSERT dbo.TrabajoProduccionPruebas(id_orden,area,origen,ingreso_utc,inicio_utc,id_responsable)
SELECT @id,N'TERMINADO',N'HISTORICA',COALESCE(@inicio,SYSUTCDATETIME()),@inicio,id_usuario
FROM dbo.Terminado WHERE id_terminado=@legado;
SELECT CONVERT(binary(8),version_fila) FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@id AND area=N'TERMINADO';";
                        if (!(cmd.ExecuteScalar() is byte[] version)) return false;
                        cmd.Parameters.Add("@version",SqlDbType.Binary,8).Value=version;
                    }
                    else ParametrosTerminado(cmd,fila,actor);
                    cmd.Parameters.Add("@incluyeLegado",SqlDbType.Bit).Value=idOriginal.HasValue;
                    cmd.Parameters.Add("@registro",SqlDbType.Int).Value=registrador;
                    cmd.Parameters.Add("@corregir",SqlDbType.Bit).Value=corregir;
                    AgregarTexto(cmd,"@notas",300,notas);
                    cmd.CommandText=@"
SELECT COUNT(*) FROM dbo.TrabajoProduccionPruebas p WITH(UPDLOCK,HOLDLOCK)
JOIN dbo.Ordenes o WITH(UPDLOCK,HOLDLOCK) ON o.id_orden=p.id_orden
WHERE p.id_orden=@id AND p.area=N'TERMINADO' AND p.version_fila=@version AND (p.inicio_utc IS NOT NULL OR @incluyeLegado=1 OR @corregir=1)
AND ((@corregir=1 AND p.fin_utc IS NOT NULL) OR (@corregir=0 AND o.estado=N'TERMINADO' AND p.fin_utc IS NULL));";
                    if ((int)cmd.ExecuteScalar()!=1) return false;
                    cmd.CommandText=@"
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,id_anterior,motivo)
SELECT @id,N'TERMINADO',@actor,N'Actividad anterior',id_colaborador,actividad
FROM dbo.ActividadTerminadoPruebas WHERE id_orden=@id;
IF @corregir=1
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,motivo)
SELECT @id,N'TERMINADO',@actor,N'Observación anterior',notas FROM dbo.TrabajoProduccionPruebas
WHERE id_orden=@id AND area=N'TERMINADO';
DELETE dbo.ActividadTerminadoPruebas WHERE id_orden=@id;
UPDATE dbo.TrabajoProduccionPruebas SET fin_utc=COALESCE(fin_utc,SYSUTCDATETIME()),notas=@notas
WHERE id_orden=@id AND area=N'TERMINADO';
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,id_nuevo,motivo)
VALUES(@id,N'TERMINADO',@actor,CASE WHEN @corregir=1 THEN N'Corregir participantes' ELSE N'Terminar' END,@registro,@notas);";
                    cmd.ExecuteNonQuery();
                    var persona=cmd.Parameters.Add("@persona",SqlDbType.Int);
                    var actividad=cmd.Parameters.Add("@actividad",SqlDbType.NVarChar,50);
                    cmd.CommandText=@"
INSERT dbo.ActividadTerminadoPruebas(id_orden,actividad,id_colaborador,id_registro,fin_utc)
SELECT @id,@actividad,@persona,@registro,fin_utc FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@id AND area=N'TERMINADO';
INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion,id_nuevo,motivo)
VALUES(@id,N'TERMINADO',@actor,N'Actividad registrada',@persona,@actividad);";
                    foreach (var p in actividades)
                    foreach (string a in p.Value.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        persona.Value=p.Key;
                        actividad.Value=a;
                        cmd.ExecuteNonQuery();
                    }
                    tx.Commit();
                    return true;
                }
            }
        }

        private static void ParametrosTerminado(SqlCommand cmd, Fila fila, Usuarios actor)
        {
            if (fila?.Version==null) throw new InvalidOperationException("El folio tiene un registro anterior. Usa la operación histórica de Terminado.");
            cmd.Parameters.Add("@id",SqlDbType.Int).Value=fila.Id;
            cmd.Parameters.Add("@actor",SqlDbType.Int).Value=actor.id_usuario;
            cmd.Parameters.Add("@version",SqlDbType.Binary,8).Value=fila.Version;
        }

        private static void ValidarTerminado(Usuarios actor)
        {
            if (!PuedeOperar(actor,"TERMINADO") || !AccesosAreaDesarrollo.Vigente(actor))
                throw new InvalidOperationException("El perfil no tiene permiso para operar en Terminado.");
        }

        internal static List<ActividadParticipante> ActividadesTerminadas(int? id, DateTime desde, DateTime hasta)
        {
            var lista=new List<ActividadParticipante>();
            using (var c=Conexion())
            using (var cmd=new SqlCommand($@"
SELECT a.id_orden,a.id_colaborador,COALESCE(ac.alias,u.nombre,N''),a.actividad
FROM dbo.ActividadTerminadoPruebas a
JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=a.id_orden AND p.area=N'TERMINADO'
JOIN dbo.Usuarios u ON u.id_usuario=a.id_colaborador
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} ac ON ac.id_usuario=a.id_colaborador
WHERE (@id IS NOT NULL AND a.id_orden=@id) OR (@id IS NULL AND p.fin_utc>=@desde AND p.fin_utc<@hasta
 AND NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila m WHERE m.id_orden=a.id_orden AND
 (m.modalidad=N'Total' OR (m.area=N'TERMINADO' AND m.proceso IN(N'Toda el área',a.actividad)))));",c))
            {
                cmd.Parameters.Add("@id",SqlDbType.Int).Value=(object)id??DBNull.Value;
                cmd.Parameters.Add("@desde",SqlDbType.DateTime2).Value=desde.ToUniversalTime();
                cmd.Parameters.Add("@hasta",SqlDbType.DateTime2).Value=hasta.ToUniversalTime();
                c.Open();
                using(var r=cmd.ExecuteReader())
                    while(r.Read()) lista.Add(new ActividadParticipante{FolioId=r.GetInt32(0),Id=r.GetInt32(1),Nombre=Texto(r,2),Actividad=Texto(r,3)});
            }
            return lista;
        }

        internal static List<ProductividadTerminado> Productividad(DateTime desde, DateTime hasta)
        {
            var creditos=new Dictionary<int,ProductividadTerminado>();
            foreach (var orden in ActividadesTerminadas(null,desde,hasta).GroupBy(a=>a.FolioId))
            {
                var personas=orden.GroupBy(a=>a.Id).OrderBy(g=>g.Key).ToList();

                for(int i=0;i<personas.Count;i++)
                {
                    var p=personas[i];
                    if (!creditos.TryGetValue(p.Key,out var dato))
                        creditos[p.Key]=dato=new ProductividadTerminado{Nombre=p.First().Nombre};
                    if(personas.Count==1) dato.Individuales++;
                    else dato.Compartidas++;
                    dato.Equivalente+=CuotaParticipante(i,personas.Count);
                    foreach(var a in p) dato.Actividades.Add(a.Actividad);
                }
            }
            return creditos.Values.OrderBy(p=>p.Nombre).ToList();
        }

        internal static decimal CuotaParticipante(int indice,int total)
        {
            decimal cuota=decimal.Round(1m/total,12,MidpointRounding.ToEven);
            return indice==total-1?1m-cuota*(total-1):cuota;
        }

        internal sealed class ActividadParticipante
        {
            internal int FolioId, Id;
            internal string Nombre, Actividad;
        }

        public sealed class ProductividadTerminado
        {
            public string Nombre { get; set; }
            public int Individuales { get; set; }
            public int Compartidas { get; set; }
            public int Participaciones => Individuales+Compartidas;
            public decimal Equivalente { get; set; }
            internal readonly HashSet<string> Actividades=new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            public string Detalle => string.Join(", ",Actividades.OrderBy(a=>a));
        }
        private static DateTime? Fecha(IDataRecord r,int i) => r.IsDBNull(i) ? (DateTime?)null :
            DateTime.SpecifyKind(r.GetDateTime(i), DateTimeKind.Utc).ToLocalTime();
        private static string Texto(IDataRecord r,int i) => r.IsDBNull(i) ? "" : r.GetString(i);
        private static void AgregarTexto(SqlCommand cmd,string p,int n,string s) =>
            cmd.Parameters.Add(p,SqlDbType.NVarChar,n).Value=string.IsNullOrWhiteSpace(s)?(object)DBNull.Value:s.Trim();

        public sealed class Persona { public int Id { get; set; } public string Nombre { get; set; } public bool Supervisa { get; set; } }
        public sealed class Acabado
        {
            public int Id { get; set; } public string Nombre { get; set; } public string Colaborador { get; set; }
            public DateTime? Fin { get; set; }
            public string Texto => Nombre+" · "+Colaborador+" · "+(Fin.HasValue?"Hecho":"Pendiente");
        }
        public sealed class Fila
        {
            internal int Id;
            internal byte[] Version;
            internal int? ResponsableId;
            internal DateTime? Ingreso, Inicio, Fin;
            internal int Actividades, Completadas;
            public string Solicita { get; set; }
            public string Recibio { get; set; }
            public int? Cantidad { get; set; }
            public string IngresoOriginal { get; set; }
            public string Folio { get; set; }
            public string Trabajo { get; set; }
            public string Especificaciones { get; set; }
            public string Cliente { get; set; }
            public string Etapa { get; set; }
            public string Prioridad { get; set; }
            public string Origen { get; set; }
            public string TipoProceso { get; set; }
            public string Responsable { get; set; }
            public string Maquina { get; set; }
            public string Notas { get; set; }
            public DateTime? FechaEntrega { get; set; }
            public string Estado => Version==null?"Histórica":Fin.HasValue?"Terminada":Inicio.HasValue?"En proceso":!ResponsableId.HasValue?"Sin asignar":"Asignada";
            public string Avance => Actividades==0?"":Completadas+" / "+Actividades+" (" + (100*Completadas/Actividades) +"%)";
            public string Tiempo => Ingreso.HasValue ? (DateTime.Today-Ingreso.Value.Date).Days+" d en área" : "";
            public int Riesgo => FechaEntrega.HasValue ? (FechaEntrega.Value.Date-DateTime.Today).Days : int.MaxValue;
            public string Semaforo => Riesgo==int.MaxValue ? "Sin fecha" : Riesgo<0 ? "Vencida" : Riesgo==0 ? "Entrega hoy" : Riesgo+" d restantes";
        }
    }
}
