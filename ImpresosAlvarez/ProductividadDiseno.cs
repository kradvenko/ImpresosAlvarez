using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace ImpresosAlvarez
{
    internal static partial class ClasificacionDiseno
    {
        public sealed class Evento
        {
            public int Id{get;set;} public string Persona{get;set;} public string Accion{get;set;} public string Tipo{get;set;}
            public DateTime? Fin{get;set;} public DateTime? Entrega{get;set;} public int? Activo{get;set;} public int? Transcurrido{get;set;} public int? Espera{get;set;}
        }

        internal static List<Evento> Movimientos(string area, DateTime inicio, DateTime fin)
        {
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<Evento>(@"
SELECT m.id_orden AS Id,COALESCE(personal.nombre COLLATE DATABASE_DEFAULT,CASE WHEN m.accion=N'Terminar' THEN m.actor ELSE m.nuevo END) AS Persona,
 m.accion AS Accion,m.tipo_diseno AS Tipo,CASE WHEN m.accion IN(N'Terminar',N'Cerrar al enviar') THEN f.terminada_utc END AS Fin,
 m.entrega_cierre AS Entrega,
 CASE WHEN m.accion=N'Terminar' AND f.iniciada_utc IS NOT NULL AND f.terminada_utc>=f.iniciada_utc
   AND NOT EXISTS(SELECT 1 FROM dbo.MovimientosDisenoPruebas x WHERE x.id_orden=f.id_orden
     AND (x.momento_utc>f.iniciada_utc OR (x.momento_utc=f.iniciada_utc AND x.id_movimiento>
       COALESCE((SELECT MAX(i.id_movimiento) FROM dbo.MovimientosDisenoPruebas i WHERE i.id_orden=f.id_orden AND i.accion=N'Iniciar'),0)))
     AND x.id_movimiento<m.id_movimiento AND x.accion IN(N'Reasignar',N'Desasignar',N'Tomar',N'Asignar'))
   THEN DATEDIFF(second,f.iniciada_utc,f.terminada_utc)-ISNULL(w.segundos,0) END AS Activo,
 CASE WHEN m.accion IN(N'Terminar',N'Cerrar al enviar') AND w.intervalos>0 THEN w.segundos END AS Espera,
 CASE WHEN m.accion IN(N'Terminar',N'Cerrar al enviar') AND a.momento_utc IS NOT NULL
      THEN DATEDIFF(second,a.momento_utc,f.terminada_utc) END AS Transcurrido
 FROM dbo.MovimientosDisenoPruebas m JOIN dbo.FlujoDisenoPruebas f ON f.id_orden=m.id_orden
 LEFT JOIN dbo.ColaboradorOperativo personal ON personal.id_usuario=m.id_responsable_operativo
 OUTER APPLY (SELECT COUNT(*) AS intervalos,SUM(DATEDIFF(second,e.inicio_utc,e.fin_utc)) AS segundos
 FROM dbo.EsperaAutorizacionDisenoPruebas e WHERE e.id_orden=f.id_orden AND e.fin_utc IS NOT NULL) w
 OUTER APPLY (SELECT TOP(1) x.momento_utc FROM dbo.MovimientosDisenoPruebas x
   WHERE x.id_orden=m.id_orden AND x.id_movimiento<m.id_movimiento
   AND x.accion IN(N'Asignar',N'Reasignar',N'Tomar') AND (x.id_responsable_operativo=m.id_responsable_operativo OR
        (x.id_responsable_operativo IS NULL AND x.nuevo=CASE WHEN m.accion=N'Terminar' THEN m.actor ELSE m.nuevo END))
   ORDER BY x.id_movimiento DESC) a
 WHERE f.area=@p0 AND m.momento_utc>=@p1 AND m.momento_utc<@p2
 AND m.accion IN(N'Asignar',N'Tomar',N'Reasignar',N'Terminar',N'Cerrar al enviar');",area,inicio.ToUniversalTime(),fin.ToUniversalTime()).ToList();
        }

        public sealed class Resumen
        {
            public string Persona{get;set;} public string Tipo{get;set;}
            public int Pendientes{get;set;} public int Proceso{get;set;}
            public int Asignadas{get;set;} public int Terminadas{get;set;}
            public string Activo{get;set;} public string Transcurrido{get;set;} public string Autorizacion{get;set;} public string Plazo{get;set;}
        }

        internal static List<Resumen> Resumir(string area,DateTime inicio,DateTime fin)
        {
            var eventos=Movimientos(area,inicio,fin);
            var cola=FlujoDisenoPruebas.CargarDiseno().Where(o=>o.Area==area).ToList();
            var resumen=new List<Resumen>();
            foreach(var persona in FlujoDisenoPruebas.DisenadoresAsignables().Concat(eventos.Select(o=>o.Persona))
                .Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var propios=eventos.Where(o=>o.Persona==persona).ToList();
                var actual=cola.Where(o=>o.Responsable==persona).ToList();
                foreach(var tipo in Tipos.Concat(new[]{SinClasificar,"TOTAL"}))
                {
                    var porTipo=propios.Where(m=>tipo=="TOTAL"||Mostrar(m.Tipo)==tipo).ToList();
                    var cierre=porTipo.Where(m=>(m.Accion=="Terminar"||m.Accion=="Cerrar al enviar")).GroupBy(e=>e.Id).Select(g=>g.Last()).ToList();
                    var tiempos=cierre.Where(x=>x.Activo.HasValue && x.Activo>=0).Select(x=>x.Activo.Value).ToList();
                    var esperas=cierre.Where(x=>x.Espera.HasValue).Select(x=>x.Espera.Value).ToList();
                    var fechas=cierre.Where(x=>x.Entrega.HasValue&&x.Fin.HasValue).ToList();
                    int aTiempo=fechas.Count(x=>DateTime.SpecifyKind(x.Fin.Value,DateTimeKind.Utc).ToLocalTime().Date<=x.Entrega.Value.Date);
                    resumen.Add(new Resumen{Persona=persona,Tipo=tipo,
                        Pendientes=actual.Count(o=>(tipo=="TOTAL"||o.TipoDiseno==tipo)&&o.Estado=="Asignada"),
                        Proceso=actual.Count(o=>(tipo=="TOTAL"||o.TipoDiseno==tipo)&&o.Estado=="En proceso"),
                        Asignadas=porTipo.Where(x=>x.Accion!="Terminar"&&x.Accion!="Cerrar al enviar").Select(x=>x.Id).Distinct().Count(),Terminadas=cierre.Count,
                        Transcurrido=Promedio(cierre.Where(x=>x.Transcurrido.HasValue&&x.Transcurrido>=0).Select(x=>x.Transcurrido.Value).ToList()),
                        Activo=Promedio(tiempos),Autorizacion=Promedio(esperas),
                        Plazo=fechas.Count==0?"—":(100d*aTiempo/fechas.Count).ToString("0.#")+"% ("+aTiempo+"/"+fechas.Count+")"});
                }
            }
            return resumen;
        }

        private static string Promedio(List<int> segundos) => segundos.Count==0?"—":
            (segundos.Average()/60).ToString("0.##")+" min ("+segundos.Count+")";

        internal static void Productividad(Window padre,string area)
        {
            var ventana=new Window{Owner=padre,Title="Productividad · "+(area=="Plotter"?"Plotter":"Diseño gráfico"),
                Width=1060,Height=640,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var basePanel=new DockPanel{Margin=new Thickness(14)};
            var periodo=new ComboBox{Name="PeriodoProductividad",ItemsSource=new[]{"Día","Semana","Mes","Año"},SelectedIndex=0,Width=115};
            var fecha=new DatePicker {Name="FechaProductividad",SelectedDate=DateTime.Today,Margin=new Thickness(8,0,8,0),Width=136};
            var consultar=new Button{Content="Actualizar",Padding=new Thickness(14,4,14,4)};
            var cabecera=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
            cabecera.Children.Add(periodo);cabecera.Children.Add(fecha);cabecera.Children.Add(consultar);
            DockPanel.SetDock(cabecera,Dock.Top);basePanel.Children.Add(cabecera);
            var alcance=new TextBlock{Name="AlcanceProductividad",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};
            DockPanel.SetDock(alcance,Dock.Top);basePanel.Children.Add(alcance);
            var tabla=new DataGrid{Name="ResumenProductividad",AutoGenerateColumns=false,IsReadOnly=true};
            var encabezados=new[]{"Diseñador","Tipo de diseño","Pend. actuales","En proceso","Asignadas","Terminadas","Asignación a cierre","Prom. activo","Prom. espera","Diseño en plazo"};
            var propiedades=new[]{"Persona","Tipo","Pendientes","Proceso","Asignadas","Terminadas","Transcurrido","Activo","Autorizacion","Plazo"};
            for(int i=0;i<encabezados.Length;i++)
                tabla.Columns.Add(new DataGridTextColumn{Header=encabezados[i],Binding=new Binding(propiedades[i]),Width=new DataGridLength(1,DataGridLengthUnitType.Star)});
            basePanel.Children.Add(tabla);
            Action actualizar=()=>
            {
                DateTime dia=(fecha.SelectedDate??DateTime.Today).Date;
                DateTime inicio=dia,fin=dia.AddDays(1);
                switch(periodo.SelectedIndex)
                {
                    case 1:inicio=dia.AddDays(-((int)dia.DayOfWeek+6)%7);fin=inicio.AddDays(7);break;
                    case 2:inicio=new DateTime(dia.Year,dia.Month,1);fin=inicio.AddMonths(1);break;
                    case 3:inicio=new DateTime(dia.Year,1,1);fin=inicio.AddYears(1);break;
                }
                tabla.ItemsSource=Resumir(area,inicio,fin);
                alcance.Text=inicio.ToString("dd/MM/yyyy")+" al "+fin.AddDays(-1).ToString("dd/MM/yyyy")+
                    " · Los pendientes y en proceso corresponden a la cola actual. En plazo compara el cierre de diseño con la fecha prometida."+
                    " El tiempo transcurrido usa la última asignación antes del cierre. El tiempo activo solo se informa para inicios y cierres efectivos del registro anterior, excluyendo esperas y reasignaciones. La cifra entre paréntesis indica la muestra.";
            };
            consultar.Click+=(s,e)=>actualizar();
            periodo.SelectionChanged+=(s,e)=>actualizar();
            fecha.SelectedDateChanged+=(s,e)=>actualizar();
            ventana.Content=basePanel;actualizar();ventana.ShowDialog();
        }
    }
}