using System.Windows;
using System.Linq;
using System.Windows.Controls;

namespace ImpresosAlvarez
{
    public partial class TablerosAreas : Window
    {
        public TablerosAreas()
        {
            InitializeComponent();
            Title = "Impresos Álvarez · Tableros de Áreas" + EntornoAprobado.EtiquetaPruebas;
        }

        private void Abrir(string area)
        {
            var menu = Owner as MainWindow;
            var usuario = menu?.CurrentUser;
            if (!AccesosAreaDesarrollo.Vigente(usuario)) return;
            var tablero=Owner.OwnedWindows.OfType<TableroSupervision>().FirstOrDefault(v=>Equals(v.Tag,area));
            if(tablero==null)
            {
                bool verFinanzas = usuario.tipo == "ADMIN" || usuario.tipo == "RECEPCION";
                tablero=new TableroSupervision(area, verFinanzas){Owner=Owner,Tag=area};
                menu.MostrarModulo(tablero);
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