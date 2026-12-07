using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Globalization;

namespace ImpresosAlvarez
{
    internal static class FlujoDisenoPruebas
    {
        internal const string Recepcion = "Recepción de prueba";
        internal const string Encargado = "Encargado de prueba";
        internal const string ClienteFicticio = "CLIENTE FICTICIO · PRUEBAS IA";
        internal static readonly string[] Disenadores = { "Jorge", "Mireya", "Giovanni" };
        internal static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-MX");

        private static SqlConnection Conexion()=>EntornoAprobado.Conexion();

        internal static void ReservarFolio(ImpresosBDEntities db)
        {
            db.Database.ExecuteSqlCommand(@"
DECLARE @resultado int;
EXEC @resultado = sys.sp_getapplock @Resource=N'ImpresosAlvarez.Pruebas.Folio',
 @LockMode=N'Exclusive', @LockOwner=N'Transaction', @LockTimeout=5000;
IF @resultado < 0 THROW 50003,N'No fue posible reservar el folio. Intente de nuevo.',1;");
        }

        internal static void RegistrarAlta(ImpresosBDEntities db, Ordenes orden, DateTime fecha, int? usuario, string recibidoPor, string cliente, string correo, int? receptor = null)
        {
            var bitacora = new Bitacora
            {
                id_orden = orden.id_orden,
                id_usuario = receptor,
                nombre_cliente = (cliente ?? "").Substring(0, Math.Min(50, (cliente ?? "").Length)),
                descripcion = orden.nombre_trabajo.Substring(0, Math.Min(50, orden.nombre_trabajo.Length)),
                fecha_entrega = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                hora_entrada = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
            };
            db.Bitacora.Add(bitacora);
            db.SaveChanges();
            db.Database.ExecuteSqlCommand(@"
INSERT dbo.FlujoDisenoPruebas(id_orden,id_bitacora,area,estado,contacto_correo) VALUES(@id,@bitacora,@area,N'Recepción',@correo);
INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,id_usuario) VALUES(@id,SYSUTCDATETIME(),@actor,N'Alta',@usuario);",
                new SqlParameter("@id", orden.id_orden),
                new SqlParameter("@bitacora", bitacora.id_bitacora),
                new SqlParameter("@area", orden.tipo_orden == "LONA/VINIL" ? "Plotter" : "Diseño"),
                new SqlParameter("@actor", EntornoAprobado.Desarrollo?Recepcion:recibidoPor),
                new SqlParameter("@usuario", SqlDbType.Int) { Value = (object)usuario ?? DBNull.Value },
                new SqlParameter("@correo", SqlDbType.NVarChar, 254) { Value = string.IsNullOrWhiteSpace(correo) ? (object)DBNull.Value : correo });
        }

        internal static void IncorporarRecepcion(int id)
        {
            if(EntornoAprobado.Desarrollo)return;
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                db.Database.ExecuteSqlCommand(@"
IF EXISTS(SELECT 1 FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0 AND estado=N'RECEPCION')
AND NOT EXISTS(SELECT 1 FROM dbo.FlujoDisenoPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0)
BEGIN
    DECLARE @bitacora int;
    SELECT TOP(1) @bitacora=id_bitacora FROM dbo.Bitacora WITH(HOLDLOCK)
      WHERE id_orden=@p0 ORDER BY id_bitacora DESC;
    IF @bitacora IS NULL
    BEGIN
      INSERT dbo.Bitacora(id_orden) VALUES(@p0);
      SET @bitacora=CONVERT(int,SCOPE_IDENTITY());
    END;
    INSERT dbo.FlujoDisenoPruebas(id_orden,id_bitacora,area,estado)
    SELECT id_orden,@bitacora,CASE WHEN UPPER(LTRIM(RTRIM(tipo_orden)))=N'LONA/VINIL' THEN N'Plotter' ELSE N'Diseño' END,N'Recepción'
    FROM dbo.Ordenes WHERE id_orden=@p0;
END;",id);
                tx.Commit();
            }
        }

        internal static string CorreoDeOrden(int id)
        {
            using (var c = Conexion())
            using (var cmd = new SqlCommand("SELECT contacto_correo FROM dbo.FlujoDisenoPruebas WHERE id_orden=@id;", c))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                c.Open();
                return cmd.ExecuteScalar() as string;
            }
        }

        internal static event EventHandler OrdenesActualizadas;

        internal static void NotificarCambio() { OrdenesActualizadas?.Invoke(null, EventArgs.Empty); }

        internal static List<OrdenTablero> CargarDiseno() { return Cargar(false); }

        internal static List<OrdenTablero> CargarRecepcion() { return Cargar(true); }

        internal static OrdenTablero ConsultarDiseno(int id)
        {
            var filas = Cargar(false, id);
            return filas.Count == 1 ? filas[0] : null;
        }

        internal static bool TieneFlujo(int id)
        {
            using (var c = Conexion())
            using (var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.FlujoDisenoPruebas WHERE id_orden=@id;",c))
            {
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                c.Open();
                return (int)cmd.ExecuteScalar() == 1;
            }
        }

        internal static int ContarEnviosHoy()
        {
            using (var c = Conexion())
            using (var cmd = new SqlCommand(@"SELECT COUNT(*) FROM dbo.FlujoDisenoPruebas
WHERE ingresada_utc >= @inicio AND ingresada_utc < @fin;", c))
            {
                cmd.Parameters.Add("@inicio", SqlDbType.DateTime2).Value = DateTime.Today.ToUniversalTime();
                cmd.Parameters.Add("@fin", SqlDbType.DateTime2).Value = DateTime.Today.AddDays(1).ToUniversalTime();
                c.Open();
                return (int)cmd.ExecuteScalar();
            }
        }

        private static List<OrdenTablero> Cargar(bool recepcion, int? id = null)
        {
            const string sql = @"
SELECT o.id_orden,o.numero,o.tipo_orden,o.nombre_trabajo,o.especificaciones,c.nombre,o.prioridad,
       f.estado,f.area,f.responsable,f.version_fila,f.terminada_utc,
       COALESCE(propia.fecha_entrega, historica.fecha_entrega), ultima.nombre, f.ingresada_utc, o.inicio_diseno, f.iniciada_utc, o.estado, o.tipo_diseno,
       CAST(CASE WHEN EXISTS(SELECT 1 FROM dbo.EsperaAutorizacionDisenoPruebas e WHERE e.id_orden=o.id_orden AND e.fin_utc IS NULL) THEN 1 ELSE 0 END AS bit), asignacion.momento_utc
FROM dbo.Ordenes o
LEFT JOIN dbo.FlujoDisenoPruebas f ON f.id_orden=o.id_orden
LEFT JOIN dbo.Clientes c ON c.id_cliente=o.id_cliente
LEFT JOIN dbo.Bitacora propia ON propia.id_bitacora=f.id_bitacora
OUTER APPLY (SELECT TOP(1) m.momento_utc FROM dbo.MovimientosDisenoPruebas m
 WHERE m.id_orden=o.id_orden AND m.nuevo=f.responsable AND m.accion IN(N'Asignar',N'Reasignar',N'Tomar')
 ORDER BY m.id_movimiento DESC) asignacion
OUTER APPLY (SELECT TOP(1) b.fecha_entrega FROM dbo.Bitacora b
             WHERE f.id_orden IS NULL AND b.id_orden=o.id_orden
             AND NULLIF(LTRIM(RTRIM(b.fecha_entrega)),N'') IS NOT NULL
             ORDER BY b.id_bitacora DESC) historica
OUTER APPLY (SELECT TOP(1) u.nombre FROM dbo.Disenos d JOIN dbo.Usuarios u ON u.id_usuario=d.id_usuario
             WHERE f.id_orden IS NULL AND d.id_orden=o.id_orden ORDER BY d.id_diseno DESC) ultima
WHERE (@id IS NULL OR o.id_orden=@id) AND ((@recepcion=1 AND f.estado=N'Recepción' AND o.estado=N'RECEPCION')
   OR (@recepcion=0 AND (
       (o.estado=N'DISEÑO' AND (f.id_orden IS NULL OR f.estado<>N'Recepción'))
       OR f.estado=N'Terminada'
   )));";
            var filas = new List<OrdenTablero>();
            using (var c = Conexion())
            using (var cmd = new SqlCommand(sql, c))
            {
                cmd.Parameters.Add("@recepcion", SqlDbType.Bit).Value = recepcion;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = (object)id ?? DBNull.Value;


                c.Open();
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        bool operativa = !r.IsDBNull(7);
                        string modalidad = Texto(r,2);
                        filas.Add(new OrdenTablero
                        {
                            Id = r.GetInt32(0), Numero = r.GetDouble(1).ToString("0.##", Cultura),
                            Modalidad = modalidad, Trabajo = Texto(r,3), Descripcion = Texto(r,4),
                            Cliente = Texto(r,5), Prioridad = Texto(r,6),
                            Estado = operativa ? r.GetString(7) : "Histórica",
                            Area = operativa ? r.GetString(8) : (modalidad.Trim() == "LONA/VINIL" ? "Plotter" : "Diseño"),
                            Responsable = Texto(r,9), Version = operativa ? (byte[])r[10] : null,
                            DiaFin = r.IsDBNull(11) ? (DateTime?)null : Local(r.GetDateTime(11)).Date,
                            Entrega = LeerFecha(Texto(r,12)), Participante = Texto(r,13),
                            Ingreso = r.IsDBNull(14) ? LeerFecha(Texto(r,15)) : Local(r.GetDateTime(14)).Date,
                            Inicio = r.IsDBNull(16) ? (DateTime?)null : Local(r.GetDateTime(16)),
                            Departamento = Texto(r,17),
                            TipoDiseno = ClasificacionDiseno.Mostrar(Texto(r,18)),
                            EsperaAutorizacion = r.GetBoolean(19),
                            Asignada = r.IsDBNull(20) ? (DateTime?)null : Local(r.GetDateTime(20)),
                            Fin = r.IsDBNull(11) ? (DateTime?)null : Local(r.GetDateTime(11))
                        });
                    }
                }
            }
            return filas;
        }

        internal static List<string> Historial(OrdenTablero orden)
        {
            var movimientos = new List<string>();
            using (var c = Conexion())
            using (var cmd = c.CreateCommand())
            {
                cmd.Parameters.AddWithValue("@id", orden.Id);
                c.Open();
                if (orden.Operativa)
                {
                    cmd.CommandText = @"SELECT m.momento_utc,COALESCE(u.nombre,m.actor),m.accion,m.anterior,m.nuevo,m.motivo
FROM dbo.MovimientosDisenoPruebas m LEFT JOIN dbo.Usuarios u ON u.id_usuario=m.id_usuario
WHERE m.id_orden=@id ORDER BY m.id_movimiento DESC;";
                    using (var r = cmd.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            string cambio = r.IsDBNull(3) && r.IsDBNull(4) ? "" : " · " +
                                    (r.IsDBNull(3) ? "Sin responsable" : Texto(r,3)) + " → " +
                                    (r.IsDBNull(4) ? "Sin responsable" : Texto(r,4));
                                string motivo = r.IsDBNull(5) ? "" : " · Motivo: " + Texto(r,5);
                            movimientos.Add(Local(r.GetDateTime(0)).ToString("dd/MM/yyyy HH:mm:ss") + " · " + r.GetString(1) + " · " + r.GetString(2) + cambio + motivo);
                        }
                    }
                }
                else
                {
                    cmd.CommandText = @"SELECT u.nombre,d.fecha_inicio,d.hora_inicio,d.fecha_fin,d.hora_fin FROM dbo.Disenos d JOIN dbo.Usuarios u ON u.id_usuario=d.id_usuario WHERE d.id_orden=@id ORDER BY d.id_diseno DESC;";
                    using (var r = cmd.ExecuteReader())
                        while (r.Read())
                            movimientos.Add(Texto(r,0) + " · registro " + Texto(r,1) + " " + Texto(r,2) + " · fin " + Texto(r,3) + " " + Texto(r,4));
                }
            }
            return movimientos;
        }

        internal static string[] DisenadoresAsignables()
        {
            if (!EntornoAprobado.Desarrollo)
            {
                var personal=AccesosAreaDesarrollo.Personal("DISENO");
                return personal.GroupBy(p=>p.Nombre,StringComparer.OrdinalIgnoreCase)
                    .Where(g=>g.Count()==1&&g.Key!=Encargado&&g.Key!=ProduccionDesarrollo.Mele&&g.Key!=Recepcion)
                    .Select(g=>g.Key).ToArray();
            }
            if (!AccesosAreaDesarrollo.Habilitado()) return Disenadores;
            var activos = AccesosAreaDesarrollo.Personal("DISENO").Select(p => p.Nombre).ToList();
            return Disenadores.Where(activos.Contains).Concat(activos.Where(n => !Disenadores.Contains(n))).ToArray();
        }

        internal static bool Cambiar(OrdenTablero orden, string actor, string accion, string nuevo, string motivo, int? usuario)
        {
            bool incorporar = orden?.Operativa == false && orden.Departamento == "DISEÑO" && accion == "Asignar";
            if (orden == null || (!orden.Operativa && !incorporar))
                throw new InvalidOperationException("Selecciona una orden habilitada en el flujo operativo.");
            string registroActor=actor;
            if(!EntornoAprobado.Desarrollo)
            {
                using(var db=new ImpresosBDEntities())
                {
                    var original=db.Usuarios.AsNoTracking().SingleOrDefault(u=>u.id_usuario==usuario&&u.estado=="ACTIVO");
                    if(original==null || (accion=="Enviar"
                        ? original.tipo!="RECEPCION"&&Login.TipoDeSesion(original.tipo)!="ADMIN"
                        : !string.Equals(Login.ActorDeDiseno(original),actor,StringComparison.Ordinal)))
                        throw new InvalidOperationException("El usuario no está autorizado para esta operación.");
                    registroActor=original.nombre;
                }
            }
            var disenadores = accion == "Enviar" ? Disenadores : DisenadoresAsignables();
            bool esDisenador = Array.IndexOf(disenadores, actor) >= 0;
            bool encargado = actor == Encargado || actor == ProduccionDesarrollo.Mele;
            bool asigna = accion == "Asignar" || accion == "Reasignar";
            bool requiereMotivo = accion == "Reasignar" || accion == "Desasignar" || accion == "Corregir";
            motivo = (motivo ?? "").Trim();
            if ((requiereMotivo && motivo.Length == 0) || motivo.Length > 200)
                throw new InvalidOperationException("Indica un motivo de hasta 200 caracteres.");
            if ((accion == "Enviar" && actor != Recepcion) ||
                ((accion == "Reasignar" && !encargado) ||
                 (accion == "Asignar" && !encargado && !(esDisenador && nuevo == actor)) ||
                 (asigna && Array.IndexOf(disenadores,nuevo) < 0)) ||
                ((accion == "Desasignar" || accion == "Corregir") && !encargado) ||
                ((accion == "Tomar" || accion == "Iniciar" || accion == "Terminar" || accion == "Esperar autorización" || accion == "Reanudar diseño") && !esDisenador && !(actor == ProduccionDesarrollo.Mele && accion != "Tomar")))
                throw new InvalidOperationException("El perfil de pruebas no tiene permiso para esta operación.");

            string condicion;
            string cambio;
            switch (accion)
            {
                case "Enviar":
                    condicion = "estado=N'Recepción'";
                    cambio = "estado=N'Pendiente', ingresada_utc=SYSUTCDATETIME()";
                    break;
                case "Asignar":
                    condicion = "estado=N'Pendiente' AND responsable IS NULL";
                    cambio = "estado=CASE WHEN iniciada_utc IS NULL THEN N'Asignada' ELSE N'En proceso' END, responsable=@nuevo";
                    break;
                case "Reasignar":
                    condicion = "estado IN(N'Asignada',N'En proceso') AND responsable<>@nuevo";
                    cambio = "responsable=@nuevo";
                    break;
                case "Desasignar":
                    condicion = "estado IN(N'Asignada',N'En proceso') AND responsable IS NOT NULL";
                    cambio = "estado=N'Pendiente', responsable=NULL";
                    break;
                case "Corregir":
                    condicion = "estado IN(N'Pendiente',N'Asignada',N'En proceso')";
                    cambio = "estado=estado"; // Reserva la versión y registra la corrección sin reiniciar el trabajo.
                    break;
                case "Tomar":
                    condicion = "estado=N'Pendiente' AND responsable IS NULL";
                    cambio = "estado=CASE WHEN iniciada_utc IS NULL THEN N'Asignada' ELSE N'En proceso' END, responsable=@actor";
                    break;
                case "Iniciar":
                    condicion = "estado=N'Asignada' AND responsable=@actor";
                    cambio = "estado=N'En proceso', iniciada_utc=SYSUTCDATETIME()";
                    break;
                case "Esperar autorización":
                case "Reanudar diseño":
                    condicion = "estado=N'En proceso' AND responsable=@actor AND " +
                        (accion == "Esperar autorización" ? "NOT " : "") +
                        "EXISTS(SELECT 1 FROM dbo.EsperaAutorizacionDisenoPruebas x WHERE x.id_orden=@id AND x.fin_utc IS NULL)";
                    cambio = "estado=estado";
                    break;
                case "Terminar":
                    condicion = "estado=N'En proceso' AND responsable=@actor AND NOT EXISTS(SELECT 1 FROM dbo.EsperaAutorizacionDisenoPruebas x WHERE x.id_orden=@id AND x.fin_utc IS NULL)";
                    cambio = "estado=N'Terminada', terminada_utc=SYSUTCDATETIME()";
                    break;
                default: throw new ArgumentException("Acción desconocida.");
            }

            using (var c = Conexion())
            {
                c.Open();
                using (var tx = c.BeginTransaction())
                using (var cmd = c.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.Parameters.AddWithValue("@id", orden.Id);
                    if (incorporar && !usuario.HasValue) throw new InvalidOperationException("Identidad requerida para incorporar el folio.");
                    var version = incorporar ? IncorporarAlAsignar(c, tx, orden.Id, "DISEÑO", usuario.Value) : orden.Version;
                    cmd.Parameters.Add("@version", SqlDbType.Binary, 8).Value = version;
                    cmd.Parameters.AddWithValue("@actor", actor);
                    cmd.Parameters.Add("@registroActor",SqlDbType.NVarChar,80).Value=registroActor;
                    cmd.Parameters.AddWithValue("@departamento", accion == "Enviar" ? "RECEPCION" : "DISEÑO");
                    cmd.Parameters.AddWithValue("@accion", accion);
                    cmd.Parameters.Add("@motivo", SqlDbType.NVarChar, 200).Value = motivo.Length == 0 ? (object)DBNull.Value : motivo;
                    cmd.Parameters.Add("@usuario", SqlDbType.Int).Value = (object)usuario ?? DBNull.Value;
                    cmd.Parameters.Add("@nuevo", SqlDbType.NVarChar, 80).Value = (object)nuevo ?? DBNull.Value;
                    cmd.Parameters.AddWithValue("@fecha", DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

                    DateTime? entregaCierre = null;
                    if (accion == "Terminar")
                    {
                        cmd.CommandText = @"SELECT b.fecha_entrega FROM dbo.FlujoDisenoPruebas f
JOIN dbo.Bitacora b WITH(HOLDLOCK) ON b.id_bitacora=f.id_bitacora WHERE f.id_orden=@id;";
                        entregaCierre = LeerFecha(cmd.ExecuteScalar() as string);
                    }
                    cmd.Parameters.Add("@entregaCierre", SqlDbType.Date).Value = (object)entregaCierre ?? DBNull.Value;

                    // Both SQL fragments come exclusively from the command cases above.
                    cmd.CommandText = @"
DECLARE @cambiadas TABLE(id_orden int, anterior nvarchar(80), nuevo nvarchar(80));
UPDATE dbo.FlujoDisenoPruebas SET " + cambio + @"
OUTPUT inserted.id_orden,deleted.responsable,inserted.responsable INTO @cambiadas
WHERE id_orden=@id AND version_fila=@version AND " + condicion + @"
AND EXISTS (SELECT 1 FROM dbo.Ordenes WITH (UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND estado=@departamento);
IF @accion=N'Esperar autorización' AND EXISTS(SELECT 1 FROM @cambiadas)
 INSERT dbo.EsperaAutorizacionDisenoPruebas(id_orden,inicio_utc,id_inicia)
 VALUES(@id,SYSUTCDATETIME(),@usuario);
IF @accion=N'Reanudar diseño' AND EXISTS(SELECT 1 FROM @cambiadas)
 UPDATE dbo.EsperaAutorizacionDisenoPruebas SET fin_utc=SYSUTCDATETIME(),id_reanuda=@usuario WHERE id_orden=@id AND fin_utc IS NULL;
INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,anterior,nuevo,motivo,id_usuario,tipo_diseno,entrega_cierre)
SELECT c.id_orden,SYSUTCDATETIME(),@registroActor,@accion,
   CASE WHEN @accion IN(N'Asignar',N'Reasignar',N'Desasignar',N'Tomar') THEN anterior END,
   CASE WHEN @accion IN(N'Asignar',N'Reasignar',N'Desasignar',N'Tomar') THEN nuevo END,
      @motivo,@usuario,o.tipo_diseno,
   @entregaCierre
FROM @cambiadas c JOIN dbo.Ordenes o ON o.id_orden=c.id_orden;
IF @accion=N'Enviar' AND EXISTS(SELECT 1 FROM @cambiadas)
    UPDATE dbo.Ordenes SET estado=N'DISEÑO',inicio_diseno=@fecha WHERE id_orden=@id;
IF @accion=N'Iniciar' AND EXISTS(SELECT 1 FROM @cambiadas)
    UPDATE b SET fecha_inicio=@fecha FROM dbo.Bitacora b JOIN dbo.FlujoDisenoPruebas f ON f.id_bitacora=b.id_bitacora
    WHERE f.id_orden=@id AND NULLIF(LTRIM(RTRIM(b.fecha_inicio)),N'') IS NULL;
SELECT COUNT(*) FROM @cambiadas;";
                    bool aceptado = (int)cmd.ExecuteScalar() == 1;
                    if (aceptado) tx.Commit();
                    return aceptado;
                }
            }
        }

        internal static byte[] IncorporarAlAsignar(SqlConnection conexion, SqlTransaction tx, int id, string etapa, int actor)
        {
            using (var cmd = conexion.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
                cmd.Parameters.Add("@etapa", SqlDbType.NVarChar, 12).Value = etapa;
                cmd.Parameters.Add("@actor", SqlDbType.Int).Value = actor;
                cmd.CommandText = @"
DECLARE @area nvarchar(12), @bitacora int, @nombre nvarchar(80);
SELECT @area=CASE WHEN UPPER(LTRIM(RTRIM(tipo_orden)))=N'LONA/VINIL' THEN N'Plotter' ELSE N'Diseño' END
FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND estado=@etapa;
SELECT @nombre=nombre FROM dbo.Usuarios WITH(HOLDLOCK) WHERE id_usuario=@actor AND estado=N'ACTIVO';
IF @area IS NULL OR @nombre IS NULL OR NOT (@etapa IN(N'DISEÑO',N'IMPRESION'))
 OR EXISTS(SELECT 1 FROM dbo.CancelacionOrden WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id)
 THROW 51031,N'El folio ya no está activo o el colaborador no tiene acceso vigente.',1;
IF (@etapa=N'DISEÑO' AND EXISTS(SELECT 1 FROM dbo.FlujoDisenoPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id))
 OR (@etapa=N'IMPRESION' AND EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND area=@etapa))
 THROW 51032,N'El folio ya fue incorporado. Actualiza la lista antes de asignarlo.',1;
IF (@etapa=N'DISEÑO' AND EXISTS(SELECT 1 FROM dbo.Disenos WITH(HOLDLOCK) WHERE id_orden=@id AND
 (NULLIF(LTRIM(RTRIM(fecha_inicio)),N'') IS NOT NULL OR NULLIF(LTRIM(RTRIM(fecha_fin)),N'') IS NOT NULL)))
 OR (@etapa=N'IMPRESION' AND EXISTS(SELECT 1 FROM dbo.Impresion WITH(HOLDLOCK) WHERE id_orden=@id AND
 (NULLIF(LTRIM(RTRIM(fecha_inicio)),N'') IS NOT NULL OR NULLIF(LTRIM(RTRIM(fecha_fin)),N'') IS NOT NULL)))
 THROW 51033,N'El folio tiene tiempos anteriores en esta etapa. Conserva su operación original hasta revisar esa etapa.',1;

IF NOT EXISTS(SELECT 1 FROM dbo.FlujoDisenoPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id)
BEGIN
 SELECT TOP(1) @bitacora=id_bitacora FROM dbo.Bitacora WITH(HOLDLOCK) WHERE id_orden=@id ORDER BY id_bitacora DESC;
 IF @bitacora IS NULL
 BEGIN
   INSERT dbo.Bitacora(id_orden) VALUES(@id);
   SET @bitacora=CONVERT(int,SCOPE_IDENTITY());
 END;
 INSERT dbo.FlujoDisenoPruebas(id_orden,id_bitacora,area,estado)
 VALUES(@id,@bitacora,@area,CASE WHEN @etapa=N'DISEÑO' THEN N'Pendiente' ELSE N'Recepción' END);
END;
IF @etapa=N'DISEÑO'
BEGIN
 INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,id_usuario)
 VALUES(@id,SYSUTCDATETIME(),@nombre,N'Incorporar',@actor);
 SELECT CONVERT(binary(8),version_fila) FROM dbo.FlujoDisenoPruebas WHERE id_orden=@id;
END
ELSE
BEGIN
 INSERT dbo.TrabajoProduccionPruebas(id_orden,area,origen,ingreso_utc) VALUES(@id,@etapa,N'INCORPORACION',SYSUTCDATETIME());
 INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion) VALUES(@id,@etapa,@actor,N'Incorporar');
 SELECT CONVERT(binary(8),version_fila) FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@id AND area=@etapa;
END;";
                return (byte[])cmd.ExecuteScalar();
            }
        }

        internal static bool EsLona(Ordenes orden) =>
            string.Equals(orden?.tipo_orden?.Trim(),"LONA/VINIL",StringComparison.OrdinalIgnoreCase);

        internal static string[] DestinosPermitidos(Ordenes orden) =>
            orden.estado=="DISEÑO" && EsLona(orden)?new[]{"TERMINADO","POR ENTREGAR"}:DestinosPermitidos(orden.estado);

        internal static string[] DestinosPermitidos(string origen)
        {
            switch(origen)
            {
                case "RECEPCION":
                case "DISEÑO": return new[]{"IMPRESION","TERMINADO","POR ENTREGAR"};
                case "IMPRESION": return new[]{"MILI","TERMINADO","POR ENTREGAR"};
                case "MILI": return new[]{"TERMINADO","POR ENTREGAR"};
                case "TERMINADO": return new[]{"POR ENTREGAR"};
                default: return new string[0];
            }
        }

        // El campo original puede contener un plan de las primeras versiones o una ruta de archivos.
        // Solo se reconoce como plan si todo el valor corresponde a etapas conocidas.
        internal static string NormalizarPlan(string valor)
        {
            if(string.IsNullOrWhiteSpace(valor))return null;
            var pasos=valor.ToUpperInvariant().Replace("Ó","O").Replace("Ñ","N").Replace("Á","A")
                .Split(new[]{'>',',',';','→'},StringSplitOptions.RemoveEmptyEntries)
                .Select(x=>x.Trim()).Where(x=>x.Length>0).ToArray();
            var conocidos=new[]{"RECEPCION","DISENO","DISENO GRAFICO","PLOTTER","TALLER","IMPRESION","MILI",
                "TERMINADO","POR ENTREGAR","ENTREGA","ENTREGADO"};
            if(pasos.Length==0 || pasos.Any(x=>!conocidos.Contains(x)))return null;
            var plan=pasos.Select(x=>x=="TALLER"?"IMPRESION":x)
                .Where(x=>x=="IMPRESION"||x=="MILI"||x=="TERMINADO"||x=="POR ENTREGAR").Distinct().ToArray();
            return plan.Length==0?null:string.Join(" > ",plan);
        }

        internal static string ConsultarPlan(Ordenes orden)
        {
            using(var c=Conexion())
            using(var cmd=new SqlCommand(@"
SELECT TOP(1) motivo FROM dbo.MovimientosDisenoPruebas
WHERE id_orden=@id AND accion=N'Plan de procesos' ORDER BY id_movimiento DESC;",c))
            {
                cmd.Parameters.Add("@id",SqlDbType.Int).Value=orden.id_orden;
                c.Open();
                var plan=NormalizarPlan(cmd.ExecuteScalar() as string);
                return plan??PlanAntiguo(orden.ruta);
            }
        }

        private static string PlanAntiguo(string valor) =>
            valor?.IndexOf('>')>=0?NormalizarPlan(valor):null;

        internal static string AvisoRutaArchivos(string ruta)
        {
            if(string.IsNullOrWhiteSpace(ruta))return "Sin ubicación de archivos registrada.";
            if(PlanAntiguo(ruta)!=null)return null;
            return "Ubicación de archivos conservada. Su disponibilidad se verifica al abrir los archivos.";
        }

        internal static string SiguienteProceso(Ordenes orden, string plan)
        {
            if(orden.estado=="TERMINADO")return "POR ENTREGAR";
            if(plan==null)return null;
            var pasos=plan.Split(new[]{" > "},StringSplitOptions.None);
            if (orden.estado == "IMPRESION" && pasos.Contains("MILI")) return "MILI";
            if(orden.estado!="IMPRESION" && orden.estado!="MILI" && !(orden.estado=="DISEÑO" && EsLona(orden)) && pasos.Contains("IMPRESION"))return "IMPRESION";
            return pasos.Contains("TERMINADO")?"TERMINADO":"POR ENTREGAR";
        }

        internal static bool Transferir(Ordenes orden, Usuarios usuario, string destino, string rutaNueva = null, bool confirmaCliente = false)
            => GuardarTransferencia(orden,usuario,destino,rutaNueva,confirmaCliente,false);

        internal static bool TransferirRecepcion(Ordenes orden,Usuarios usuario,string destino)
        {
            if((usuario?.tipo!="RECEPCION"&&usuario?.tipo!="ADMIN") || orden==null || orden.estado=="IMPRESION" || orden.estado=="MILI" || orden.estado=="CANCELADA")
                return false;
            return GuardarTransferencia(orden,usuario,destino,null,false,true);
        }

        private static bool GuardarTransferencia(Ordenes orden,Usuarios usuario,string destino,string rutaNueva,
            bool confirmaCliente,bool redirigirOriginal)
        {
            if(orden==null || !ProduccionDesarrollo.PuedeTransferir(usuario,orden.estado) || !AccesosAreaDesarrollo.Vigente(usuario))
                throw new InvalidOperationException("La sesión no tiene permiso para transferir desde esta etapa.");
            string origen=orden.estado;
            bool plotter=origen=="DISEÑO" && EsLona(orden);
            if(plotter && destino=="IMPRESION")return false;
            if(redirigirOriginal ? !DestinosPermitidos("RECEPCION").Contains(destino) || origen==destino :
                !DestinosPermitidos(orden).Contains(destino))return false;
            string existente=ConsultarPlan(orden);
            string elegido=NormalizarPlan(rutaNueva);
            if(plotter && elegido!=null && elegido.Split(new[]{" > "},StringSplitOptions.None).Contains("IMPRESION"))return false;
            if(rutaNueva!=null && (elegido==null || SiguienteProceso(orden,elegido)!=destino))return false;
            string obligatorio=SiguienteProceso(orden,existente);
            // Recepción controla la entrada; cada área respeta los procesos ya acordados.
            if(!redirigirOriginal && origen=="DISEÑO" && !plotter && obligatorio!=null && obligatorio!=destino)
                throw new InvalidOperationException("La orden debe pasar primero por " + obligatorio + ".");
            string campoFecha=destino=="MILI"?"":destino=="IMPRESION"?",inicio_impresion=@fecha":destino=="TERMINADO"?",inicio_terminado=@fecha":",inicio_por_entregar=@fecha";

            using (var c = Conexion())
            {
                c.Open();
                using (var tx = c.BeginTransaction())
                using (var cmd = c.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = orden.id_orden;
                    cmd.Parameters.Add("@usuario", SqlDbType.Int).Value = usuario.id_usuario;
                    cmd.Parameters.Add("@origen", SqlDbType.NVarChar, 20).Value = origen;
                    cmd.Parameters.Add("@destino", SqlDbType.NVarChar, 20).Value = destino;
                    cmd.Parameters.Add("@plan",SqlDbType.NVarChar,200).Value=(object)(existente==null || (origen=="IMPRESION" || plotter) && elegido!=null && obligatorio!=destino ? elegido : null)??DBNull.Value;
                    cmd.Parameters.Add("@recepcion",SqlDbType.Bit).Value=usuario.tipo=="RECEPCION"||usuario.tipo=="ADMIN";
                    cmd.Parameters.Add("@redirigirOriginal",SqlDbType.Bit).Value=redirigirOriginal;
                    cmd.Parameters.Add("@responsable", SqlDbType.NVarChar, 80).Value =
                        usuario.tipo == "DISEÑO" ? (object)Login.ActorDeDiseno(usuario) : DBNull.Value;
                    cmd.Parameters.Add("@confirmacion", SqlDbType.Bit).Value = confirmaCliente;
                    string nombreActor = usuario.nombre ?? usuario.tipo;
                    cmd.Parameters.Add("@nombreActor", SqlDbType.NVarChar, 80).Value = nombreActor;
                    DateTime? entregaCierre = null;
                    if (origen == "DISEÑO")
                    {
                        cmd.CommandText = @"SELECT b.fecha_entrega FROM dbo.FlujoDisenoPruebas f
JOIN dbo.Bitacora b ON b.id_bitacora=f.id_bitacora WHERE f.id_orden=@id;";
                        entregaCierre = LeerFecha(cmd.ExecuteScalar() as string);
                    }
                    cmd.Parameters.Add("@entregaCierre", SqlDbType.Date).Value = (object)entregaCierre ?? DBNull.Value;
                    cmd.Parameters.Add("@responsableTaller", SqlDbType.Int).Value =
                        (origen == "IMPRESION" || origen == "MILI") && (usuario.tipo == "IMPRESION" || origen == "MILI" && usuario.tipo == "TALLER") ? (object)usuario.id_usuario : DBNull.Value;
                    cmd.Parameters.Add("@fecha",SqlDbType.NVarChar,25).Value=destino=="POR ENTREGAR"
                        ? DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss",CultureInfo.InvariantCulture)
                        : DateTime.Today.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                    cmd.CommandText = @"
DECLARE @integrado bit=0,@estadoDiseno nvarchar(12),@dueno nvarchar(80),@aprobar bit=0;
DECLARE @ahora datetime2(0)=SYSUTCDATETIME();
SELECT @integrado=1,@estadoDiseno=estado,@dueno=responsable
FROM dbo.FlujoDisenoPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id;
IF @redirigirOriginal=1 AND @integrado=1 BEGIN SELECT 0; RETURN; END;
IF @origen=N'DISEÑO'
BEGIN
 IF @integrado=1 AND (ISNULL(@estadoDiseno,N'') NOT IN(N'Asignada',N'En proceso',N'Terminada')
  OR @dueno IS NULL OR (@responsable IS NOT NULL AND @dueno<>@responsable))
 BEGIN SELECT 0; RETURN; END;
 IF @integrado=0 AND @recepcion=0 AND NOT EXISTS(
  SELECT 1 FROM (SELECT TOP(1) d.id_usuario,d.fecha_inicio,d.fecha_fin FROM dbo.Disenos d WITH(UPDLOCK,HOLDLOCK)
  WHERE d.id_orden=@id ORDER BY d.id_diseno DESC) d
  WHERE NULLIF(LTRIM(RTRIM(d.fecha_inicio)),N'') IS NOT NULL AND
   NULLIF(LTRIM(RTRIM(d.fecha_fin)),N'') IS NOT NULL AND (@responsable IS NULL OR d.id_usuario=@usuario))
 BEGIN SELECT 0; RETURN; END;
END;
IF @redirigirOriginal=0 AND @origen IN(N'IMPRESION',N'MILI',N'TERMINADO')
BEGIN
 IF EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND area=@origen)
 BEGIN
  IF NOT EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@id AND area=@origen
      AND fin_utc IS NOT NULL AND (@responsableTaller IS NULL OR id_responsable=@responsableTaller))
  BEGIN SELECT 0; RETURN; END;
 END
 ELSE IF @origen=N'MILI' BEGIN SELECT 0; RETURN; END;
 ELSE IF @origen=N'IMPRESION' AND NOT EXISTS(
  SELECT 1 FROM (SELECT TOP(1) i.fecha_fin,i.id_usuario FROM dbo.Impresion i WITH(UPDLOCK,HOLDLOCK)
    WHERE i.id_orden=@id ORDER BY i.id_impresion DESC) i
  WHERE NULLIF(LTRIM(RTRIM(i.fecha_fin)),N'') IS NOT NULL AND (@responsableTaller IS NULL OR i.id_usuario=@responsableTaller))
 BEGIN SELECT 0; RETURN; END;
 ELSE IF @origen=N'TERMINADO' AND NOT EXISTS(
  SELECT 1 FROM (SELECT TOP(1) t.fecha_fin FROM dbo.Terminado t WITH(UPDLOCK,HOLDLOCK)
    WHERE t.id_orden=@id ORDER BY t.id_terminado DESC) t WHERE NULLIF(LTRIM(RTRIM(t.fecha_fin)),N'') IS NOT NULL)
 BEGIN SELECT 0; RETURN; END;
END;
IF @redirigirOriginal=0 AND @origen=N'DISEÑO' AND EXISTS(SELECT 1 FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id
 AND UPPER(LTRIM(RTRIM(ISNULL(autorizado,N''))))<>N'SI'
 AND (NULLIF(UPPER(LTRIM(RTRIM(ISNULL(muestra,N'')))),N'')<>N'NO' OR
      NULLIF(LTRIM(RTRIM(ISNULL(fecha_muestra,N''))),N'') IS NOT NULL OR
      EXISTS(SELECT 1 FROM dbo.EsperaAutorizacionDisenoPruebas WHERE id_orden=@id AND fin_utc IS NULL)))
BEGIN
 IF @confirmacion=0 THROW 51010,N'La orden requiere la autorización del cliente antes del envío.',1;
 SET @aprobar=1;
END;
UPDATE dbo.Ordenes SET estado=@destino" + campoFecha + @",
 autorizado=CASE WHEN @aprobar=1 THEN N'SI' ELSE autorizado END
WHERE id_orden=@id AND estado=@origen AND
 NOT EXISTS(SELECT 1 FROM dbo.CancelacionOrden WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id) AND
 NOT (@origen=N'DISEÑO' AND @destino=N'IMPRESION' AND UPPER(LTRIM(RTRIM(ISNULL(tipo_orden,N''))))=N'LONA/VINIL');
IF @@ROWCOUNT<>1
BEGIN
    SELECT 0;
    RETURN;
END;
IF @integrado=1 AND @origen=N'DISEÑO'
BEGIN
 IF @aprobar=1
  INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,id_usuario)
  VALUES(@id,@ahora,@nombreActor,N'Autorizar cliente',@usuario);
 UPDATE dbo.EsperaAutorizacionDisenoPruebas SET fin_utc=@ahora,id_reanuda=@usuario WHERE id_orden=@id AND fin_utc IS NULL;
 IF @estadoDiseno<>N'Terminada'
 BEGIN
  UPDATE dbo.FlujoDisenoPruebas SET estado=N'Terminada',terminada_utc=@ahora WHERE id_orden=@id;
  INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,nuevo,id_usuario,tipo_diseno,entrega_cierre)
  SELECT @id,@ahora,@nombreActor,N'Cerrar al enviar',@dueno,@usuario,tipo_diseno,@entregaCierre
  FROM dbo.Ordenes WHERE id_orden=@id;
 END;
END;
IF @destino=N'MILI' AND @integrado=0
BEGIN
 DECLARE @bitacoraMili int;
 SELECT TOP (1) @bitacoraMili=id_bitacora FROM dbo.Bitacora WITH(HOLDLOCK) WHERE id_orden=@id ORDER BY id_bitacora DESC;
 IF @bitacoraMili IS NULL
 BEGIN
  INSERT dbo.Bitacora(id_orden) VALUES(@id);
  SET @bitacoraMili=CONVERT(int,SCOPE_IDENTITY());
 END;
 INSERT dbo.FlujoDisenoPruebas(id_orden,id_bitacora,area,estado)
 SELECT @id,@bitacoraMili,CASE WHEN tipo_orden=N'LONA/VINIL' THEN N'Plotter' ELSE N'Diseño' END,N'Recepción'
 FROM dbo.Ordenes WHERE id_orden=@id;
 SET @integrado=1;
END;
IF @integrado=1 AND @destino IN(N'IMPRESION',N'MILI',N'TERMINADO') AND NOT EXISTS(
 SELECT 1 FROM dbo.TrabajoProduccionPruebas WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@id AND area=@destino)
BEGIN
 INSERT dbo.TrabajoProduccionPruebas(id_orden,area,origen,ingreso_utc)
 SELECT @id,@destino,CASE WHEN @origen=N'DISEÑO' THEN area ELSE @origen END,SYSUTCDATETIME()
 FROM dbo.FlujoDisenoPruebas WHERE id_orden=@id;
 INSERT dbo.EventosProduccionPruebas(id_orden,area,id_actor,accion)
 VALUES(@id,@destino,@usuario,N'Ingreso');
END;
IF @integrado=1
BEGIN
 IF @plan IS NOT NULL
  INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,id_usuario,motivo)
  VALUES(@id,@ahora,@nombreActor,N'Plan de procesos',@usuario,@plan);
 INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,anterior,nuevo,id_usuario)
 VALUES(@id,@ahora,@nombreActor,N'Transferir',@origen,@destino,@usuario);
END;
SELECT 1;";
                    bool transferida = (int)cmd.ExecuteScalar() == 1;
                    tx.Commit();
                    if (transferida) orden.estado = destino;
                    return transferida;
                }
            }
        }
        internal static DateTime? LeerFecha(string valor)
        {
            DateTime fecha;
            if (DateTime.TryParseExact((valor ?? "").Trim(),
                new[] { "yyyy-MM-dd", "d/M/yyyy", "d-M-yyyy", "d/M/yy" },
                Cultura, DateTimeStyles.None, out fecha) && fecha.Year >= 2000 && fecha.Year < 2100)
                return fecha.Date;
            return null;
        }

        private static string Texto(IDataRecord r,int i) { return r.IsDBNull(i) ? "" : r.GetString(i); }
        private static DateTime Local(DateTime utc) { return DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime(); }

        internal sealed class OrdenTablero
        {
            internal int Id;
            internal string Numero, Modalidad, Trabajo, Descripcion, Cliente, Prioridad, Estado, Area, Responsable, Participante, Departamento, TipoDiseno;
            internal bool EsperaAutorizacion;
            internal byte[] Version;
            internal DateTime? Entrega, DiaFin, Ingreso, Inicio, Fin, Asignada;
            internal bool Operativa { get { return Version != null; } }
        }
    }
}