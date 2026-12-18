using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;

namespace ImpresosAlvarez
{
    internal sealed class HistorialSeguimiento
    {
        internal string Etapa { get; private set; }
        internal readonly List<Renglon> Diseno = new List<Renglon>();
        internal readonly List<Renglon> Impresion = new List<Renglon>();
        internal readonly List<Renglon> Mili = new List<Renglon>();
        internal readonly List<Renglon> Terminado = new List<Renglon>();
        internal readonly List<Renglon> PorEntregar = new List<Renglon>();
        internal readonly List<Renglon> Entrega = new List<Renglon>();

        public sealed class Renglon
        {
            public string Usuario { get; set; }
            public string FechaInicio { get; set; }
            public string FechaFin { get; set; }
            public string Fecha { get; set; }
            public string Detalle { get; set; }
            public string Texto => string.Join(" · ", new[] {Usuario, FechaInicio, FechaFin, Fecha, Detalle}
                .Where(v => !string.IsNullOrWhiteSpace(v)));
        }

        internal DateTime? FechaEntrega { get; private set; }

        internal static HistorialSeguimiento Leer(int id)
        {
            var historial = new HistorialSeguimiento();
            historial.LeerOriginal(id);
            historial.LeerOperacion(id);
            return historial;
        }

        private void LeerOriginal(int id)
        {
            using (var db = new ImpresosBDEntities())
            {
                var o = db.Ordenes.AsNoTracking().Where(x=>x.id_orden==id)
                    .Select(x=>new {x.inicio_por_entregar,x.fecha_entregado,x.estado}).SingleOrDefault();
                if (o == null) return;
                Etapa=o.estado;
                FechaEntrega = FlujoDisenoPruebas.LeerFecha(FlujoDisenoPruebas.EntregaGuardada(db,id));
                foreach (var d in db.Disenos.AsNoTracking().Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_diseno)
                    .Select(x=>new {x.Usuarios.nombre,x.fecha_inicio,x.hora_inicio,x.fecha_fin,x.hora_fin}).ToList())
                    Agregar(Diseno, Original(d.nombre,d.fecha_inicio,d.hora_inicio,d.fecha_fin,d.hora_fin));

                foreach (var i in db.Impresion.AsNoTracking().Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_impresion)
                    .Select(x=>new {nombre=db.Usuarios.Where(u=>u.id_usuario==x.id_usuario).Select(u=>u.nombre).FirstOrDefault(),
                        x.fecha_inicio,x.hora_inicio,x.fecha_fin,x.hora_fin}).ToList())
                    Agregar(Impresion, Original(i.nombre,i.fecha_inicio,i.hora_inicio,i.fecha_fin,i.hora_fin));

                foreach (var t in db.Terminado.AsNoTracking().Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_terminado)
                    .Select(x=>new {x.Usuarios.nombre,x.fecha_inicio,x.hora_inicio,x.fecha_fin,x.hora_fin,x.tipo_terminado}).ToList())
                {
                    var fila=Original(t.nombre,t.fecha_inicio,t.hora_inicio,t.fecha_fin,t.hora_fin);
                    fila.Detalle=t.tipo_terminado;
                    Agregar(Terminado,fila);
                }

                if (!string.IsNullOrWhiteSpace(o.inicio_por_entregar))
                    Agregar(PorEntregar,new Renglon{Fecha=o.inicio_por_entregar.Trim()});

                foreach (var e in db.Entrega.AsNoTracking().Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_entrega)
                    .Select(x=>new {x.Usuarios.nombre,x.fecha,x.hora,x.descripcion}).ToList())
                {
                    string hora = HoraEntregaOriginal(e.hora,e.descripcion);
                    Agregar(Entrega,new Renglon{Usuario=e.nombre,Fecha=Combinar(e.fecha,hora)});
                }
                if (Entrega.Count==0 && !string.IsNullOrWhiteSpace(o.fecha_entregado))
                    Agregar(Entrega,new Renglon{Fecha=o.fecha_entregado.Trim()});
            }
        }

        private void LeerOperacion(int id)
        {
            using (var c=ProduccionDesarrollo.Conexion())
            using (var cmd=new SqlCommand($@"
SELECT f.area,f.responsable,f.iniciada_utc,f.terminada_utc,f.ingresada_utc
FROM dbo.FlujoDisenoPruebas f WHERE f.id_orden=@id AND f.ingresada_utc IS NOT NULL;
SELECT m.accion,m.anterior,m.nuevo,m.momento_utc
FROM dbo.MovimientosDisenoPruebas m WHERE m.id_orden=@id
AND m.accion IN(N'Asignar',N'Tomar',N'Reasignar',N'Desasignar') ORDER BY m.id_movimiento DESC;
SELECT p.area,COALESCE(a.alias,pa.alias,u.nombre),p.inicio_utc,p.fin_utc,p.ingreso_utc
FROM dbo.TrabajoProduccionPruebas p LEFT JOIN dbo.Usuarios u ON u.id_usuario=p.id_responsable
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} a ON a.id_usuario=p.id_responsable
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} pa ON pa.id_usuario=p.id_responsable WHERE p.id_orden=@id;
SELECT e.area,e.accion,COALESCE(a.alias,pa.alias,u.nombre),COALESCE(b.alias,pb.alias,v.nombre),
 e.instante_utc,e.motivo,COALESCE(operador.alias,persona.alias,responsable.nombre)
FROM dbo.EventosProduccionPruebas e
LEFT JOIN dbo.Usuarios u ON u.id_usuario=e.id_anterior LEFT JOIN dbo.Usuarios v ON v.id_usuario=e.id_nuevo
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} a ON a.id_usuario=e.id_anterior
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} b ON b.id_usuario=e.id_nuevo
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} pa ON pa.id_usuario=e.id_anterior
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} pb ON pb.id_usuario=e.id_nuevo
LEFT JOIN dbo.Usuarios responsable ON responsable.id_usuario=e.id_actor
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} operador ON operador.id_usuario=e.id_actor
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} persona ON persona.id_usuario=e.id_actor
WHERE e.id_orden=@id AND ((e.area=N'IMPRESION' AND e.accion IN(N'Asignar',N'Tomar',N'Reasignar',N'Desasignar'))
 OR e.area=N'MILI'
 OR (e.area=N'TERMINADO' AND e.accion IN(N'Terminar',N'Corregir participantes',N'Actividad anterior',N'Observación anterior')))
UNION ALL
SELECT N'MILI',N'Transferir',m.anterior,m.nuevo,m.momento_utc,m.motivo,COALESCE(u.nombre,m.actor)
FROM dbo.MovimientosDisenoPruebas m LEFT JOIN dbo.Usuarios u ON u.id_usuario=m.id_usuario
WHERE m.id_orden=@id AND m.accion=N'Transferir' AND m.anterior=N'MILI'
ORDER BY instante_utc DESC;
SELECT a.id_colaborador,COALESCE(p.alias,pa.alias,u.nombre),a.actividad,COALESCE(q.alias,qa.alias,v.nombre)
FROM dbo.ActividadTerminadoPruebas a
JOIN dbo.Usuarios u ON u.id_usuario=a.id_colaborador JOIN dbo.Usuarios v ON v.id_usuario=a.id_registro
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} p ON p.id_usuario=a.id_colaborador LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias(true)} q ON q.id_usuario=a.id_registro
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} pa ON pa.id_usuario=a.id_colaborador LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} qa ON qa.id_usuario=a.id_registro
WHERE a.id_orden=@id ORDER BY a.id_colaborador,a.id_actividad;
SELECT momento_utc FROM dbo.MovimientosDisenoPruebas WHERE id_orden=@id AND accion IN(N'Transferir',N'Traslado administrativo')
 AND nuevo=N'POR ENTREGAR' ORDER BY id_movimiento DESC;
SELECT m.origen,m.destino,m.fecha_utc,m.inicio_utc,m.fin_utc,u.nombre,responsable.nombre
FROM dbo.MovimientoAdministrativoOrden m JOIN dbo.Usuarios u ON u.id_usuario=m.id_usuario
LEFT JOIN dbo.Usuarios responsable ON responsable.id_usuario=m.id_responsable WHERE m.id_orden=@id
ORDER BY m.id_movimiento DESC;",c))
            {
                cmd.Parameters.Add("@id",SqlDbType.Int).Value=id;
                c.Open();
                using (var r=cmd.ExecuteReader())
                {
                    Renglon diseno=null;
                    if(r.Read())
                        diseno=new Renglon{Usuario=Texto(r,1),FechaInicio=Instante(r,2),FechaFin=Instante(r,3),
                            Detalle=Texto(r,0)+" · Ingreso "+Instante(r,4)};
                    r.NextResult();
                    var asignaciones=new List<Renglon>();
                    while(r.Read()) asignaciones.Add(Asignacion(Texto(r,0),Texto(r,1),Texto(r,2),Instante(r,3)));
                    if(diseno!=null)
                    {
                        if (string.IsNullOrWhiteSpace(diseno.FechaInicio))
                            diseno.FechaInicio=asignaciones.FirstOrDefault(a=>a.Usuario==diseno.Usuario)?.FechaInicio;
                        Agregar(Diseno,diseno,true);
                        foreach(var asignacion in asignaciones) Agregar(Diseno,asignacion);
                    }

                    r.NextResult();
                    Renglon cierre=null;
                    while(r.Read())
                    {
                        var fila=new Renglon{Usuario=Texto(r,1),FechaInicio=Instante(r,2),FechaFin=Instante(r,3),
                            Detalle="Ingreso "+Instante(r,4)};
                        if(Texto(r,0)=="IMPRESION") Agregar(Impresion,fila,true);
                        else if(Texto(r,0)=="MILI")
                        {
                            fila.Detalle = "Mili · " + fila.Detalle;
                            Agregar(Mili,fila);
                        }
                        else if(Texto(r,0)=="TERMINADO") cierre=fila;
                    }

                    r.NextResult();
                    string registrador=null;
                    var cambios=new List<Renglon>();
                    while(r.Read())
                    {
                        string accion=Texto(r,1);
                        if(Texto(r,0)=="IMPRESION")
                            Agregar(Impresion,Asignacion(accion,Texto(r,2),Texto(r,3),Instante(r,4)));
                        else if (Texto(r,0)=="MILI")
                        {
                            var evento = Asignacion(accion,Texto(r,2),Texto(r,3),Instante(r,4));
                            evento.Detalle = "Mili · " + evento.Detalle;
                            if (string.IsNullOrWhiteSpace(evento.Usuario)) evento.Usuario=Texto(r,6);
                            Agregar(Mili,evento);
                        }
                        else if (accion=="Terminar" || accion=="Corregir participantes")
                        {
                            if (accion=="Terminar" && registrador==null && !string.IsNullOrWhiteSpace(Texto(r,3))) registrador=Texto(r,3);
                            if (accion=="Corregir participantes")
                                cambios.Add(new Renglon{Usuario=Texto(r,6),FechaInicio=Instante(r,4),Detalle=accion});
                        }
                        else if (accion=="Actividad anterior")
                            cambios.Add(new Renglon{Usuario=Texto(r,2),FechaInicio=Instante(r,4),Detalle="Actividad anterior · "+Texto(r,5)});
                        else if (accion=="Observación anterior" && !string.IsNullOrWhiteSpace(Texto(r,5)))
                            cambios.Add(new Renglon{FechaInicio=Instante(r,4),Detalle="Observación anterior · "+Texto(r,5)});
                    }

                    r.NextResult();
                    var actividades=new List<Actividad>();
                    while(r.Read()) actividades.Add(new Actividad{Id=r.GetInt32(0),Nombre=Texto(r,1),Trabajo=Texto(r,2),Registrador=Texto(r,3)});
                    if(cierre!=null)
                    {
                        var personas=actividades.GroupBy(a=>a.Id).OrderBy(g=>g.Key).ToList();
                        if (personas.Count==0) Agregar(Terminado,cierre,true);
                        for(int i=personas.Count-1;i>=0;i--)
                        {
                            var p=personas[i].ToList();
                            string porcentaje=cierre.FechaFin==null?null:
                                (ProduccionDesarrollo.CuotaParticipante(i,personas.Count)*100m).ToString("0.####",CultureInfo.CurrentCulture)+" %";
                            string registro=registrador ?? (cierre.FechaFin==null?null:
                                string.Join(", ",actividades.Select(a=>a.Registrador).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct()));
                            string tareas=string.Join(", ",p.Select(a=>a.Trabajo).Distinct(StringComparer.OrdinalIgnoreCase));
                            Agregar(Terminado,new Renglon{Usuario=p[0].Nombre,FechaInicio=cierre.FechaInicio,FechaFin=cierre.FechaFin,
                                Detalle=string.Join(" · ",new[]{porcentaje,tareas,
                                    string.IsNullOrWhiteSpace(registro)?null:"Registró: "+registro}.Where(x=>!string.IsNullOrWhiteSpace(x)))},true);
                        }
                    }
                    foreach(var cambio in cambios) Agregar(Terminado,cambio);

                    r.NextResult();
                    bool primera=true;
                    while(r.Read())
                    {
                        if(primera) { PorEntregar.Clear(); primera=false; }
                        Agregar(PorEntregar,new Renglon{Fecha=Instante(r,0)});
                    }
                    r.NextResult();
                    while (r.Read())
                    {
                        string origen = Texto(r,0), destino = Texto(r,1);
                        var fila = new Renglon { Usuario = Texto(r,6), FechaInicio = Instante(r,3), FechaFin = Instante(r,4),
                            Fecha = Instante(r,2), Detalle = "Traslado administrativo " + origen + " → " + destino + " · " + Texto(r,5) };
                        if (origen=="DISEÑO" || origen=="PLOTTER") Agregar(Diseno,fila);
                        else if (origen=="IMPRESION") Agregar(Impresion,fila);
                        else if (origen=="MILI") Agregar(Mili,fila);
                        else if (origen=="TERMINADO") Agregar(Terminado,fila);
                        else if (destino=="POR ENTREGAR") Agregar(PorEntregar,fila);
                    }
                }
            }
        }

        private sealed class Actividad { internal int Id; internal string Nombre, Trabajo, Registrador; }

        private static Renglon Asignacion(string accion,string antes,string despues,string instante) =>
            new Renglon{Usuario=string.IsNullOrWhiteSpace(despues)?antes:despues,FechaInicio=instante,
                Detalle=accion+(string.IsNullOrWhiteSpace(antes)||antes==despues?"":" · Anterior: "+antes)};

        private static Renglon Original(string nombre,string inicio,string horaInicio,string fin,string horaFin) =>
            new Renglon{Usuario=nombre,FechaInicio=Combinar(inicio,horaInicio),FechaFin=Combinar(fin,horaFin)};

        private static string Combinar(string fecha,string hora)
        {
            string texto=string.Join(" ",new[]{fecha?.Trim(),hora?.Trim()}.Where(s=>!string.IsNullOrWhiteSpace(s)));
            return texto.Length==0?null:texto;
        }

        private static string HoraEntregaOriginal(string hora,string descripcion)
        {
            // La rutina anterior copiaba DateTime.Today como hora de las entregas NUEVO SISTEMA.
            if (descripcion=="NUEVO SISTEMA" && DateTime.TryParse(hora,FlujoDisenoPruebas.Cultura,
                DateTimeStyles.NoCurrentDateDefault,out var valor) && valor.TimeOfDay==TimeSpan.Zero) return null;
            return hora;
        }

        private static string Texto(IDataRecord r,int i) => r.IsDBNull(i)?null:r.GetString(i);
        private static string Instante(IDataRecord r,int i) => r.IsDBNull(i)?null:
            DateTime.SpecifyKind(r.GetDateTime(i),DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");

        private static void Agregar(List<Renglon> lista,Renglon fila,bool primero=false)
        {
            if (fila.Texto.Length==0 || lista.Any(x=>x.Texto==fila.Texto)) return;
            if(primero) lista.Insert(0,fila);
            else lista.Add(fila);
        }
    }
}