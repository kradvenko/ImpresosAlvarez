using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para OrdenesAnteriores.xaml
    /// </summary>
    public partial class OrdenesAnteriores : Window
    {
        List<Ordenes> _anteriores;
        Clientes ClienteElegido;
        NuevaOrden _Parent;

        public OrdenesAnteriores(Clientes ClienteElegido, NuevaOrden Parent)
        {
            InitializeComponent();
            this.ClienteElegido = ClienteElegido;
            this._Parent = Parent;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                _anteriores = dbContext.Ordenes.Where(A => A.id_cliente == ClienteElegido.id_cliente).OrderByDescending(A => A.id_orden).ToList();
                dgOrdenesAnteriores.ItemsSource = null;
                dgOrdenesAnteriores.ItemsSource = _anteriores;
            }
        }

        private void dgOrdenesAnteriores_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (dgOrdenesAnteriores.SelectedItem != null)
                {
                    AplicarOrden((Ordenes)dgOrdenesAnteriores.SelectedItem);

                    this.Close();
                }
            }
            catch (Exception exc)
            {
                MessageBox.Show("ERROR ORDEN ANTERIOR: " + exc.Message);
            }
        }

        internal void AplicarOrden(Ordenes Anterior)
        {
            if (_Parent.SeleccionarReferenciaEnEdicion(Anterior)) return;
            const string prefijo = "[PRUEBA] ";
            string trabajo = Anterior.nombre_trabajo ?? "";
            if (EntornoAprobado.Desarrollo && trabajo.StartsWith(prefijo, StringComparison.Ordinal)) trabajo = trabajo.Substring(prefijo.Length);
            bool lona = FlujoDisenoPruebas.EsLona(Anterior);
            _Parent.cbTipoOrden.SelectedIndex = lona ? 1 : 0;
            if (lona)
            {
                using (var db = new ImpresosBDEntities()) _Parent.MostrarMateriales(DetalleLona.Leer(db, Anterior));
                _Parent.tbTelefono.Text = Anterior.telefono;
                _Parent.tbSolicita.Text = Anterior.solicitante;
                _Parent.tbNombreTrabajoLona.Text = trabajo;
                _Parent.tbCantidadLona.Text = FormatoOrden.Unidades(Anterior.cantidad);
                _Parent.tbDescripcionLona.Text = Anterior.especificaciones;
                _Parent.tbCostoAnterior.Text = FormatoOrden.Dinero(Anterior.costo_anterior);
                _Parent.tbNotas.Text = Anterior.otros_4;
                _Parent.tbOrdenAnterior.Text = Anterior.numero.ToString();
                _Parent.dtpFechaNegativo.Text = Anterior.fecha_solicita;
                _Parent.tbLonaMedida.Text = Anterior.lona_medida;
                _Parent.tbLonaAcabadoOtro.Text = Anterior.lona_acabado_otro;
                _Parent.tbLonaObservaciones.Text = Anterior.lona_acabado_observaciones;
                _Parent.tbNotasRecepcion.Text = Anterior.notas_recepcion;
                _Parent.tbVinilMedida.Text = Anterior.vinil_medida;
                _Parent.tbVinilObservaciones.Text = Anterior.vinil_observaciones;
                _Parent.tbOtroMaterial.Text = Anterior.otro_material;
                _Parent.cbEnvioA.Text = Anterior.envio_a;
                _Parent.chbLonaNormal.IsChecked = Anterior.lona_normal == "SI";
                _Parent.chbLonaTraslucida.IsChecked = Anterior.lona_traslucida == "SI";
                _Parent.chbLonaUv.IsChecked = Anterior.lona_impresion_uv == "SI";
                _Parent.chbLonaEcosolvente.IsChecked = Anterior.lona_impresion_ecosolvente == "SI";
                _Parent.chbLonaAcabadoBYO.IsChecked = Anterior.lona_acabado_byo == "SI";
                _Parent.chbLonaAcabadoBastilla.IsChecked = Anterior.lona_acabado_bastilla == "SI";
                _Parent.chbLonaAcabadoSobrante.IsChecked = Anterior.lona_acabado_sobrante == "SI";
                _Parent.chbLonaAcabadoBolsa.IsChecked = Anterior.lona_acabado_bolsa == "SI";
                _Parent.chbVinilBrillante.IsChecked = Anterior.vinil_tipo_brillante == "SI";
                _Parent.chbVinilMate.IsChecked = Anterior.vinil_tipo_mate == "SI";
                _Parent.chbVinilUv.IsChecked = Anterior.vinil_impresion_uv == "SI";
                _Parent.chbVinilEcosolvente.IsChecked = Anterior.vinil_impresion_ecosolvente == "SI";
                _Parent.chbVinilEcono.IsChecked = Anterior.vinil_econo == "SI";
                _Parent.chbVinilEcoGris.IsChecked = Anterior.vinil_ecogris == "SI";
                _Parent.chbVinilAlta.IsChecked = Anterior.vinil_alta == "SI";
                _Parent.chbVinilMicro.IsChecked = Anterior.vinil_micro == "SI";
                _Parent.chbVinilTrans.IsChecked = Anterior.vinil_trans == "SI";
                _Parent.chbVinilEstBlanco.IsChecked = Anterior.vinil_est_blanco == "SI";
                _Parent.chbVinilEstTrans.IsChecked = Anterior.vinil_est_trans == "SI";
                _Parent.chbVinilReflejante.IsChecked = Anterior.vinil_reflejante == "SI";
                _Parent.RutaOrden = Anterior.ruta;
                return;
            }


            _Parent.tbTelefono.Text = Anterior.telefono;
            _Parent.tbSolicita.Text = Anterior.solicitante;
            _Parent.tbNombreTrabajo.Text = trabajo;
            _Parent.tbCantidad.Text = FormatoOrden.Unidades(Anterior.cantidad);
            _Parent.tbColorTintas.Text = Anterior.color_tintas;
            _Parent.tbTipoPapel.Text = Anterior.tipo_papel;
            _Parent.cbTamaño.Text = Anterior.tamano;
            _Parent.cbPrimeraCopia.Text = Anterior.copia_1;
            _Parent.cbSegundaCopia.Text = Anterior.copia_2;
            _Parent.cbTerceraCopia.Text = Anterior.copia_3;
            _Parent.cbCuartaCopia.Text = Anterior.copia_4;
            _Parent.tbCostoAnterior.Text = FormatoOrden.Dinero(Anterior.costo_anterior);
            _Parent.tbNotas.Text = Anterior.otros_4;
            _Parent.tbDescripcion.Text = Anterior.especificaciones;
            _Parent.tbOrdenAnterior.Text = Anterior.numero.ToString();
            _Parent.dtpFechaNegativo.Text = Anterior.fecha_solicita.ToString();
            _Parent.tbNotasRecepcion.Text = Anterior.notas_recepcion;


            if (Anterior.pegado == "SI")
            {
                _Parent.chbPegado.IsChecked = true;
            }
            else
            {
                _Parent.chbPegado.IsChecked = false;
            }
            if (Anterior.engrapado == "SI")
            {
                _Parent.chbEngrapado.IsChecked = true;
            }
            else
            {
                _Parent.chbEngrapado.IsChecked = false;
            }
            if (Anterior.perforacion == "SI")
            {
                _Parent.chbPerforacion.IsChecked = true;
            }
            else
            {
                _Parent.chbPerforacion.IsChecked = false;
            }
            if (Anterior.rojo == "SI")
            {
                _Parent.chbRojo.IsChecked = true;
            }
            else
            {
                _Parent.chbRojo.IsChecked = false;
            }
            if (Anterior.blanco == "SI")
            {
                _Parent.chbBlanco.IsChecked = true;
            }
            else
            {
                _Parent.chbBlanco.IsChecked = false;
            }
            if (Anterior.con_folio == "SI")
            {
                _Parent.cbConFolio.Text = "SI";
                int del = int.Parse(Anterior.al_numero);
                int al = del + (int)Anterior.cantidad;
                _Parent.tbDelNumero.Text = (del + 1).ToString();
                _Parent.tbAlNumero.Text = al.ToString();
            } 
            else
            {
                _Parent.cbConFolio.Text = "NO";
            }
            _Parent.RutaOrden = Anterior.ruta;
        }

        private void tbBusqueda_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (tbBusqueda.Text.Length > 0)
                {
                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    {
                        _anteriores = dbContext.Ordenes.Where(A => A.nombre_trabajo.Contains(tbBusqueda.Text) && A.id_cliente == ClienteElegido.id_cliente).OrderByDescending(A => A.id_orden).ToList();
                        dgOrdenesAnteriores.ItemsSource = null;
                        dgOrdenesAnteriores.ItemsSource = _anteriores;
                    }
                    
                }
                else
                {
                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    {
                        _anteriores = dbContext.Ordenes.Where(A => A.id_cliente == ClienteElegido.id_cliente).OrderByDescending(A => A.id_orden).ToList();
                        dgOrdenesAnteriores.ItemsSource = null;
                        dgOrdenesAnteriores.ItemsSource = _anteriores;
                    }
                }
            }
        }
    }
}
