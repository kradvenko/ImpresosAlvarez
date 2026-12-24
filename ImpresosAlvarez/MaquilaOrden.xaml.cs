using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using ImpresosAlvarez.Entity;
using System.Data;

namespace ImpresosAlvarez
{
    public partial class MaquilaOrden : Window
    {
        public class Proceso
        {
            public string Area {get;set;}
            public string Proveedor {get;set;}
            public string Actividad {get;set;}
            public DateTime? Envio {get;set;}
            public DateTime? Compromiso {get;set;}
            public DateTime? Recepcion {get;set;}
            public string Estado => Recepcion.HasValue?"Recibida":Envio.HasValue?"Enviada":"Pendiente";
            public bool Retraso => !Recepcion.HasValue && Compromiso<DateTime.Today;
        }
        public class Alerta
        {
            public int Id {get;set;}
            public double Folio {get;set;}
            public string Proveedor {get;set;}
            public string Actividad {get;set;}
            public DateTime Fecha {get;set;}
            public override string ToString() => $"#{Folio} · {Proveedor} · {Actividad} · {Fecha:dd/MM/yyyy}";
        }
        readonly Usuarios actor;
        int orden,revision;
        List<Proceso> filas;
        internal static List<Alerta> Vencidas()
        {
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<Alerta>(@"SELECT m.id_orden Id,o.numero Folio,m.proveedor Proveedor,m.proceso Actividad,m.compromiso Fecha
 FROM dbo.IA_Comercial_Maquila m JOIN dbo.Ordenes o ON o.id_orden=m.id_orden
 WHERE m.compromiso<@p0 AND m.recepcion IS NULL AND o.estado NOT IN(N'CANCELADA',N'ENTREGADO') ORDER BY m.compromiso",DateTime.Today).ToList();
        }
        public MaquilaOrden(Usuarios usuario,int? id)
        {
            actor=usuario;
            Autorizar();
            InitializeComponent();
            Area.ItemsSource=TallerOperativo.Areas;
            Area.SelectionChanged+=(s,e)=>{
                Actividad.ItemsSource=new[]{"Toda el área"}.Concat(Area.SelectedItem as string=="MILI" ? ProduccionDesarrollo.ProcesosMili : new string[0]);
                Actividad.SelectedIndex=0;
            };
            Alertas.ItemsSource=Vencidas();
            if(id.HasValue) Cargar(id.Value);
        }

        void Autorizar()
        {
            if(!TallerOperativo.Gestion(actor) || !AccesosAreaDesarrollo.Vigente(actor))
                throw new InvalidOperationException("Se requiere Recepción o Administración.");
        }

        void Cargar(int id)
        {
            using(var db=new ImpresosBDEntities())
            {
                var o=db.Ordenes.Single(x=>x.id_orden==id);
                var control=db.Database.SqlQuery<int>("SELECT ISNULL(MAX(revision),0) FROM dbo.ControlMaquila WHERE id_orden=@p0",id).Single();
                filas=db.Database.SqlQuery<Proceso>(@"SELECT area Area,proceso Actividad,proveedor Proveedor,envio Envio,compromiso Compromiso,recepcion Recepcion
 FROM dbo.ProcesoMaquila WHERE id_orden=@p0 AND revision=@p1 ORDER BY area,proceso",id,control).ToList();
                var modo=db.Database.SqlQuery<string>("SELECT modalidad FROM dbo.ControlMaquila WHERE id_orden=@p0 AND revision=@p1",id,control).SingleOrDefault();
                Modalidad.SelectedIndex=modo=="Total"?2:modo=="Parcial"?1:0;
                Folio.Text="#"+o.numero+" · "+o.nombre_trabajo;
                orden=id;
                revision=control;
                Lista.ItemsSource=filas;
                Editor.IsEnabled=true;
                Nuevo(null,null);
            }
        }
        void AlertaElegida(object sender,RoutedEventArgs e)
        {
            if(Alertas.SelectedItem is Alerta a)
            {
                try { Cargar(a.Id); }
                catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
            }
        }
        void Nuevo(object sender,RoutedEventArgs e)
        {
            Lista.SelectedIndex=-1;
            Area.SelectedIndex=0;
            Actividad.Text="Toda el área";
            Proveedor.Clear();
            Envio.SelectedDate=Recepcion.SelectedDate=Compromiso.SelectedDate=null;
        }
        void Elegir(object sender,RoutedEventArgs e)
        {
            if(!(Lista.SelectedItem is Proceso p))return;
            Area.SelectedItem=p.Area;
            Actividad.Text=p.Actividad;
            Proveedor.Text=p.Proveedor;
            Envio.SelectedDate=p.Envio;
            Recepcion.SelectedDate=p.Recepcion;
            Compromiso.SelectedDate=p.Compromiso;
        }

        void Quitar(object sender,RoutedEventArgs e)
        {
            if(Lista.SelectedItem is Proceso p)
            {
                filas.Remove(p);
                Lista.Items.Refresh();
                Nuevo(null,null);
            }
        }

        void Guardar(object sender,RoutedEventArgs e)
        {
            try
            {
                Autorizar();
                var modo=new[]{"Interna","Parcial","Total"}[Modalidad.SelectedIndex];
                var cambios=new List<Proceso>(filas);
                if(modo=="Interna")
                {
                    if(filas.Count>0 && MessageBox.Show("¿Volver a producción interna y conservar la revisión anterior en el historial?",Title,MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
                    cambios.Clear();
                }
                else
                {
                    var p=new Proceso{Area=(string)Area.SelectedItem,Actividad=Actividad.Text.Trim(),Proveedor=Proveedor.Text.Trim(),
                        Envio=Envio.SelectedDate,Recepcion=Recepcion.SelectedDate,Compromiso=Compromiso.SelectedDate};
                    if(Lista.SelectedIndex>=0) cambios[Lista.SelectedIndex]=p;
                    else if(p.Proveedor!="" || p.Envio.HasValue || p.Recepcion.HasValue || p.Compromiso.HasValue) cambios.Add(p);
                    if(cambios.Count==0 || cambios.Any(x=>x.Proveedor=="" || x.Actividad=="" || x.Actividad.Length>60 || x.Area==null))
                        throw new InvalidOperationException("Indica el área, el proceso y el proveedor.");
                    if(cambios.Any(x=>x.Recepcion.HasValue && (!x.Envio.HasValue || x.Recepcion<x.Envio)))
                        throw new InvalidOperationException("Revisa las fechas de envío y recepción.");
                    if(cambios.GroupBy(x=>x.Area+"|"+x.Actividad,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
                        throw new InvalidOperationException("Este proceso ya está registrado para el área.");
                    if(cambios.GroupBy(x=>x.Area).Any(g=>g.Count()>1 && g.Any(x=>x.Actividad=="Toda el área")))
                        throw new InvalidOperationException("Especifica los procesos individuales de esta área.");
                }
                using(var db=new ImpresosBDEntities())
                using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
                {
                    db.Database.ExecuteSqlCommand(@"IF NOT EXISTS(SELECT 1 FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0 AND estado<>N'CANCELADA')
 OR (SELECT ISNULL(MAX(revision),0) FROM dbo.ControlMaquila WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0)<>@p1
 THROW 51905,N'El folio cambió. Vuelve a abrirlo.',1;
 INSERT dbo.ControlMaquila(id_orden,revision,modalidad,id_actor) VALUES(@p0,@p1+1,@p2,@p3);",orden,revision,modo,actor.id_usuario);
                    foreach(var p in cambios)
                        db.Database.ExecuteSqlCommand(@"INSERT dbo.ProcesoMaquila(id_orden,revision,area,proceso,proveedor,envio,compromiso,recepcion)
 VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7)",orden,revision+1,p.Area,p.Actividad,p.Proveedor,
                        (object)p.Envio??DBNull.Value,(object)p.Compromiso??DBNull.Value,(object)p.Recepcion??DBNull.Value);
                    tx.Commit();
                }
                Cargar(orden);
                Alertas.ItemsSource=Vencidas();
                Aviso.Text="Guardado · "+Folio.Text;
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }
    }
}