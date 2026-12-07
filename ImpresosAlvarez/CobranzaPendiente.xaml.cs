using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace ImpresosAlvarez
{
    public partial class CobranzaPendiente : Window
    {
        private readonly bool facturas, control, simulacion;
        private ConsultaCobranza.Consulta datos;
        private bool cargando;

        internal CobranzaPendiente(bool facturas) : this(facturas,false) { }

        internal CobranzaPendiente(bool facturas,bool control,bool simulacion=false)
        {
            this.facturas = facturas;
            this.control = control;
            this.simulacion = simulacion;
            InitializeComponent();
            Encabezado.Text = simulacion?"Facturación digital · SIMULACIÓN LOCAL":control ? "Control de facturas" : facturas ? "Facturas sin pagar" : "Notas sin pagar";
            Title = Encabezado.Text + EntornoAprobado.EtiquetaPruebas;
            Metodos.Visibility = ColumnaMetodo.Visibility = facturas ? Visibility.Visible : Visibility.Collapsed;
            if (!facturas) ColumnaPagos.Header = "Abonos";
            if(simulacion)Documentos.MouseDoubleClick+=Simular;
        }

        private async void Cargar_Click(object sender, RoutedEventArgs e)
        {
            if (cargando) return;
            cargando = true;
            Aviso.Text = "Consultando ImpresosBD_Desarrollo…";
            try
            {
                datos = await Task.Run(() => ConsultaCobranza.Cargar(facturas,control));
                Aviso.ToolTip=null;
                Mostrar();
            }
            catch (Exception ex)
            {
                Aviso.ToolTip=ex.GetBaseException().Message;
                Aviso.Text = "No se pudo consultar la base de datos. Usa Actualizar para volver a intentar.";
            }
            finally { cargando = false; }
        }

        private void Simular(object sender,System.Windows.Input.MouseButtonEventArgs e)
        {
            if(!(Documentos.SelectedItem is ConsultaCobranza.Documento d))return;
            string metodo=d.Metodo;
            string resumen="SIMULACIÓN LOCAL · SIN VALIDEZ FISCAL\n\nFolio: "+d.Folio+
                "\nCliente: "+d.Cliente+"\nMétodo: "+metodo+"\nEstado registrado: "+d.Estado+
                "\nImporte original: "+d.Original.ToString("C2",ConsultaCobranza.Cultura);
            MessageBox.Show(this,resumen,"Vista previa de facturación");
        }

        private void Filtrar(object sender, RoutedEventArgs e) { if (datos != null) Mostrar(); }

        private void Mostrar()
        {
            string criterio = Buscar.Text.Trim().TrimStart('#').Trim();
            string metodo = PUE.IsChecked == true ? "PUE" : PPD.IsChecked == true ? "PPD" : SinMetodo.IsChecked==true?"Sin confirmar":null;
            var comparacion = ConsultaCobranza.Cultura.CompareInfo;
            var visibles = datos.Filas.Where(d => (!facturas || metodo==null || d.Metodo == metodo) &&
                (criterio == "" || comparacion.IndexOf(d.Folio + " " + d.Cliente, criterio,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0))
                .OrderBy(d => d.Fecha ?? DateTime.MaxValue).ThenBy(d => d.Folio).ToList();
            Documentos.ItemsSource = visibles;
            Cantidad.Text = (control ? "Facturas · " : facturas ? "Facturas pendientes · " : "Notas pendientes · ") + visibles.Count;
            Saldo.Text = "Saldo por cobrar · " + visibles.Sum(d => d.Saldo).ToString("C2", ConsultaCobranza.Cultura);
            Aviso.Text = simulacion?"Doble clic en una factura para abrir su vista previa de simulación.":"Solo consulta · El vencimiento se muestra cuando está registrado.";
            if (facturas && datos.SinMetodo > 0)
                Aviso.Text += " " + datos.SinMetodo + " facturas tienen método sin confirmar. Se pueden consultar por separado.";
            if (!facturas && datos.Cruces > 0)
                Aviso.Text += " " + datos.Cruces + " notas con facturación parcial requieren conciliación y se excluyen del total.";
        }
    }
}