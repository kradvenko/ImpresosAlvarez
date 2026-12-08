using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace ImpresosAlvarez
{
    public partial class CobranzaPendiente : Window
    {
        private ConsultaCobranza.Consulta datos;
        private bool cargando;

        internal CobranzaPendiente()
        {
            InitializeComponent();
            Encabezado.Text = "Notas sin pagar";
            Title = Encabezado.Text + EntornoAprobado.EtiquetaPruebas;
        }

        private async void Cargar_Click(object sender, RoutedEventArgs e)
        {
            if (cargando) return;
            cargando = true;
            Aviso.Text = "Consultando notas…";
            try
            {
                datos = await Task.Run(ConsultaCobranza.CargarNotas);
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

        private void Filtrar(object sender, RoutedEventArgs e) { if (datos != null) Mostrar(); }

        private void Mostrar()
        {
            string criterio = Buscar.Text.Trim().TrimStart('#').Trim();
            var comparacion = ConsultaCobranza.Cultura.CompareInfo;
            var visibles = datos.Filas.Where(d => criterio == "" || comparacion.IndexOf(d.Folio + " " + d.Cliente, criterio,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0)
                .OrderBy(d => d.Fecha ?? DateTime.MaxValue).ThenBy(d => d.Folio).ToList();
            Documentos.ItemsSource = visibles;
            Cantidad.Text = "Notas pendientes · " + visibles.Count;
            Saldo.Text = "Saldo por cobrar · " + visibles.Sum(d => d.Saldo).ToString("C2", ConsultaCobranza.Cultura);
            Aviso.Text = "Solo consulta · El vencimiento se muestra cuando está registrado.";
            if (datos.Cruces > 0)
                Aviso.Text += " " + datos.Cruces + " notas con facturación parcial requieren conciliación y se excluyen del total.";
        }
    }
}