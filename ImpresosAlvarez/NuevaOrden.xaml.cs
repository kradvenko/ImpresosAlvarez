using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Text.RegularExpressions;
using ImpresosAlvarez.Entity;
using System.Data.Entity;
using System.Data.Entity.Validation;
using System.Data.Entity.Core.Metadata.Edm;
using System.Data.Entity.Infrastructure;
using iText.Layout;
using iText.Kernel.Pdf;
using iText.Kernel.Geom;
using iText.Kernel.Font;
using iText.Layout.Element;
using iText.Layout.Properties;
using iText.IO.Font.Constants;
using System.Diagnostics;
using iText.IO.Image;
using iText.Kernel.Colors;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para NuevaOrden.xaml
    /// </summary>
    public partial class NuevaOrden : Window
    {
        List<Clientes> _clientes;
        List<Usuarios> _usuarios;
        List<Ordenes> _anteriores;

        Clientes ClienteElegido;

        public String RutaOrden;
        internal Usuarios UsuarioRecepcion { get; set; }
        private readonly int? ordenEnEdicion;
        private readonly Guid solicitudAlta=Guid.NewGuid();
        private System.Data.Entity.Infrastructure.DbPropertyValues ordenOriginal;
        private string tipoOriginal, entregaOriginal;
        private DetalleLona lonaOriginal;
        public NuevaOrden()
        {
            InitializeComponent();
            Title = "Recepción · Nueva orden" + EntornoAprobado.EtiquetaPruebas;
        }

        internal NuevaOrden(int idOrden, Usuarios usuario) : this()
        {
            ordenEnEdicion = idOrden;
            UsuarioRecepcion = usuario;
            Title = "Recepción · Editar orden" + EntornoAprobado.EtiquetaPruebas;
        }

        private DetalleLona CapturarMateriales() => new DetalleLona
        {
            Lona = MaterialLona.IsChecked == true,
            Vinil = MaterialVinil.IsChecked == true,
            Otro = MaterialOtro.IsChecked == true,
            MedidaOtro = MedidaOtro.Text.Trim(),
            ObservacionesOtro = ObservacionesOtro.Text.Trim(),
            OtrosVinil = OtrosVinil.Text.Trim(),
            Correo = tbCorreoLona.Text.Trim()
        };

        internal void MostrarMateriales(DetalleLona detalle)
        {
            MaterialLona.IsChecked = detalle.Lona;
            MaterialVinil.IsChecked = detalle.Vinil;
            MaterialOtro.IsChecked = detalle.Otro;
            MedidaOtro.Text = detalle.MedidaOtro ?? "";
            ObservacionesOtro.Text = detalle.ObservacionesOtro ?? "";
            OtrosVinil.Text = detalle.OtrosVinil ?? "";
            tbCorreoLona.Text = detalle.Correo ?? "";
        }

        internal bool SeleccionarReferenciaEnEdicion(Ordenes anterior)
        {
            if (!ordenEnEdicion.HasValue) return false;
            if (anterior.id_orden == ordenEnEdicion.Value)
                throw new InvalidOperationException("La orden no puede referenciarse a sí misma.");
            tbOrdenAnterior.Text = anterior.numero.ToString();
            dtpFechaNegativo.SelectedDate = FlujoDisenoPruebas.LeerFecha(anterior.fecha_solicita);
            return true;
        }

        private void btnOrdenesAnteriores_Click(object sender, RoutedEventArgs e)
        {
            if (ClienteElegido != null)
            {
                OrdenesAnteriores ant = new OrdenesAnteriores(ClienteElegido, this) { Owner = this };
                ant.ShowDialog();
            }
        }

        private void tbClientes_SelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var cliente = tbClientes.SelectedItem as Clientes;
            if (cliente?.id_cliente == ClienteElegido?.id_cliente) return;
            ClienteElegido = cliente;
            tbTelefono.Text = cliente?.telefono1 ?? cliente?.telefono2 ?? "";
            tbSolicita.Text = cliente?.contacto ?? "";
            tbCorreoLona.Clear();
            if (cliente != null)
            {
                using (var db = new ImpresosBDEntities())
                {
                    var correos = db.Correos.Where(c => c.id_cliente == cliente.id_cliente && c.correo != null && c.correo.Trim() != "")
                        .Select(c => c.correo.Trim()).Distinct().Take(2).ToList();
                    if (correos.Count == 1) tbCorreoLona.Text = correos[0];
                }
            }
            tbOrdenAnterior.Clear();
            dtpFechaNegativo.SelectedDate = null;
            RutaOrden = null;
        }

        private void btnGuardar_Click(object sender, RoutedEventArgs e)
        {
            btnGuardar.IsEnabled = false;
            try
            {
                if (GuardarOrden(true).HasValue)
                {
                    OrdenGuardada=true;
                    Close();
                }
            }
            finally { btnGuardar.IsEnabled = true; }
        }

        internal int? GuardarOrden(bool confirmar)
        {
            if(!EntornoAprobado.Desarrollo && (UsuarioRecepcion==null||
                (UsuarioRecepcion.tipo!="RECEPCION"&&UsuarioRecepcion.tipo!="ADMIN")||
                !AccesosAreaDesarrollo.Vigente(UsuarioRecepcion)))return null;
            if (ordenEnEdicion.HasValue) return GuardarEdicion(ordenEnEdicion.Value, confirmar);
            if (ClienteElegido == null ||
                !dtpFecha.SelectedDate.HasValue || !dtpEntregaPrueba.SelectedDate.HasValue)
            {
                MessageBox.Show("Selecciona un cliente registrado e indica las fechas de solicitud y entrega.");
                return null;
            }

            var receptor = tbRecibe.SelectedItem as AccesosAreaDesarrollo.Persona;
            if (receptor == null || !AccesosAreaDesarrollo.Receptores().Any(p => p.Id == receptor.Id && p.Nombre == receptor.Nombre))
            {
                MessageBox.Show("Selecciona al colaborador que recibió el pedido.", "Nueva orden");
                tbRecibe.Focus();
                return null;
            }
            string recibe = receptor.Nombre;

            string TipoOrden = cbTipoOrden.Text;
            if (TipoOrden != "NORMAL" && TipoOrden != "LONA/VINIL") return null;
            string tipoDiseno = cbTipoDiseno.SelectedItem as string;
            if (!ClasificacionDiseno.EsValida(tipoDiseno))
            {
                MessageBox.Show("Selecciona el Tipo de diseño antes de guardar.", "Nueva orden");
                cbTipoDiseno.Focus();
                return null;
            }
            var trabajo = TipoOrden == "LONA/VINIL" ? tbNombreTrabajoLona : tbNombreTrabajo;
            var cantidad = TipoOrden == "LONA/VINIL" ? tbCantidadLona : tbCantidad;

            if (!int.TryParse(cantidad.Text, out var cantidadValida) || cantidadValida < 1)
            {
                MessageBox.Show("La cantidad debe ser un entero mayor que cero.");
                cantidad.Focus();
                return null;
            }

            if (confirmar && MessageBox.Show("¿Desea guardar la orden de TIPO " + TipoOrden + "?", "ATENCION", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                return null;
            }
            

            //return null;
            

            if (string.IsNullOrWhiteSpace(trabajo.Text))
            {
                MessageBox.Show("No ha ingresado el nombre del trabajo.");
                trabajo.Focus();
                return null;
            }

            if (tbCotizacion.Text.Length == 0)
            {
                /*
                MessageBox.Show("No ha ingresado la cotización.");
                tbCotizacion.Focus();
                return null;
                */
                tbCotizacion.Text = "0";
            }

            if (tbAnticipo.Text.Length == 0)
            {
                /*
                MessageBox.Show("No ha ingresado el anticipo.");
                tbAnticipo.Focus();
                return null;
                */
                tbAnticipo.Text = "0";
            }

            if (tbCostoAnterior.Text.Length == 0)
            {
                MessageBox.Show("No ha ingresado el costo anterior.");
                tbCostoAnterior.Focus();
                return null;
            }

            if (cbConFolio.Text == "SI")
            {
                if (tbDelNumero.Text.Length == 0)
                {
                    MessageBox.Show("No ha escrito el folio inicial.");
                    tbDelNumero.Focus();
                    return null;
                }
                if (tbAlNumero.Text.Length == 0)
                {
                    MessageBox.Show("No ha escrito el folio final.");
                    tbAlNumero.Focus();
                    return null;
                }
            }

            int idGuardado, folioGuardado;
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                using (DbContextTransaction transaction = dbContext.Database.BeginTransaction())
                {
                    try
                    {
                        ProteccionFolios.Bloquear(dbContext,ProteccionFolios.Orden);
                        var guardada=ProteccionFolios.BuscarGuardado(dbContext,ProteccionFolios.Orden,solicitudAlta);
                        if(guardada!=null)
                        {
                            transaction.Commit();
                            return ImprimirOrdenGuardada(guardada.Id,ProteccionFolios.SiguienteNumero(guardada.Folio),confirmar);
                        }
                        Valores numOrden = dbContext.Valores.OrderBy(v=>v.id_valor).First();
                        var numero=ProteccionFolios.SiguienteNumero(numOrden.numero_orden);
                        while (dbContext.Ordenes.Any(o => o.numero == numero))
                            numero = checked(numero + 1);

                        Ordenes nuevaOrden = new Ordenes();

                        nuevaOrden.id_cliente = ClienteElegido.id_cliente;
                        nuevaOrden.numero = numero;
                        nuevaOrden.telefono = tbTelefono.Text.Trim();
                        nuevaOrden.solicitante = tbSolicita.Text;
                        nuevaOrden.fecha_solicita = dtpFecha.SelectedDate.Value.ToShortDateString();
                        nuevaOrden.hora_solicita = DateTime.Now.ToString("HH:mm:ss");
                        nuevaOrden.quien_recibio = recibe;
                        nuevaOrden.inicio_diseno = "";

                        /*ORDEN NORMAL*/
                        const string prefijoPrueba = "[PRUEBA] ";
                        string nombreTrabajo = trabajo.Text.Trim();
                        nuevaOrden.nombre_trabajo = EntornoAprobado.Desarrollo && nombreTrabajo.Length <= 50 - prefijoPrueba.Length &&
                            !nombreTrabajo.StartsWith(prefijoPrueba, StringComparison.Ordinal)
                            ? prefijoPrueba + nombreTrabajo : nombreTrabajo;
                        nuevaOrden.cantidad = cantidadValida;
                        nuevaOrden.color_tintas = tbColorTintas.Text;
                        nuevaOrden.tipo_papel = tbTipoPapel.Text;
                        nuevaOrden.con_folio = cbConFolio.Text;
                        nuevaOrden.del_numero = tbDelNumero.Text;
                        nuevaOrden.al_numero = tbAlNumero.Text;
                        nuevaOrden.tamano = cbTamaño.Text;
                        nuevaOrden.otros_1 = tbOtros1.Text;
                        nuevaOrden.otros_2 = tbOtros2.Text;
                        nuevaOrden.copia_1 = cbPrimeraCopia.Text;
                        nuevaOrden.copia_2 = cbSegundaCopia.Text;
                        nuevaOrden.copia_3 = cbTerceraCopia.Text;
                        nuevaOrden.copia_4 = cbCuartaCopia.Text;
                        nuevaOrden.otros_3 = tbOtros3.Text;
                        nuevaOrden.otros_4 = tbNotas.Text;
                        nuevaOrden.pegado = chbPegado.IsChecked == true ? "SI" : "NO";
                        nuevaOrden.engrapado = chbEngrapado.IsChecked == true ? "SI" : "NO";
                        nuevaOrden.perforacion = chbPerforacion.IsChecked == true ? "SI" : "NO";
                        nuevaOrden.rojo = chbRojo.IsChecked == true ? "SI" : "NO";
                        nuevaOrden.blanco = chbBlanco.IsChecked == true ? "SI" : "NO";
                        nuevaOrden.especificaciones = TipoOrden == "LONA/VINIL" ? tbDescripcionLona.Text : tbDescripcion.Text;
                        nuevaOrden.notas_recepcion = tbNotasRecepcion.Text;

                        /*ORDEN LONA/VINIL*/
                        nuevaOrden.lona_medida = tbLonaMedida.Text;
                        if (chbLonaNormal.IsChecked == true)
                        {
                            nuevaOrden.lona_normal = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_normal = "NO";
                        }
                        if (chbLonaTraslucida.IsChecked == true)
                        {
                            nuevaOrden.lona_traslucida = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_traslucida = "NO";
                        }
                        if (chbLonaUv.IsChecked == true)
                        {
                            nuevaOrden.lona_impresion_uv = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_impresion_uv = "NO";
                        }
                        if (chbLonaEcosolvente.IsChecked == true)
                        {
                            nuevaOrden.lona_impresion_ecosolvente = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_impresion_ecosolvente = "NO";
                        }
                        if (chbLonaAcabadoBYO.IsChecked == true)
                        {
                            nuevaOrden.lona_acabado_byo = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_acabado_byo = "NO";
                        }
                        if (chbLonaAcabadoBastilla.IsChecked == true)
                        {
                            nuevaOrden.lona_acabado_bastilla = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_acabado_bastilla = "NO";
                        }
                        if (chbLonaAcabadoSobrante.IsChecked == true)
                        {
                            nuevaOrden.lona_acabado_sobrante = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_acabado_sobrante = "NO";
                        }
                        if (chbLonaAcabadoBolsa.IsChecked == true)
                        {
                            nuevaOrden.lona_acabado_bolsa = "SI";
                        }
                        else
                        {
                            nuevaOrden.lona_acabado_bolsa = "NO";
                        }
                        nuevaOrden.lona_acabado_otro = tbLonaAcabadoOtro.Text;
                        nuevaOrden.lona_acabado_observaciones = tbLonaObservaciones.Text;
                        nuevaOrden.vinil_medida = tbVinilMedida.Text;
                        if (chbVinilBrillante.IsChecked == true)
                        {
                            nuevaOrden.vinil_tipo_brillante = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_tipo_brillante = "NO";
                        }
                        if (chbVinilMate.IsChecked == true)
                        {
                            nuevaOrden.vinil_tipo_mate = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_tipo_mate = "NO";
                        }
                        if (chbVinilUv.IsChecked == true)
                        {
                            nuevaOrden.vinil_impresion_uv = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_impresion_uv = "NO";
                        }
                        if (chbVinilEcosolvente.IsChecked == true)
                        {
                            nuevaOrden.vinil_impresion_ecosolvente = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_impresion_ecosolvente = "NO";
                        }
                        if (chbVinilEcono.IsChecked == true)
                        {
                            nuevaOrden.vinil_econo = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_econo = "NO";
                        }
                        if (chbVinilEcoGris.IsChecked == true)
                        {
                            nuevaOrden.vinil_ecogris = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_ecogris = "NO";
                        }
                        if (chbVinilAlta.IsChecked == true)
                        {
                            nuevaOrden.vinil_alta = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_alta = "NO";
                        }
                        if (chbVinilMicro.IsChecked == true)
                        {
                            nuevaOrden.vinil_micro = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_micro = "NO";
                        }
                        if (chbVinilTrans.IsChecked == true)
                        {
                            nuevaOrden.vinil_trans = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_trans = "NO";
                        }
                        if (chbVinilEstBlanco.IsChecked == true)
                        {
                            nuevaOrden.vinil_est_blanco = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_est_blanco = "NO";
                        }
                        if (chbVinilEstTrans.IsChecked == true)
                        {
                            nuevaOrden.vinil_est_trans = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_est_trans= "NO";
                        }
                        if (chbVinilReflejante.IsChecked == true)
                        {
                            nuevaOrden.vinil_reflejante = "SI";
                        }
                        else
                        {
                            nuevaOrden.vinil_reflejante = "NO";
                        }
                        nuevaOrden.vinil_observaciones = tbVinilObservaciones.Text;
                        nuevaOrden.otro_material = tbOtroMaterial.Text;
                        nuevaOrden.envio_a = cbEnvioA.Text;

                        /*PARA TODOS LOS TIPOS DE ORDENES*/
                        nuevaOrden.tipo_orden = TipoOrden;
                        nuevaOrden.estado = "RECEPCION";
                        nuevaOrden.tipo = "COTIZACION";
                        nuevaOrden.total = float.Parse(tbCotizacion.Text);
                        nuevaOrden.anticipo = float.Parse(tbAnticipo.Text);
                        nuevaOrden.costo_anterior = float.Parse(tbCostoAnterior.Text);
                        nuevaOrden.muestra = "";
                        nuevaOrden.fecha_muestra = "";
                        nuevaOrden.prioridad = cbPrioridad.Text;
                        nuevaOrden.pagado = "NO";
                        nuevaOrden.ruta = RutaOrden;
                        nuevaOrden.orden_anterior = tbOrdenAnterior.Text;
                        nuevaOrden.fecha_negativo = dtpFechaNegativo.SelectedDate.HasValue ? dtpFechaNegativo.SelectedDate.Value.ToShortDateString() : "";
                        nuevaOrden.tipo_maquina = cbTipoMaquina.Text;
                        nuevaOrden.autorizado = "NO";

                        dbContext.Ordenes.Add(nuevaOrden);

                        numOrden.numero_orden = checked(numero + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                        numOrden.ultimo_cambio = DateTime.Now.ToString();

                        dbContext.SaveChanges();
                        ClasificacionDiseno.GuardarAlta(dbContext, nuevaOrden.id_orden, tipoDiseno);
                        FlujoDisenoPruebas.RegistrarAlta(dbContext, nuevaOrden, dtpEntregaPrueba.SelectedDate.Value, UsuarioRecepcion?.id_usuario, recibe, ClienteElegido.nombre, TipoOrden == "LONA/VINIL" ? tbCorreoLona.Text.Trim() : null, receptor.Id);
                        if (TipoOrden == "LONA/VINIL") CapturarMateriales().Guardar(dbContext, nuevaOrden.id_orden);
                        ProteccionFolios.RegistrarGuardado(dbContext,ProteccionFolios.Orden,solicitudAlta,nuevaOrden.id_orden,
                            numero.ToString(System.Globalization.CultureInfo.InvariantCulture));
                        transaction.Commit();
                        idGuardado = nuevaOrden.id_orden;
                        folioGuardado = numero;
                    }
                    catch (DbEntityValidationException exc)
                    {
                        if (!confirmar) throw;
                        MostrarValidacion(dbContext, exc, "Nueva orden");
                        return null;
                    }
                    catch (Exception exc)
                    {
                        if (!confirmar) throw;
                        MessageBox.Show(exc.GetBaseException().Message, "Nueva Orden"+EntornoAprobado.EtiquetaPruebas);
                        return null;
                    }
                }
            }
            return ImprimirOrdenGuardada(idGuardado,folioGuardado,confirmar);
        }

        private static void MostrarValidacion(ImpresosBDEntities db, DbEntityValidationException error, string titulo)
        {
            var nombres = new Dictionary<string, string>
            {
                ["nombre_trabajo"] = "Nombre del trabajo",
                ["quien_recibio"] = "Recibe",
                ["lona_medida"] = "Medida de lona",
                ["lona_acabado_otro"] = "Otro acabado de lona",
                ["lona_acabado_observaciones"] = "Observaciones de lona",
                ["vinil_medida"] = "Medida de vinil",
                ["vinil_observaciones"] = "Observaciones de vinil",
                ["otro_material"] = "Otro material",
                ["envio_a"] = "Medio de recepción"
            };
            var modelo = ((IObjectContextAdapter)db).ObjectContext.MetadataWorkspace.GetItems<EntityType>(DataSpace.CSpace);
            var motivos = from entrada in error.EntityValidationErrors
                          let entidad = System.Data.Entity.Core.Objects.ObjectContext.GetObjectType(entrada.Entry.Entity.GetType()).Name
                          from campo in entrada.ValidationErrors
                          let propiedad = modelo.FirstOrDefault(e => e.Name == entidad)?.Properties.FirstOrDefault(p => p.Name == campo.PropertyName)
                          let limite = propiedad?.TypeUsage.Facets.FirstOrDefault(f => f.Name == "MaxLength")?.Value
                          let valor = propiedad == null ? null : entrada.Entry.Property(campo.PropertyName).CurrentValue as string
                          let etiqueta = nombres.TryGetValue(campo.PropertyName, out var nombre) ? nombre : campo.PropertyName.Replace('_', ' ')
                          select (entidad == "Ordenes" ? "" : entidad + " · ") + etiqueta + " · " +
                            (limite is int maximo && valor?.Length > maximo
                                ? $"máximo {maximo} caracteres. Se capturaron {valor.Length}."
                                : string.IsNullOrWhiteSpace(valor) ? "revisa el campo obligatorio." : "revisa el valor capturado.");
            MessageBox.Show("Corrige los datos indicados y vuelve a guardar. La captura sigue abierta.\n\n" +
                string.Join("\n", motivos.Distinct()), titulo);
        }

        private int ImprimirOrdenGuardada(int idGuardado,int folioGuardado,bool confirmar)
        {
            try
            {
                UltimoPdf = GenerarPdfOrden(folioGuardado);
                if (confirmar) ArchivosDePruebas.AbrirOrdenPdf(UltimoPdf);
            }
            catch (Exception ex)
            {
                if (!confirmar) throw;
                MessageBox.Show("La orden " + folioGuardado +
                    " ya quedó guardada. Utiliza Reimprimir orden para recuperar el PDF. " + ex.GetBaseException().Message,
                    "Nueva Orden"+EntornoAprobado.EtiquetaPruebas);
            }
            return idGuardado;
        }

        private void CargarEdicion(ImpresosBDEntities db, int id)
        {
            var orden = db.Ordenes.AsNoTracking().Single(o => o.id_orden == id);
            ClienteElegido = _clientes.SingleOrDefault(c => c.id_cliente == orden.id_cliente);
            tbClientes.SelectedItem = ClienteElegido;
            tbClientes.IsEnabled = cbTipoOrden.IsEnabled = false;
            var original = db.Ordenes.Single(o => o.id_orden == id);
            ordenOriginal = db.Entry(original).OriginalValues.Clone();
            tipoOriginal = ClasificacionDiseno.LeerTipo(db, id);
            lblFolioOrden.Content = orden.numero;
            cbTipoOrden.SelectedIndex = FlujoDisenoPruebas.EsLona(orden) ? 1 : 0;
            cbTipoDiseno.SelectedItem = ClasificacionDiseno.Mostrar(tipoOriginal);
            cbPrioridad.SelectedIndex = orden.prioridad == "URGENTE" ? 1 : 0;
            tbTelefono.Text = orden.telefono;
            tbSolicita.Text = orden.solicitante;
            tbRecibe.IsEditable = true;
            tbRecibe.IsReadOnly = true;
            tbRecibe.SelectedIndex = -1;
            tbRecibe.Text = orden.quien_recibio;
            dtpFecha.SelectedDate = FlujoDisenoPruebas.LeerFecha(orden.fecha_solicita);
            dtpFechaNegativo.SelectedDate = FlujoDisenoPruebas.LeerFecha(orden.fecha_negativo);
            entregaOriginal = EntregaGuardada(db, id);
            dtpEntregaPrueba.SelectedDate = FlujoDisenoPruebas.LeerFecha(entregaOriginal);
            tbOrdenAnterior.Text = orden.orden_anterior;
            tbCotizacion.Text = (orden.total ?? 0).ToString();
            tbAnticipo.Text = (orden.anticipo ?? 0).ToString();
            tbCostoAnterior.Text = (orden.costo_anterior ?? 0).ToString();
            tbNombreTrabajo.Text = tbNombreTrabajoLona.Text = orden.nombre_trabajo;
            tbCantidad.Text = tbCantidadLona.Text = orden.cantidad.ToString();
            tbDescripcion.Text = tbDescripcionLona.Text = orden.especificaciones;
            tbNotasRecepcion.Text = orden.notas_recepcion;
            tbColorTintas.Text = orden.color_tintas;
            tbTipoPapel.Text = orden.tipo_papel;
            cbConFolio.Text = orden.con_folio;
            tbDelNumero.Text = orden.del_numero;
            tbAlNumero.Text = orden.al_numero;
            cbTamaño.Text = orden.tamano;
            tbOtros2.Text = orden.otros_2;
            tbOtros1.Text = orden.otros_1;
            cbPrimeraCopia.Text = orden.copia_1;
            cbSegundaCopia.Text = orden.copia_2;
            cbTerceraCopia.Text = orden.copia_3;
            cbCuartaCopia.Text = orden.copia_4;
            tbOtros3.Text = orden.otros_3;
            tbNotas.Text = orden.otros_4;
            chbPegado.IsChecked = orden.pegado == "SI";
            chbEngrapado.IsChecked = orden.engrapado == "SI";
            chbPerforacion.IsChecked = orden.perforacion == "SI";
            chbRojo.IsChecked = orden.rojo == "SI";
            chbBlanco.IsChecked = orden.blanco == "SI";
            cbTipoMaquina.Text = orden.tipo_maquina;
            cbEnvioA.Text = orden.envio_a;
            if (FlujoDisenoPruebas.EsLona(orden))
            {
                lonaOriginal = DetalleLona.Leer(db, orden);
                MostrarMateriales(lonaOriginal);
            }
            tbLonaMedida.Text = orden.lona_medida;
            chbLonaNormal.IsChecked = orden.lona_normal == "SI";
            chbLonaTraslucida.IsChecked = orden.lona_traslucida == "SI";
            chbLonaUv.IsChecked = orden.lona_impresion_uv == "SI";
            chbLonaEcosolvente.IsChecked = orden.lona_impresion_ecosolvente == "SI";
            chbLonaAcabadoBYO.IsChecked = orden.lona_acabado_byo == "SI";
            chbLonaAcabadoBastilla.IsChecked = orden.lona_acabado_bastilla == "SI";
            chbLonaAcabadoSobrante.IsChecked = orden.lona_acabado_sobrante == "SI";
            chbLonaAcabadoBolsa.IsChecked = orden.lona_acabado_bolsa == "SI";
            tbLonaAcabadoOtro.Text = orden.lona_acabado_otro;
            tbLonaObservaciones.Text = orden.lona_acabado_observaciones;
            tbVinilMedida.Text = orden.vinil_medida;
            tbVinilObservaciones.Text = orden.vinil_observaciones;
            tbOtroMaterial.Text = orden.otro_material;
            chbVinilBrillante.IsChecked = orden.vinil_tipo_brillante == "SI";
            chbVinilMate.IsChecked = orden.vinil_tipo_mate == "SI";
            chbVinilUv.IsChecked = orden.vinil_impresion_uv == "SI";
            chbVinilEcosolvente.IsChecked = orden.vinil_impresion_ecosolvente == "SI";
            chbVinilEcono.IsChecked = orden.vinil_econo == "SI";
            chbVinilEcoGris.IsChecked = orden.vinil_ecogris == "SI";
            chbVinilAlta.IsChecked = orden.vinil_alta == "SI";
            chbVinilMicro.IsChecked = orden.vinil_micro == "SI";
            chbVinilTrans.IsChecked = orden.vinil_trans == "SI";
            chbVinilEstBlanco.IsChecked = orden.vinil_est_blanco == "SI";
            chbVinilEstTrans.IsChecked = orden.vinil_est_trans == "SI";
            chbVinilReflejante.IsChecked = orden.vinil_reflejante == "SI";
        }

        private int? GuardarEdicion(int id, bool confirmar)
        {
            double folio;
            try
            {
                using (var db = new ImpresosBDEntities())
                using (var tx = db.Database.BeginTransaction())
                {
                    if (!ClasificacionDiseno.PuedeCorregir(UsuarioRecepcion) || !AccesosAreaDesarrollo.Vigente(UsuarioRecepcion))
                        throw new InvalidOperationException("La sesión no puede editar órdenes.");
                    if (db.Database.SqlQuery<int>("SELECT id_orden FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0;", id).SingleOrDefault() != id)
                        throw new InvalidOperationException("El folio ya no está disponible.");
                    var orden = db.Ordenes.Single(o => o.id_orden == id);
                    var valores = db.Entry(orden).OriginalValues.Clone();
                    var tipoAntes = ClasificacionDiseno.LeerTipo(db, id);
                    var entregaAntes = EntregaGuardada(db, id);
                    var detalleAntes = FlujoDisenoPruebas.EsLona(orden) ? DetalleLona.Leer(db, orden) : null;
                    if (ordenOriginal == null || valores.PropertyNames.Any(c => !Equals(valores[c], ordenOriginal[c]))
                        || !Equals(tipoAntes, tipoOriginal) || !Equals(entregaAntes, entregaOriginal)
                        || FirmaDetalle(detalleAntes) != FirmaDetalle(lonaOriginal))
                        throw new InvalidOperationException("El folio cambió en otra estación. Vuelve a abrirlo antes de guardar.");
                    if (orden.estado == "CANCELADA") throw new InvalidOperationException("La orden está cancelada.");
                    bool lona = FlujoDisenoPruebas.EsLona(orden);
                    string trabajo = (lona ? tbNombreTrabajoLona.Text : tbNombreTrabajo.Text).Trim();
                    if (trabajo == "" || !int.TryParse(lona ? tbCantidadLona.Text : tbCantidad.Text, out int cantidad) || cantidad <= 0)
                        throw new InvalidOperationException("Indica el trabajo y una cantidad válida.");
                    if (!lona && cbConFolio.Text == "SI" && (tbDelNumero.Text.Trim() == "" || tbAlNumero.Text.Trim() == ""))
                        throw new InvalidOperationException("Indica los números inicial y final del folio del trabajo.");
                    orden.nombre_trabajo = trabajo;
                    orden.cantidad = cantidad;
                    orden.orden_anterior = tbOrdenAnterior.Text.Trim();
                    orden.fecha_solicita = dtpFecha.SelectedDate?.ToString("dd/MM/yyyy") ?? orden.fecha_solicita;
                    orden.telefono = tbTelefono.Text;
                    orden.solicitante = tbSolicita.Text;
                    orden.prioridad = cbPrioridad.Text;
                    orden.fecha_negativo = dtpFechaNegativo.SelectedDate?.ToShortDateString() ?? "";
                    orden.especificaciones = lona ? tbDescripcionLona.Text : tbDescripcion.Text;
                    orden.notas_recepcion = tbNotasRecepcion.Text;
                    orden.otros_4 = tbNotas.Text;
                    orden.total = float.Parse(tbCotizacion.Text);
                    orden.anticipo = float.Parse(tbAnticipo.Text);
                    orden.costo_anterior = float.Parse(tbCostoAnterior.Text);
                    if (tbRecibe.SelectedItem is AccesosAreaDesarrollo.Persona receptor)
                    {
                        if (!AccesosAreaDesarrollo.Receptores().Any(p => p.Id == receptor.Id && p.Nombre == receptor.Nombre))
                            throw new InvalidOperationException("La persona seleccionada ya no tiene autorización.");
                        orden.quien_recibio = receptor.Nombre;
                        db.Database.ExecuteSqlCommand("UPDATE dbo.Ordenes SET id_receptor_operativo=@p0 WHERE id_orden=@p1;",receptor.Id,id);
                    }
                    if (lona)
                    {
                        orden.envio_a = cbEnvioA.Text;
                        orden.lona_medida = tbLonaMedida.Text;
                        orden.lona_normal = chbLonaNormal.IsChecked == true ? "SI" : "NO";
                        orden.lona_traslucida = chbLonaTraslucida.IsChecked == true ? "SI" : "NO";
                        orden.lona_impresion_uv = chbLonaUv.IsChecked == true ? "SI" : "NO";
                        orden.lona_impresion_ecosolvente = chbLonaEcosolvente.IsChecked == true ? "SI" : "NO";
                        orden.lona_acabado_byo = chbLonaAcabadoBYO.IsChecked == true ? "SI" : "NO";
                        orden.lona_acabado_bastilla = chbLonaAcabadoBastilla.IsChecked == true ? "SI" : "NO";
                        orden.lona_acabado_sobrante = chbLonaAcabadoSobrante.IsChecked == true ? "SI" : "NO";
                        orden.lona_acabado_bolsa = chbLonaAcabadoBolsa.IsChecked == true ? "SI" : "NO";
                        orden.lona_acabado_otro = tbLonaAcabadoOtro.Text;
                        orden.lona_acabado_observaciones = tbLonaObservaciones.Text;
                        orden.vinil_medida = tbVinilMedida.Text;
                        orden.vinil_observaciones = tbVinilObservaciones.Text;
                        orden.otro_material = tbOtroMaterial.Text;
                        orden.vinil_tipo_brillante = chbVinilBrillante.IsChecked == true ? "SI" : "NO";
                        orden.vinil_tipo_mate = chbVinilMate.IsChecked == true ? "SI" : "NO";
                        orden.vinil_impresion_uv = chbVinilUv.IsChecked == true ? "SI" : "NO";
                        orden.vinil_impresion_ecosolvente = chbVinilEcosolvente.IsChecked == true ? "SI" : "NO";
                        orden.vinil_econo = chbVinilEcono.IsChecked == true ? "SI" : "NO";
                        orden.vinil_ecogris = chbVinilEcoGris.IsChecked == true ? "SI" : "NO";
                        orden.vinil_alta = chbVinilAlta.IsChecked == true ? "SI" : "NO";
                        orden.vinil_micro = chbVinilMicro.IsChecked == true ? "SI" : "NO";
                        orden.vinil_trans = chbVinilTrans.IsChecked == true ? "SI" : "NO";
                        orden.vinil_est_blanco = chbVinilEstBlanco.IsChecked == true ? "SI" : "NO";
                        orden.vinil_est_trans = chbVinilEstTrans.IsChecked == true ? "SI" : "NO";
                        orden.vinil_reflejante = chbVinilReflejante.IsChecked == true ? "SI" : "NO";
                        CapturarMateriales().Guardar(db, id);
                    }
                    else
                    {
                        orden.color_tintas = tbColorTintas.Text;
                        orden.tipo_papel = tbTipoPapel.Text;
                        orden.con_folio = cbConFolio.Text;
                        orden.del_numero = tbDelNumero.Text;
                        orden.al_numero = tbAlNumero.Text;
                        orden.tamano = cbTamaño.Text;
                        orden.otros_1 = tbOtros1.Text;
                        orden.otros_2 = tbOtros2.Text;
                        orden.copia_1 = cbPrimeraCopia.Text;
                        orden.copia_2 = cbSegundaCopia.Text;
                        orden.copia_3 = cbTerceraCopia.Text;
                        orden.copia_4 = cbCuartaCopia.Text;
                        orden.otros_3 = tbOtros3.Text;
                        orden.pegado = chbPegado.IsChecked == true ? "SI" : "NO";
                        orden.engrapado = chbEngrapado.IsChecked == true ? "SI" : "NO";
                        orden.perforacion = chbPerforacion.IsChecked == true ? "SI" : "NO";
                        orden.rojo = chbRojo.IsChecked == true ? "SI" : "NO";
                        orden.blanco = chbBlanco.IsChecked == true ? "SI" : "NO";
                        orden.tipo_maquina = cbTipoMaquina.Text;
                    }
                    folio = orden.numero;
                    try { db.SaveChanges(); }
                    catch (DbEntityValidationException ex) when (confirmar)
                    {
                        MostrarValidacion(db, ex, "Editar orden");
                        return null;
                    }
                    var tipoNuevo = cbTipoDiseno.SelectedItem as string;
                    if (ClasificacionDiseno.EsValida(tipoNuevo) && tipoNuevo != tipoAntes)
                    {
                        db.Database.ExecuteSqlCommand("UPDATE dbo.Ordenes SET tipo_diseno=@p1 WHERE id_orden=@p0;", id, tipoNuevo);
                        db.Database.ExecuteSqlCommand(@"INSERT dbo.CambiosTipoDisenoPruebas(id_orden,id_usuario,anterior,nuevo,motivo)
VALUES(@p0,@p1,NULLIF(@p2,N''),@p3,N'Edición de orden en Recepción');",
                            id, UsuarioRecepcion.id_usuario, tipoAntes ?? "", tipoNuevo);
                        AuditarEdicion(db, id, "Tipo de diseño", tipoAntes, tipoNuevo);
                    }
                    if (dtpEntregaPrueba.SelectedDate.HasValue &&
                        FlujoDisenoPruebas.LeerFecha(entregaAntes) != dtpEntregaPrueba.SelectedDate.Value.Date)
                    {
                        var nuevaFecha = dtpEntregaPrueba.SelectedDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                        db.Database.ExecuteSqlCommand(@"
DECLARE @bit int=(SELECT TOP(1) id_bitacora FROM dbo.Bitacora WHERE id_orden=@p0 ORDER BY id_bitacora DESC);
IF @bit IS NULL INSERT dbo.Bitacora(id_orden,fecha_entrega) VALUES(@p0,@p1);
ELSE UPDATE dbo.Bitacora SET fecha_entrega=@p1 WHERE id_orden=@p0 AND
 (id_bitacora=@bit OR id_bitacora IN(SELECT id_bitacora FROM dbo.FlujoDisenoPruebas WHERE id_orden=@p0));", id, nuevaFecha);
                        AuditarEdicion(db, id, "Fecha de entrega", entregaAntes, nuevaFecha);
                    }
                    var editados = db.Entry(orden).CurrentValues;
                    foreach (var campo in valores.PropertyNames)
                        AuditarEdicion(db, id, campo, Convert.ToString(valores[campo]), Convert.ToString(editados[campo]));
                    if (lona) AuditarEdicion(db, id, "Materiales de LONA/VINIL", FirmaDetalle(detalleAntes), FirmaDetalle(CapturarMateriales()));
                    tx.Commit();
                }
            }
            catch (Exception ex)
            {
                if (!confirmar) throw;
                MessageBox.Show(ex.GetBaseException().Message, "Editar orden");
                return null;
            }

            try
            {
                UltimoPdf = GenerarPdfOrden(folio, permitirHistorica: true);
                if (confirmar) ArchivosDePruebas.AbrirOrdenPdf(UltimoPdf);
            }
            catch (Exception ex)
            {
                if (!confirmar) throw;
                MessageBox.Show("La orden quedó guardada. Puedes volver a imprimirla. " + ex.GetBaseException().Message, "Editar orden");
            }
            FlujoDisenoPruebas.NotificarCambio();
            return id;
        }

        internal static string EtiquetaUrgenciaPdf(string prioridad) =>
            string.Equals(prioridad?.Trim(), "URGENTE", StringComparison.OrdinalIgnoreCase) ? "URGENTE" : "";

        private static string EntregaGuardada(ImpresosBDEntities db, int id) =>
            db.Bitacora.AsNoTracking().Where(b => b.id_orden == id && b.fecha_entrega != null && b.fecha_entrega != "")
                .OrderByDescending(b => b.id_bitacora).Select(b => b.fecha_entrega).FirstOrDefault();

        private static string FirmaDetalle(DetalleLona d) => d == null ? "" : string.Join(" | ",
            d.Lona, d.Vinil, d.Otro, d.MedidaOtro, d.ObservacionesOtro, d.OtrosVinil, d.Correo);

        private void AuditarEdicion(ImpresosBDEntities db, int id, string campo, string antes, string nuevo)
        {
            if (antes == nuevo) return;
            db.Database.ExecuteSqlCommand(@"INSERT dbo.EdicionOrden(id_orden,id_usuario,campo,anterior,nuevo)
VALUES(@p0,@p1,@p2,@p3,@p4);", id, UsuarioRecepcion.id_usuario, campo, antes ?? "", nuevo ?? "");
        }

        internal bool OrdenGuardada { get; private set; }
        internal string UltimoPdf { get; private set; }

        private void btnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void ActualizarReceptores(object sender,EventArgs e)
        {
            int? elegido=(tbRecibe.SelectedItem as AccesosAreaDesarrollo.Persona)?.Id;
            string anterior=tbRecibe.Text;
            tbRecibe.ItemsSource=AccesosAreaDesarrollo.Receptores();
            if(elegido.HasValue)tbRecibe.SelectedValue=elegido.Value;
            if(!elegido.HasValue && ordenEnEdicion.HasValue)tbRecibe.Text=anterior;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            dtpFecha.SelectedDate = DateTime.Now;
            cbTipoDiseno.ItemsSource = ClasificacionDiseno.Tipos;
            cbTipoDiseno.SelectedIndex = -1;

            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                _clientes = dbContext.Clientes.AsNoTracking().OrderBy(c => c.pseudonimo).ToList();
                tbClientes.AutoCompleteSource = _clientes;
                tbRecibe.ItemsSource = AccesosAreaDesarrollo.Receptores();
                tbRecibe.SelectedValue = UsuarioRecepcion?.id_usuario;
                tbCostoAnterior.Text = "0";
                dtpEntregaPrueba.SelectedDate = DateTime.Today.AddDays(2);

                /*
                _usuarios = dbContext.Usuarios.Where(T => T.tipo == "Recepcion" && T.estado == "ACTIVO").ToList();
                cbRecibe.SelectedValuePath = "id_usuario";
                cbRecibe.DisplayMemberPath = "nombre";
                cbRecibe.ItemsSource = _usuarios;
                */

                if (ordenEnEdicion.HasValue) CargarEdicion(dbContext, ordenEnEdicion.Value);
                else lblFolioOrden.Content = dbContext.Valores.First().numero_orden;
            }
        }

        private void PreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            Regex regex = new Regex("[^0-9]+");
            e.Handled = regex.IsMatch(e.Text);
        }

        internal static string GenerarPdfOrden(double folio,bool permitirHistorica=false)
        {
            Ordenes OrdenElegida;
            Clientes ClienteOrden;
            string fechaEntrega;
            string tipoDiseno;
            DetalleLona detalleLona = null;
            using (var dbContext = new ImpresosBDEntities())
            {
                OrdenElegida = dbContext.Ordenes.AsNoTracking().SingleOrDefault(o => o.numero == folio);
                if (OrdenElegida == null || (EntornoAprobado.Desarrollo && !permitirHistorica && !FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden)))
                    throw new InvalidOperationException("Selecciona un folio existente.");
                tipoDiseno = ClasificacionDiseno.Mostrar(ClasificacionDiseno.LeerTipo(dbContext, OrdenElegida.id_orden)).ToUpperInvariant();
                ClienteOrden = dbContext.Clientes.AsNoTracking().Single(c => c.id_cliente == OrdenElegida.id_cliente);
                var fecha = dbContext.Bitacora.Where(b => b.id_orden == OrdenElegida.id_orden)
                    .OrderByDescending(b => b.id_bitacora).Select(b => b.fecha_entrega).FirstOrDefault();
                fechaEntrega = FlujoDisenoPruebas.LeerFecha(fecha)?.ToString("dd/MM/yyyy") ?? "Sin fecha";
                if (FlujoDisenoPruebas.EsLona(OrdenElegida)) detalleLona = DetalleLona.Leer(dbContext, OrdenElegida);
            }
            string NumeroOrden = folio.ToString("0.##", FlujoDisenoPruebas.Cultura);
            string Tipo = OrdenElegida.tipo_orden;
            if (Tipo == "NORMAL")
            {
                String rutaPDF = "";

                Document document = null;

                rutaPDF = ArchivosDePruebas.NuevoPdf("Orden_", NumeroOrden);

                //PdfDocument pdf = new PdfDocument(new PdfReader(@"AlvarezCotizacionL.pdf"), new PdfWriter(ArchivosDePruebas.CrearPdf(rutaPDF)));
                PdfDocument pdf = new PdfDocument(new PdfWriter(ArchivosDePruebas.CrearPdf(rutaPDF)));
                document = new Document(pdf, PageSize.LETTER);

                document.SetMargins(10, 10, 10, 10);

                float[] columnWidths = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
                Table table = new Table(UnitValue.CreatePercentArray(columnWidths));
                PdfFont f = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

                float fs = 9;


                //PRIMER RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Orden de trabajo")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.numero.ToString())));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Recibe")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.quien_recibio)));

                table.AddCell(new Cell(1, 3).SetBackgroundColor(ColorConstants.BLACK).SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .SetFont(f).SetFontSize(16).SetBold().SetFontColor(ColorConstants.WHITE)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.RIGHT)
                    .Add(new Paragraph(EtiquetaUrgenciaPdf(OrdenElegida.prioridad)).SetMargin(0)));
                table.AddCell(new Cell(1, 5).SetFont(f).SetFontSize(16).SetBold()
                    .SetBackgroundColor(ColorConstants.BLACK).SetFontColor(ColorConstants.WHITE)
                    .Add(new Paragraph(tipoDiseno).SetMargin(0)));
                table.AddCell(new Cell(1, 5).SetFont(f).SetFontSize(16).SetBold()
                    .Add(new Paragraph("ENTREGA: " + fechaEntrega).SetMargin(0)));

                //SEGUNDO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Nombre de la empresa")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(ClienteOrden.pseudonimo)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Teléfono")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.telefono)));

                //TERCER RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Solicitante")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.solicitante)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Fecha solicita")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.fecha_solicita)));

                //CUARTO RENGLON                

                table.AddCell(new Cell(1, 5)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //QUINTO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Descripción")));

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.nombre_trabajo)));


                //SEXTO RENGLON
                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Cantidad")));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.cantidad.ToString())));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Color de tintas")));

                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.color_tintas)));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Papel")));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.tipo_papel)));


                //SEPTIMO RENGLON                


                //OCTAVO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Con folio")));

                String ConFolio = "Si No [X]";
                if (OrdenElegida.con_folio == "SI")
                {
                    ConFolio = "Si [X] No";
                }

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(ConFolio)));

                String Folios = "";
                if (OrdenElegida.con_folio == "SI")
                {
                    Folios = "Del " + OrdenElegida.del_numero + " Al " + OrdenElegida.al_numero;
                }

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Folios)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Orden anterior")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.orden_anterior)));
                /*
                table.AddCell(new Cell(2, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.numero.ToString())));
                */

                //NOVENO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Tamaño del papel")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.tamano)));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Fecha anterior ")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.fecha_negativo)));

                /*
                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBold()                
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));
                */

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //DECIMO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Copias")));

                String Copias = "";

                if (OrdenElegida.copia_1.Length > 0)
                {
                    Copias = " Copia 1 " + OrdenElegida.copia_1;
                }

                if (OrdenElegida.copia_2.Length > 0)
                {
                    Copias = Copias + " Copia 2 " + OrdenElegida.copia_2;
                }

                if (OrdenElegida.copia_3.Length > 0)
                {
                    Copias = Copias + " Copia 3 " + OrdenElegida.copia_3;
                }

                if (OrdenElegida.copia_4.Length > 0)
                {
                    Copias = Copias + " Copia 4 " + OrdenElegida.copia_4;
                }

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Copias)));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //DUODECIMO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Acabado")));

                String Acabado = "";

                if (OrdenElegida.pegado == "SI")
                {
                    Acabado = " PEGADO ";
                }

                if (OrdenElegida.engrapado == "SI")
                {
                    Acabado = Acabado + " ENGRAPADO ";
                }

                if (OrdenElegida.perforacion == "SI")
                {
                    Acabado = Acabado + " PERFORACION ";
                }

                if (OrdenElegida.rojo == "SI")
                {
                    Acabado = Acabado + " ROJO ";
                }

                if (OrdenElegida.blanco == "SI")
                {
                    Acabado = Acabado + " BLANCO ";
                }

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Acabado + "\n" + (OrdenElegida.otros_3 ?? ""))));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //CATORCEAVO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Especificaciones")));

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.RIGHT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("NOMBRE DEL DISEÑADOR: _________________________________")));

                //QUINCEAVO RENGLON

                if (OrdenElegida.ruta != null)
                {

                    table.AddCell(new Cell(1, 2)
                        .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                        .SetFont(f)
                        .SetFontSize(fs)
                        .SetBold()
                        .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                        .Add(new Paragraph("Ruta")));

                    table.AddCell(new Cell(1, 8)
                        .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                        .SetFont(f)
                        .SetFontSize(fs)
                        .SetBold()
                        .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                        .Add(new Paragraph(OrdenElegida.ruta)));
                }


                //DIECISEISAVO RENGLON

                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                   .SetFont(f)
                   .SetFontSize(fs)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .Add(new Paragraph(OrdenElegida.especificaciones)));

                // 19 RENGLON

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Negativo nuevo [  ]")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Ya existe negativo [  ]")));

                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Tirar placas y negativos [  ]")));

                // 19

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    //.Add(new Paragraph("Tipo de máquina " + OrdenElegida.tipo_maquina)));
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 6)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));

                //////////////////////////////////////////
                ///
                table.AddCell(new Cell(8, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(20)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));

                /////////////////////////////////// SEGUNDA IMPRESION
                //PRIMER RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Orden de trabajo")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.numero.ToString())));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Recibe")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.quien_recibio)));

                table.AddCell(new Cell(1, 3).SetBackgroundColor(ColorConstants.BLACK).SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .SetFont(f).SetFontSize(16).SetBold().SetFontColor(ColorConstants.WHITE)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.RIGHT)
                    .Add(new Paragraph(EtiquetaUrgenciaPdf(OrdenElegida.prioridad)).SetMargin(0)));
                table.AddCell(new Cell(1, 5).SetFont(f).SetFontSize(16).SetBold()
                    .SetBackgroundColor(ColorConstants.BLACK).SetFontColor(ColorConstants.WHITE)
                    .Add(new Paragraph(tipoDiseno).SetMargin(0)));
                table.AddCell(new Cell(1, 5).SetFont(f).SetFontSize(16).SetBold()
                    .Add(new Paragraph("ENTREGA: " + fechaEntrega).SetMargin(0)));

                //SEGUNDO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Nombre de la empresa")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(ClienteOrden.pseudonimo)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Teléfono")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.telefono)));

                //TERCER RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Solicitante")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.solicitante)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Fecha solicita")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.fecha_solicita)));

                //CUARTO RENGLON                

                table.AddCell(new Cell(1, 5)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //QUINTO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Descripción")));

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.nombre_trabajo)));


                //SEXTO RENGLON
                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Cantidad")));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.cantidad.ToString())));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Color de tintas")));

                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.color_tintas)));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Papel")));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.tipo_papel)));


                //SEPTIMO RENGLON                


                //OCTAVO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Con folio")));

                ConFolio = "Si No [X]";
                if (OrdenElegida.con_folio == "SI")
                {
                    ConFolio = "Si [X] No";
                }

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(ConFolio)));

                Folios = "";
                if (OrdenElegida.con_folio == "SI")
                {
                    Folios = "Del " + OrdenElegida.del_numero + " Al " + OrdenElegida.al_numero;
                }

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Folios)));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Orden anterior")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.orden_anterior)));
                /*
                table.AddCell(new Cell(2, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.numero.ToString())));
                */

                //NOVENO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Tamaño del papel")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.tamano)));

                table.AddCell(new Cell(1, 1)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Fecha anterior ")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(OrdenElegida.fecha_negativo)));

                /*
                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(20)
                    .SetBold()                
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));
                */

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //DECIMO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Copias")));

                Copias = "";

                if (OrdenElegida.copia_1.Length > 0)
                {
                    Copias = " Copia 1 " + OrdenElegida.copia_1;
                }

                if (OrdenElegida.copia_2.Length > 0)
                {
                    Copias = Copias + " Copia 2 " + OrdenElegida.copia_2;
                }

                if (OrdenElegida.copia_3.Length > 0)
                {
                    Copias = Copias + " Copia 3 " + OrdenElegida.copia_3;
                }

                if (OrdenElegida.copia_4.Length > 0)
                {
                    Copias = Copias + " Copia 4 " + OrdenElegida.copia_4;
                }

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Copias)));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //DUODECIMO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Acabado")));

                Acabado = "";

                if (OrdenElegida.pegado == "SI")
                {
                    Acabado = " PEGADO ";
                }

                if (OrdenElegida.engrapado == "SI")
                {
                    Acabado = Acabado + " ENGRAPADO ";
                }

                if (OrdenElegida.perforacion == "SI")
                {
                    Acabado = Acabado + " PERFORACION ";
                }

                if (OrdenElegida.rojo == "SI")
                {
                    Acabado = Acabado + " ROJO ";
                }

                if (OrdenElegida.blanco == "SI")
                {
                    Acabado = Acabado + " BLANCO ";
                }

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(Acabado + "\n" + (OrdenElegida.otros_3 ?? ""))));

                //SEPARADOR
                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER)
                   .SetFont(f)
                   .SetFontSize(3)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .SetFontColor(new DeviceRgb(255, 255, 255))
                   .Add(new Paragraph("SEPARADOR")));
                //SEPARADOR

                //CATORCEAVO RENGLON

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                    .SetFontColor(new DeviceRgb(255, 255, 255))
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Especificaciones")));

                table.AddCell(new Cell(1, 8)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.RIGHT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("NOMBRE DEL DISEÑADOR: _________________________________")));

                //QUINCEAVO RENGLON

                if (OrdenElegida.ruta != null)
                {

                    table.AddCell(new Cell(1, 2)
                        .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                        .SetFont(f)
                        .SetFontSize(fs)
                        .SetBold()
                        .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                        .Add(new Paragraph("Ruta")));

                    table.AddCell(new Cell(1, 8)
                        .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                        .SetFont(f)
                        .SetFontSize(fs)
                        .SetBold()
                        .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                        .Add(new Paragraph(OrdenElegida.ruta)));
                }


                //DIECISEISAVO RENGLON

                table.AddCell(new Cell(1, 10)
                   .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                   .SetFont(f)
                   .SetFontSize(fs)
                   .SetBold()
                   .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                   .Add(new Paragraph(OrdenElegida.especificaciones)));

                // 19 RENGLON

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Negativo nuevo [  ]")));

                table.AddCell(new Cell(1, 3)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Ya existe negativo [  ]")));

                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("Tirar placas y negativos [  ]")));

                // 19

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    //.Add(new Paragraph("Tipo de máquina " + OrdenElegida.tipo_maquina)));
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                    .Add(new Paragraph("")));

                table.AddCell(new Cell(1, 6)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph("")));


                //////////////////////////////////////////


                /*

                ImageData imageData = ImageDataFactory.Create(ArchivosDePruebas.Logotipo());

                iText.Layout.Element.Image pdfImg = new iText.Layout.Element.Image(imageData);

                pdfImg.SetHeight(100);
                pdfImg.SetFixedPosition(480, 480);

                document.Add(pdfImg);

                pdfImg.SetFixedPosition(480, 150);

                document.Add(pdfImg);

                */

                document.Add(table);

                for (int pagina = 1; pagina <= pdf.GetNumberOfPages(); pagina++)
                    document.Add(new Paragraph("ENTORNO DE PRUEBAS").SetFont(f).SetFontSize(8).SetBold()
                        .SetFixedPosition(pagina, 425, 7, 145));
                document.Close();

                return rutaPDF;

                
            }
            if (detalleLona != null)
                return OrdenLonaPdf.Generar(OrdenElegida, ClienteOrden, NumeroOrden, tipoDiseno, fechaEntrega, detalleLona);
            throw new InvalidOperationException("La modalidad del folio no tiene plantilla.");
        }

        private void dgOrdenesAnteriores_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            
        }

        private void tbDelNumero_KeyUp(object sender, KeyEventArgs e)
        {
            if (tbCantidad.Text.Length > 0 && tbDelNumero.Text.Length > 0)
            {
                int Cantidad = int.Parse(tbCantidad.Text);
                int Del = int.Parse(tbDelNumero.Text);
                int Al = Del + Cantidad - 1;

                tbAlNumero.Text = Al.ToString();
            }
        }

        private void tbCantidad_KeyUp(object sender, KeyEventArgs e)
        {
            if (int.TryParse(tbCantidad.Text, out var cantidad) && cantidad > 0 &&
                int.TryParse(tbDelNumero.Text, out var desde))
                tbAlNumero.Text = ((long)desde + cantidad - 1).ToString();
        }

        private void cbConFolio_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (tbDelNumero != null && tbAlNumero != null)
                {
                    if (cbConFolio.SelectedIndex == 0)
                    {
                        tbDelNumero.IsEnabled = true;
                        tbAlNumero.IsEnabled = true;
                    }
                    else
                    {
                        tbDelNumero.IsEnabled = false;
                        tbAlNumero.IsEnabled = false;
                    }
                }
            }
            catch (Exception exc)
            {

            }
        }

        private void lblFolioOrden_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                lblFolioOrden.Content = dbContext.Valores.First().numero_orden;
            }
        }

        private void btnTest_Click(object sender, RoutedEventArgs e)
        {
            String NumeroOrden = "12345";
            Document document = null;

            String rutaPDF = ArchivosDePruebas.NuevoPdf("OrdenT_", NumeroOrden);

            //PdfDocument pdf = new PdfDocument(new PdfReader(@"AlvarezCotizacionL.pdf"), new PdfWriter(ArchivosDePruebas.CrearPdf(rutaPDF)));
            PdfDocument pdf = new PdfDocument(new PdfWriter(ArchivosDePruebas.CrearPdf(rutaPDF)));
            document = new Document(pdf, PageSize.LETTER);

            document.SetMargins(5, 5, 5, 5);

            float[] columnWidths = { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
            Table table = new Table(UnitValue.CreatePercentArray(columnWidths));
            PdfFont f = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            float fs = 9;

            ImageData imgLogo = ImageDataFactory.Create(ArchivosDePruebas.Logotipo());

            iText.Layout.Element.Image pdfImg = new iText.Layout.Element.Image(imgLogo);

            pdfImg.SetHeight(350);

            table.AddCell(new Cell(1, 10)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(pdfImg));

            table.AddCell(new Cell(1, 10)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                .Add(new Paragraph("")));

            table.AddCell(new Cell(1, 10)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                .Add(new Paragraph("")));

            table.AddCell(new Cell(1, 10)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                .Add(new Paragraph("")));

            table.AddCell(new Cell(1, 10)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                //.Add(new Paragraph("Ryobi [  ]    Printmaster [  ]")));
                .Add(new Paragraph("")));

            table.AddCell(new Cell(1, 10)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(pdfImg));

            //PRIMER RENGLON
            /*
            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBackgroundColor(new DeviceRgb(0, 0, 0))
                .SetFontColor(new DeviceRgb(255, 255, 255))
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("Orden de trabajo")));
            */
            document.Add(table);

            document.Close();

            ArchivosDePruebas.MostrarPdf(rutaPDF);
        }

        private void cbTipoOrden_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (EtiquetaContacto != null)
                EtiquetaContacto.Content = cbTipoOrden.SelectedIndex == 1 ? "WhatsApp" : "Teléfono";
            if (cbTipoOrden.SelectedIndex < 0)
            {

            }
            else if (cbTipoOrden.SelectedIndex == 0)
            {
                if (gTipo1 != null)
                {
                    gTipo1.Visibility = Visibility.Visible;
                    gTipo2.Visibility = Visibility.Hidden;
                }                
            }
            else if (cbTipoOrden.SelectedIndex == 1)
            {
                if (gTipo2 != null)
                {
                    gTipo1.Visibility = Visibility.Hidden;
                    gTipo2.Visibility = Visibility.Visible;
                }
            }
        }
    }
}
