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
            Title = "Impresos Álvarez · Tableros de Áreas" + EntornoAprobado.EtiquetaPruebas;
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

        }



        private void Abrir(string area)
        {
            var usuario = (Owner as MainWindow)?.CurrentUser;
            if (usuario == null) return;
            if(!abiertas.TryGetValue(area,out var tablero))
            {
                bool verFinanzas = usuario.tipo == "ADMIN" || usuario.tipo == "RECEPCION";
                tablero=new TableroSupervision(area, verFinanzas){Owner=this};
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