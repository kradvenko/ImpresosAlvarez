using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Fila=ImpresosAlvarez.ProduccionDesarrollo.Fila;

namespace ImpresosAlvarez
{
    public partial class TableroImpresion : Window
    {
        private string[] personal=new string[0];
        private readonly DispatcherTimer consulta=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
        private readonly DispatcherTimer rotacion=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};
        private List<Fila> datos=new List<Fila>();
        private bool cargando,pendiente,cerrada,tv;
        private int pagina,paginas=1;

        public TableroImpresion()
        {
            InitializeComponent();
            Title = "Operación de Impresión · Supervisión" + EntornoAprobado.EtiquetaPruebas;
            TituloImpresion.Text += EntornoAprobado.EtiquetaPruebas;
            consulta.Tick+=async(s,e)=>await Cargar();
            rotacion.Tick+=(s,e)=>{pagina=(pagina+1)%paginas;Mostrar();};
        }

        private async void Cargado(object sender,RoutedEventArgs e)
        {
            var principal=MainWindow.MenuDelModulo(this) ?? (Owner is TablerosAreas areas ? MainWindow.MenuDelModulo(areas) : null);
            if(!ProduccionDesarrollo.PuedeOperar(principal?.CurrentUser,"IMPRESION") ||
                !AccesosAreaDesarrollo.Vigente(principal.CurrentUser)){Close();return;}
            FlujoDisenoPruebas.OrdenesActualizadas+=Cambio;
            consulta.Start();
            await Cargar();
        }

        private void Cerrado(object sender,EventArgs e)
        {
            cerrada=true;consulta.Stop();rotacion.Stop();
            FlujoDisenoPruebas.OrdenesActualizadas-=Cambio;
        }

        private void Cambio(object sender,EventArgs e)=>Dispatcher.BeginInvoke(new Action(async()=>await Cargar()));
        private async void Actualizar_Click(object sender,RoutedEventArgs e)=>await Cargar();

        private async Task Cargar()
        {
            if(cerrada)return;
            if(cargando){pendiente=true;return;}
            cargando=true;
            try
            {
                var lectura=await Task.Run(()=>new {Filas=ProduccionDesarrollo.Consultar("IMPRESION"),
                    Personal=ProduccionDesarrollo.Personal("IMPRESION").Select(p=>p.Nombre).ToArray()});
                datos=lectura.Filas;
                personal=lectura.Personal;
                if(cerrada)return;
                Mostrar();
                Conexion.Text="LocalDB · "+DateTime.Now.ToString("HH:mm:ss");
            }
            catch(Exception){Conexion.Text="Consulta no disponible";}
            finally
            {
                cargando=false;
                if(pendiente&&!cerrada){pendiente=false;await Cargar();}
            }
        }

        private void Filtrar(object sender,RoutedEventArgs e){if(IsLoaded){pagina=0;Mostrar();}}

        private void Mostrar()
        {
            if(Columnas==null||Buscar==null||Filtro==null)return;
            string texto=Buscar.Text.Trim().TrimStart('#');
            var alcance=datos.Where(f=>MaterialesDesarrollo.CoincideMaterial(texto,f.Folio,f.Trabajo,f.Cliente,f.Especificaciones)).ToList();
            var activas=alcance.Where(f=>f.Version!=null&&!f.Fin.HasValue&&f.Etapa=="IMPRESION").ToList();
            var hoy=alcance.Where(f=>f.Fin?.Date==DateTime.Today).ToList();
            SinAsignar.Text="Sin asignar · "+activas.Count(f=>f.Estado=="Sin asignar");
            Asignadas.Text="Asignadas · "+activas.Count(f=>f.Estado=="Asignada");
            EnProceso.Text="En proceso · "+activas.Count(f=>f.Estado=="En proceso");
            Vencidas.Text="Vencidas · "+activas.Count(f=>f.Riesgo<0);
            TerminadasHoy.Text="Terminadas hoy · "+hoy.Count;
            string filtro=(Filtro.SelectedItem as ComboBoxItem)?.Content as string ?? "Activas";
            var visibles=filtro=="Terminadas"?alcance.Where(f=>f.Fin.HasValue):
                filtro=="Históricas"?alcance.Where(f=>f.Version==null):activas;
            var ordenadas=visibles.OrderBy(f=>SemaforoEntrega.Calcular(f.FechaEntrega,false).Orden)
                .ThenByDescending(f=>f.Prioridad=="URGENTE").ThenBy(f=>f.FechaEntrega??DateTime.MaxValue).ThenBy(f=>f.Id).ToList();
            var responsables=personal.Concat(ordenadas.Select(f=>f.Responsable)).Where(n=>!string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var grupos=new[]{""}.Concat(responsables).Select(nombre=>ordenadas.Where(f=>f.Responsable==nombre).ToList()).ToArray();
            int capacidad=tv?Math.Max(1,(int)((ActualHeight-190)/184)):int.MaxValue;
            paginas=tv?Math.Max(1,(grupos.Max(g=>g.Count)+capacidad-1)/capacidad):1;
            pagina=Math.Min(pagina,paginas-1);
            var cols=new List<Columna>();
            for(int i=0;i<grupos.Length;i++)
            {
                string nombre=i==0?(grupos[0].Any(f=>f.ResponsableId.HasValue)?"Sin asignar / otros":"Sin asignar"):responsables[i-1];
                var terminadas=i==0?new List<Fila>():hoy.Where(f=>f.Responsable==nombre).ToList();
                var tiempos=terminadas.Where(f=>f.Inicio.HasValue&&f.Fin>=f.Inicio)
                    .Select(f=>(f.Fin.Value-f.Inicio.Value).TotalMinutes).ToList();
                string productividad=i==0?"": " · Hoy "+terminadas.Count+
                    (tiempos.Count==0?"":" · Prom. "+tiempos.Average().ToString("0.#")+" min");
                cols.Add(new Columna{Nombre=nombre,Indicador=filtro+" "+grupos[i].Count+productividad,
                    Tarjetas=grupos[i].Skip(tv?pagina*capacidad:0).Take(capacidad).Select(f=>new Tarjeta(f)).ToList()});
            }
            Columnas.ItemsSource=cols;
            Pie.Text=filtro+" · "+ordenadas.Count+" folios"+(tv?" · Página "+(pagina+1)+"/"+paginas+" · F11 o Esc para salir":" · F11 para vista TV");
        }

        private void Pantalla_Click(object sender,RoutedEventArgs e)=>Pantalla();
        private void Tecla(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.F11||(tv&&e.Key==Key.Escape)){Pantalla();e.Handled=true;}
        }

        private void Pantalla()
        {
            tv=!tv;pagina=0;
            WindowState=WindowState.Normal;
            WindowStyle=tv?WindowStyle.None:WindowStyle.SingleBorderWindow;
            WindowState=WindowState.Maximized;
            Herramientas.Visibility=tv?Visibility.Collapsed:Visibility.Visible;
            Columnas.FontSize=tv?15:12;
            if(tv)rotacion.Start();else rotacion.Stop();
            Mostrar();
        }

        public sealed class Columna
        {
            public string Nombre{get;set;}
            public string Indicador{get;set;}
            public List<Tarjeta> Tarjetas{get;set;}
        }

        public sealed class Tarjeta
        {
            private readonly Fila fila;
            private readonly SemaforoEntrega entrega;
            internal Tarjeta(Fila fila){this.fila=fila;entrega=SemaforoEntrega.Calcular(fila.FechaEntrega,fila.Fin.HasValue);}
            public string Folio=>"#"+fila.Folio;
            public string Trabajo=>fila.Trabajo;
            public string Cliente=>fila.Cliente;
            public string Especificaciones=>fila.Especificaciones;
            public string Responsable=>(string.IsNullOrEmpty(fila.Responsable)?"Sin responsable":fila.Responsable)+
                (string.IsNullOrEmpty(fila.Maquina)?"":" · "+fila.Maquina);
            public string Estatus=>fila.Estado+(fila.Prioridad=="URGENTE"?" · URGENTE":"");
            public string Fechas
            {
                get
                {
                    DateTime? ingreso=fila.Ingreso??FlujoDisenoPruebas.LeerFecha(fila.IngresoOriginal);
                    return (fila.FechaEntrega.HasValue?"Entrega "+fila.FechaEntrega.Value.ToString("dd/MM"):"Sin fecha")+
                        (ingreso.HasValue?" · "+Math.Max(0,((fila.Fin??DateTime.Today).Date-ingreso.Value.Date).Days)+" d en área":"");
                }
            }
            public string Semaforo=>entrega.Texto;
            public string Color=>entrega.Color;
        }
    }
}