using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ImpresosAlvarez
{
    internal static class IngresosDesarrollo
    {
        internal sealed class Periodo
        {
            internal List<Cobro> Cobros = new List<Cobro>();
            internal decimal Ventas, Pendiente;
            internal int SinFecha, Duplicados;
        }
        public sealed class Cobro
        {
            public DateTime FechaPago {get;set;} public DateTime? Emision {get;set;}
            public string Folio {get;set;} public string Documento {get;set;}
            public string Cliente {get;set;} public string Contribuyente {get;set;}
            public string Medio {get;set;} public decimal Importe {get;set;}
        }
        internal static Periodo Consultar(DateTime desde,DateTime hasta,int? contribuyente,bool saldo)
        {
            var periodo=new Periodo();
            using(var db=new ImpresosBDEntities())
            {
                var notas=db.Notas.AsNoTracking().Where(n=>n.estado=="ACTIVO")
                    .Select(n=>new {Id=n.id_nota,n.numero,n.fecha,n.total}).ToList().ToDictionary(n=>n.Id);
                var facturas=db.Facturas.AsNoTracking().Where(f=>f.estado=="ACTIVO" && (!contribuyente.HasValue||f.id_contribuyente==contribuyente))
                    .Select(f=>new{Id=f.id_factura,f.numero,f.fecha,f.total,f.id_contribuyente}).ToList().ToDictionary(f=>f.Id);
                var contribuyentes=db.Contribuyentes.AsNoTracking().ToDictionary(c=>c.id_contribuyente,c=>c.nombre);
                foreach(var f in facturas.Values)if(EnPeriodo(Fecha(f.fecha),desde,hasta))periodo.Ventas+=Monto(f.total);
                if(!contribuyente.HasValue)
                    foreach(var n in notas.Values)if(EnPeriodo(Fecha(n.fecha),desde,hasta))periodo.Ventas+=Monto(n.total);
                var vistos=new HashSet<string>();
                foreach(var fila in db.CorteDiario.AsNoTracking().Where(c=>c.aplicado=="SI"&&c.total_pagado>0)
                    .OrderByDescending(c=>c.id_corte_diario))
                {
                    if(string.Equals(fila.observaciones?.Trim(),"CANCELADO",StringComparison.OrdinalIgnoreCase))continue;
                    bool factura=fila.id_factura.GetValueOrDefault()>0, nota=fila.id_nota.GetValueOrDefault()>0;
                    if(factura==nota)continue;
                    string folio, persona="", tipo;
                    DateTime? emision;
                    if(factura&&facturas.TryGetValue(fila.id_factura.Value,out var f))
                    {
                        folio=f.numero;emision=Fecha(f.fecha);tipo="Factura";
                        contribuyentes.TryGetValue(f.id_contribuyente,out persona);
                    }
                    else if(nota&&!contribuyente.HasValue&&notas.TryGetValue(fila.id_nota.Value,out var n))
                    {folio=n.numero;emision=Fecha(n.fecha);tipo="Nota";}
                    else continue;
                    var fecha=Fecha(fila.fecha_pago);
                    if(!fecha.HasValue){periodo.SinFecha++;continue;}
                    if(!EnPeriodo(fecha,desde,hasta))continue;
                    decimal importe=Monto(fila.total_pagado);
                    string medio=Medio(fila.referencia);
                    string llave=nota&&fila.id_pago.GetValueOrDefault()>0
                        ? "NotaPago|"+fila.id_nota+"|"+fila.id_pago
                        : tipo+"|"+(factura?fila.id_factura:fila.id_nota)+"|"+fecha.Value.Date.Ticks+"|"+medio+"|"+importe;
                    if(!vistos.Add(llave)){periodo.Duplicados++;continue;}
                    periodo.Cobros.Add(new Cobro {FechaPago=fecha.Value,Emision=emision,Folio=folio,Documento=tipo,Cliente=fila.cliente,
                       Contribuyente=persona,Medio=medio,Importe=importe});
                }
            }
            if(saldo&&!contribuyente.HasValue)
                periodo.Pendiente=ConsultaCobranza.Cargar(true).Filas.Sum(f=>f.Saldo)+ConsultaCobranza.Cargar(false).Filas.Sum(f=>f.Saldo);
            return periodo;
        }

        internal static string Medio(string valor)
        {
            switch((valor??"").Trim().ToUpperInvariant())
            {
                case "EFECTIVO":return "Efectivo";
                case "TRANSFERENCIA":return "Transferencia";
                case "CHEQUE":return "Cheque";
                case "TARJETA":return "Tarjeta";
                default:return "Por identificar";
            }
        }
        private static decimal Monto(double? d)=>Math.Round((decimal)d.GetValueOrDefault(),2,MidpointRounding.AwayFromZero);
        private static bool EnPeriodo(DateTime? d,DateTime a,DateTime b)=>d.HasValue&&d>=a&&d<=b;
        private static DateTime? Fecha(string texto)
        {
            var formatos=new[]{"d/M/yyyy","d-M-yyyy","d/M/yy","yyyy-MM-dd","d/MM/yyyy","dd/MM/yyyy"};
            return DateTime.TryParseExact((texto??"").Trim(),formatos,FlujoDisenoPruebas.Cultura,DateTimeStyles.None,out var d)?d.Date:(DateTime?)null;
        }

        internal static void Abrir(Window padre,Usuarios usuario)
        {
            if(usuario?.tipo!="ADMIN")return;
            var w=new Window{Owner=padre,Title="Control Financiero"+EntornoAprobado.EtiquetaPruebas,Width=1140,Height=720,
                WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var root=new DockPanel{Margin=new Thickness(15)};
            var top=new StackPanel();
            var barra=new WrapPanel{Margin=new Thickness(0,0,0,8)};
            var periodos=new ComboBox{Width=110,ItemsSource=new[]{"Día","Semana","Mes","Año","Personalizado"},SelectedIndex=2,Margin=new Thickness(4)};
            var desde=new DatePicker{Width=110,Margin=new Thickness(4)};
            var hasta=new DatePicker{Width=110,Margin=new Thickness(4)};
            var empresas=new ComboBox{Width=215,DisplayMemberPath="nombre",SelectedValuePath="id_contribuyente",Margin=new Thickness(4)};
            using(var db=new ImpresosBDEntities())
            {
                var lista=db.Contribuyentes.AsNoTracking().OrderBy(c=>c.nombre).ToList();
                lista.Insert(0,new Contribuyentes{id_contribuyente=0,nombre="Todos los contribuyentes"});
                empresas.ItemsSource=lista;empresas.SelectedIndex=0;
            }
            var consultar=new Button{Content="Consultar",Padding=new Thickness(15,4,15,4),Margin=new Thickness(5)};
            foreach(var control in new FrameworkElement[]{periodos,desde,hasta,empresas,consultar})barra.Children.Add(control);
            var resumen=new TextBlock{FontSize=17,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
            var aviso=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,8)};
            var grafica=new StackPanel{Margin=new Thickness(0,0,0,7)};
            top.Children.Add(barra);top.Children.Add(resumen);top.Children.Add(aviso);top.Children.Add(grafica);
            DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
            var tabla=new DataGrid{IsReadOnly=true,AutoGenerateColumns=false,CanUserAddRows=false};
            var columnas=new[]{new[]{"Cobro","FechaPago","dd/MM/yyyy"},new[]{"Emisión","Emision","dd/MM/yyyy"},new[]{"Folio","Folio",""},
                new[]{"Documento","Documento",""},new[]{"Cliente","Cliente",""},new[]{"Contribuyente","Contribuyente",""},
                new[]{"Forma de pago","Medio",""},new[]{"Importe","Importe","C2"}};
            foreach(var col in columnas)
                tabla.Columns.Add(new DataGridTextColumn{Header=col[0],Binding=new System.Windows.Data.Binding(col[1]){StringFormat=col[2]},
                    Width=col[0]=="Cliente"||col[0]=="Contribuyente"?new DataGridLength(1,DataGridLengthUnitType.Star):DataGridLength.Auto});
            root.Children.Add(tabla);w.Content=root;
            Action limites=()=>{
                var hoy=DateTime.Today;
                switch(periodos.SelectedIndex)
                {
                    case 0:desde.SelectedDate=hasta.SelectedDate=hoy;break;
                    case 1:desde.SelectedDate=hoy.AddDays(-((int)hoy.DayOfWeek+6)%7);hasta.SelectedDate=hoy;break;
                    case 2:desde.SelectedDate=new DateTime(hoy.Year,hoy.Month,1);hasta.SelectedDate=hoy;break;
                    case 3:desde.SelectedDate=new DateTime(hoy.Year,1,1);hasta.SelectedDate=hoy;break;
                }
            };
            periodos.SelectionChanged+=(s,e)=>limites();limites();
            consultar.Click+=async(s,e)=>{
                if(!desde.SelectedDate.HasValue||!hasta.SelectedDate.HasValue||desde.SelectedDate>hasta.SelectedDate)
                {aviso.Text="Indica un intervalo válido.";return;}
                var a=desde.SelectedDate.Value;var b=hasta.SelectedDate.Value;
                int? id=empresas.SelectedValue as int?;if(id.GetValueOrDefault()<=0)id=null;
                consultar.IsEnabled=false;aviso.Text="Consultando Corte Diario…";
                try{
                    var anterior=a.AddDays(-1);var largo=(b-a).Days;
                    var datos=await Task.Run(()=>new[]{Consultar(a,b,id,true),Consultar(anterior.AddDays(-largo),anterior,id,false)});
                    var d=datos[0];decimal total=d.Cobros.Sum(c=>c.Importe), prev=datos[1].Cobros.Sum(c=>c.Importe);
                    string pesos(decimal x)=>x.ToString("C2",FlujoDisenoPruebas.Cultura);
                    resumen.Text="Cobrado "+pesos(total)+"   ·   Notas "+pesos(d.Cobros.Where(c=>c.Documento=="Nota").Sum(c=>c.Importe))+
                       "   ·   Facturas "+pesos(d.Cobros.Where(c=>c.Documento=="Factura").Sum(c=>c.Importe))+"   ·   Ventas "+pesos(d.Ventas);
                    aviso.Text="Periodo anterior comparable "+pesos(prev)+(id.HasValue?"":"   ·   Saldo actual reconocido "+pesos(d.Pendiente))+
                       "   ·   "+d.SinFecha+" movimientos sin fecha de cobro   ·   "+d.Duplicados+" registros repetidos conciliados";
                    tabla.ItemsSource=d.Cobros.OrderBy(c=>c.FechaPago).ThenBy(c=>c.Folio).ToList();
                    grafica.Children.Clear();
                    foreach(string nombre in new[]{"Efectivo","Transferencia","Cheque","Tarjeta","Por identificar"})
                    {
                        decimal importe=d.Cobros.Where(c=>c.Medio==nombre).Sum(c=>c.Importe);
                        var linea=new DockPanel();
                        var etiqueta=new TextBlock{Text=nombre+" "+pesos(importe),Width=220,Margin=new Thickness(0,2,4,2)};
                        DockPanel.SetDock(etiqueta,Dock.Left);linea.Children.Add(etiqueta);
                        linea.Children.Add(new ProgressBar{Value=(double)importe,Maximum=Math.Max(1,(double)total),Height=9,Foreground=Brushes.SteelBlue});
                        grafica.Children.Add(linea);
                    }
                }catch(Exception ex){aviso.Text=ex.GetBaseException().Message;}
                finally{consultar.IsEnabled=true;}
            };
            w.Loaded+=(s,e)=>consultar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            w.ShowDialog();
        }
    }
}