using System.Windows;
using System.Collections.Generic;
using System.Windows.Controls;

namespace ImpresosAlvarez
{
    public partial class TablerosAreas : Window
    {
        private readonly Dictionary<string,TableroSupervision> abiertas=new Dictionary<string,TableroSupervision>();

        public TablerosAreas()
        {
            InitializeComponent();
            Window padre=null;
            WindowState previo=WindowState.Normal;
            Activated+=(s,e)=>
            {
                if(padre!=null || Owner==null)return;
                padre=Owner;
                previo=padre.WindowState;
            };
            Closed+=(s,e)=>
            {
                if(padre==null || !padre.IsLoaded || !padre.IsVisible)return;
                Dispatcher.BeginInvoke(new System.Action(()=>
                {
                    if(!padre.IsLoaded || !padre.IsVisible)return;
                    if(padre.WindowState==WindowState.Minimized)
                        padre.WindowState=previo==WindowState.Minimized?WindowState.Normal:previo;
                    padre.Activate();
                }));
            };
            Loaded += (s,e) =>
            {
                foreach (var opcion in new[] { Recepcion, Diseno, Impresion, Terminado })
                {
                    string area = opcion == Diseno ? "DISEÑO" : opcion == Recepcion ? "RECEPCION" : opcion.Tag as string;
                    opcion.Visibility = Permite(area) ? Visibility.Visible : Visibility.Collapsed;
                }
            };
        }

        private bool Permite(string area)
        {
            var usuario = (Owner as MainWindow)?.CurrentUser;
            return usuario?.tipo == "ADMIN" ||
                (area == "DISEÑO" && Login.ActorDeDiseno(usuario) != null) ||
                (area == "RECEPCION" && usuario?.tipo == "RECEPCION") ||
                ((area == "IMPRESION" || area == "TERMINADO") && ProduccionDesarrollo.PuedeOperar(usuario, area));
        }

        private void Abrir(string area)
        {
            if(!Permite(area))return;
            if(!abiertas.TryGetValue(area,out var tablero))
            {
                tablero=new TableroSupervision(area){Owner=this};
                abiertas.Add(area,tablero);
                tablero.Closed+=(s,e)=>abiertas.Remove(area);
                tablero.Show();
            }
            if(tablero.WindowState==WindowState.Minimized)tablero.WindowState=WindowState.Normal;
            tablero.Activate();
        }

        private void Diseno_Click(object sender,RoutedEventArgs e)=>Abrir("DISEÑO");
        private void Recepcion_Click(object sender,RoutedEventArgs e)=>Abrir("RECEPCION");
        private void Produccion_Click(object sender,RoutedEventArgs e)
        {
            var area=(sender as Button)?.Tag as string;
            if(area=="IMPRESION"||area=="TERMINADO")Abrir(area);
        }
    }
}