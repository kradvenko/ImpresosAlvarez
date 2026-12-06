using ImpresosAlvarez.Clases;
using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data.Entity;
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
    /// Lógica de interacción para SeguimientoOrdenes.xaml
    /// </summary>
    /// 
    public class FacturaNota
    {
        public String Tipo { get; set; }
        public int Id { get; set; }
        public String Numero { get; set; }
        public FacturaNota() { }
    }
    public partial class SeguimientoOrdenes : Window
    {
        List<Ordenes> ListaOrdenes;
        private readonly System.Windows.Threading.DispatcherTimer refrescoPorEntregar=
            new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
        List<Clientes> ListaClientes;
        Ordenes OrdenElegida;
        Usuarios CurrentUser;
        internal string FolioInicial { get; set; }
        List<Usuarios> UsuariosEntrega;
        List<FacturaNota> FacturasNotas;
        public SeguimientoOrdenes(Usuarios CurrentUser)
        {
            InitializeComponent();
            this.CurrentUser = CurrentUser;
            refrescoPorEntregar.Tick += (origen,args) => { ActualizarPorEntregar(); CargarHistorial(); };
            Loaded += (origen, args) =>
            {
                FlujoDisenoPruebas.OrdenesActualizadas += ActualizarHistorialAlCambiar;
                refrescoPorEntregar.Start();
            };
            Closed += (origen, args) =>
            {
                FlujoDisenoPruebas.OrdenesActualizadas -= ActualizarHistorialAlCambiar;
                refrescoPorEntregar.Stop();
            };
        }

        private void ActualizarHistorialAlCambiar(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsLoaded) return;
                ActualizarPorEntregar();
                CargarHistorial();
            }));
        }

        private void ActualizarPorEntregar()
        {
            if (!IsLoaded || !Equals(cbAreas.SelectedValue,"POR ENTREGAR") ||
                !string.IsNullOrWhiteSpace(tbNumeroOrden.Text) || tbClientes.SelectedItem != null) return;
            int? seleccion=OrdenElegida?.id_orden;
            try
            {
                using(var db=new ImpresosBDEntities())
                    ListaOrdenes=db.Ordenes.AsNoTracking().Where(o=>o.estado=="POR ENTREGAR").OrderByDescending(o=>o.id_orden).ToList();
                if(dgOrdenes.ItemsSource is ICollection<Ordenes> anterior &&
                    anterior.Select(o=>o.id_orden).SequenceEqual(ListaOrdenes.Select(o=>o.id_orden))) return;
                dgOrdenes.ItemsSource=ListaOrdenes;
                dgOrdenes.SelectedItem=ListaOrdenes.FirstOrDefault(o=>o.id_orden==seleccion);
            }
            catch(Exception){ dgOrdenes.ToolTip="No se pudo actualizar la lista Por entregar. Se conserva la consulta anterior."; }
        }

        private void CargarHistorial()
        {
            var tablas=new[]{dgDiseno,dgImpresion,dgTerminado,dgPorEntregar,dgEntrega};
            if (OrdenElegida==null)
            {
                foreach (var tabla in tablas){tabla.ItemsSource=null;tabla.ToolTip=null;}
                return;
            }
            try
            {
                var h=HistorialSeguimiento.Leer(OrdenElegida.id_orden);
                var listas=new[]{h.Diseno,h.Impresion,h.Terminado,h.PorEntregar,h.Entrega};
                for(int i=0;i<tablas.Length;i++)
                {
                    if(tablas[i].ItemsSource is List<HistorialSeguimiento.Renglon> previa &&
                        previa.Select(x=>x.Texto).SequenceEqual(listas[i].Select(x=>x.Texto))) continue;
                    tablas[i].ItemsSource=listas[i];
                    tablas[i].ToolTip=listas[i].Count==0?null:"Doble clic para consultar el historial completo de esta etapa.";
                }
                if(!string.IsNullOrWhiteSpace(h.Etapa))
                {
                    OrdenElegida.estado=h.Etapa;
                    VerificarEstadoOrden();
                }
            }
            catch(Exception)
            {
                foreach(var tabla in tablas)tabla.ToolTip="No se pudo actualizar el historial de esta etapa.";
            }
        }

        private void DetalleHistorial_Click(object sender,MouseButtonEventArgs e)
        {
            if(!(sender is DataGrid tabla) || tabla.Items.Count==0 || OrdenElegida==null) return;
            string etapa=tabla==dgDiseno?"Diseño / Plotter":tabla==dgImpresion?"Impresión":
                tabla==dgTerminado?"Terminado":tabla==dgPorEntregar?"Por entregar":"Entregado";
            var lista=new StackPanel {Margin=new Thickness(14)};
            foreach(var renglon in tabla.Items.OfType<HistorialSeguimiento.Renglon>())
                lista.Children.Add(new TextBlock{Text=renglon.Texto,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
            new Window{Owner=this,Title=etapa+" · Historial del folio #"+OrdenElegida.numero,Width=690,
                Height=390,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Content=new ScrollViewer{Content=lista,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}}.ShowDialog();
        }

        private void TipoDiseno_Click(object sender,RoutedEventArgs e)
        {
            if(OrdenElegida==null || !ClasificacionDiseno.PuedeCorregir(CurrentUser))return;
            try{ClasificacionDiseno.DialogoCorreccion(this,CurrentUser,OrdenElegida.id_orden);}
            catch(Exception ex){MessageBox.Show(this,ex.GetBaseException().Message,"Tipo de diseño");}
        }

        private void cbAreas_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgOrdenes == null || !(cbAreas.SelectedValue is string area)) return;
            using (var db = new ImpresosBDEntities())
            {
                ListaOrdenes = db.Ordenes.AsNoTracking().Where(o => o.estado == area)
                    .OrderByDescending(o => o.id_orden).ToList();
                dgOrdenes.ItemsSource = ListaOrdenes;
            }
        }

        private void dgOrdenes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            OrdenElegida = dgOrdenes.SelectedItem as Ordenes;
            if (btnTipoDiseno != null) btnTipoDiseno.IsEnabled = OrdenElegida != null && ClasificacionDiseno.PuedeCorregir(CurrentUser);
            if (OrdenElegida == null)
            {
                FichaLona.Visibility=Visibility.Collapsed;
                FichaNormal.Visibility=Visibility.Visible;
                CargarHistorial();
                return;
            }

            {
                String Cliente;

                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    Cliente = dbContext.Clientes.Where(C => C.id_cliente == OrdenElegida.id_cliente).First().nombre;
                }

                MostrarFichaLona(OrdenElegida,Cliente);
                tbNombreCliente.Text = Cliente;
                tbTrabajo.Text = OrdenElegida.nombre_trabajo;
                tbFechaSolicito.Text = OrdenElegida.fecha_solicita;
                tbHoraSolicito.Text = OrdenElegida.hora_solicita;
                tbRecibio.Text = OrdenElegida.quien_recibio;
                tbCantidad.Text = OrdenElegida.cantidad.ToString();
                tbTintas.Text = OrdenElegida.color_tintas;
                tbPapel.Text = OrdenElegida.tipo_papel;
                cbTamanio.Text = OrdenElegida.tamano;
                if (OrdenElegida.con_folio == "SI")
                {
                    cbConFolio.IsChecked = true;
                } else
                {
                    cbConFolio.IsChecked = false;
                }
                tbDel.Text = OrdenElegida.del_numero;
                tbAl.Text = OrdenElegida.al_numero;
                tbTotal.Text = OrdenElegida.total.ToString();
                tbAnticipo.Text = OrdenElegida.anticipo.ToString();
                tbCostoAnterior.Text = OrdenElegida.costo_anterior.ToString();
                tbOtros1.Text = OrdenElegida.otros_1;
                tbOtros2.Text = OrdenElegida.otros_2;
                tbOtros3.Text = OrdenElegida.otros_3;
                tbOtros4.Text = OrdenElegida.otros_4;
                tbTelefono.Text = OrdenElegida.telefono;
                cbCopias1.Text = OrdenElegida.copia_1;
                cbCopias2.Text = OrdenElegida.copia_2;
                cbCopias3.Text = OrdenElegida.copia_3;
                cbCopias4.Text = OrdenElegida.copia_4;
                if (OrdenElegida.pegado == "SI")
                {
                    cbPegado.IsChecked = true;
                }
                else
                {
                    cbPegado.IsChecked = false;
                }
                if (OrdenElegida.engrapado == "SI")
                {
                    cbEngrapado.IsChecked = true;
                }
                else
                {
                    cbEngrapado.IsChecked = false;
                }
                if (OrdenElegida.perforacion == "SI")
                {
                    cbPerforacion.IsChecked = true;
                }
                else
                {
                    cbPerforacion.IsChecked = false;
                }
                if (OrdenElegida.rojo == "SI")
                {
                    cbRojo.IsChecked = true;
                }
                else
                {
                    cbRojo.IsChecked = false;
                }
                if (OrdenElegida.blanco == "SI")
                {
                    cbBlanco.IsChecked = true;
                }
                else
                {
                    cbBlanco.IsChecked = false;
                }
                tbNotas.Text = OrdenElegida.especificaciones;

                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    CargarHistorial();

                    try
                    {
                        FacturasNotas = new List<FacturaNota>();
                        NotaOrden no = dbContext.NotaOrden.Where(N => N.id_orden == OrdenElegida.id_orden).FirstOrDefault();
                        if (no != null)
                        {
                            Notas n = dbContext.Notas.Where(N => N.id_nota == no.id_nota).FirstOrDefault();
                            FacturaNota fn = new FacturaNota();
                            fn.Tipo = "NOTA";
                            fn.Id = n.id_nota;
                            fn.Numero = n.numero;
                            FacturasNotas.Add(fn);
                        }

                        FacturaOrden fo = dbContext.FacturaOrden.Where(N => N.id_orden == OrdenElegida.id_orden).FirstOrDefault();
                        if (fo != null)
                        {
                            Facturas f = dbContext.Facturas.Where(N => N.id_factura == fo.id_factura).FirstOrDefault();
                            FacturaNota fn = new FacturaNota();
                            fn.Tipo = "FACTURA";
                            fn.Id = f.id_factura;
                            fn.Numero = f.numero;
                            FacturasNotas.Add(fn);
                        }

                        dgFacturasNotas.ItemsSource = null;
                        dgFacturasNotas.ItemsSource = FacturasNotas;
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("ERROR TIPO 2: " + ex.Message);
                    }
                }
            }            
        }

        private void MostrarFichaLona(Ordenes orden,string cliente)
        {
            bool lona=FlujoDisenoPruebas.EsLona(orden);
            FichaNormal.Visibility=lona?Visibility.Collapsed:Visibility.Visible;
            FichaLona.Visibility=lona?Visibility.Visible:Visibility.Collapsed;
            if(!lona)return;
            DatosLona.Children.Clear();
            void Bloque(string nombre,string valor)
            {
                DatosLona.Children.Add(new TextBlock{Text=nombre,FontWeight=FontWeights.Bold,
                    Foreground=System.Windows.Media.Brushes.MidnightBlue,Margin=new Thickness(0,7,0,2)});
                DatosLona.Children.Add(new TextBlock{Text=valor??"",TextWrapping=TextWrapping.Wrap,FontSize=15});
            }
            string Lista(params string[] valores)=>string.Join(" · ",valores.Where(x=>!string.IsNullOrWhiteSpace(x)));
            string Si(string marca,string texto)=>string.Equals(marca?.Trim(),"SI",StringComparison.OrdinalIgnoreCase)?texto:null;
            Bloque("LONA/VINIL · #"+orden.numero,orden.nombre_trabajo);
            Bloque("Cliente y datos de recepción",Lista(cliente,orden.fecha_solicita,orden.hora_solicita,orden.quien_recibio));
            Bloque("Cantidad / medio de recepción / correo de la orden",
                Lista(orden.cantidad?.ToString(),orden.envio_a,FlujoDisenoPruebas.CorreoDeOrden(orden.id_orden)));
            Bloque("Lona · medida, material e impresión",Lista(orden.lona_medida,Si(orden.lona_normal,"Normal"),
                Si(orden.lona_traslucida,"Traslúcida"),Si(orden.lona_impresion_uv,"UV"),Si(orden.lona_impresion_ecosolvente,"Ecosolvente")));
            Bloque("Acabados de lona",Lista(Si(orden.lona_acabado_byo,"B Y O"),Si(orden.lona_acabado_bastilla,"Bastilla"),
                Si(orden.lona_acabado_sobrante,"Con sobrante"),Si(orden.lona_acabado_bolsa,"Con bolsa"),
                orden.lona_acabado_otro,orden.lona_acabado_observaciones));
            Bloque("Vinil · medida, tipo e impresión",Lista(orden.vinil_medida,Si(orden.vinil_tipo_brillante,"Brillante"),Si(orden.vinil_tipo_mate,"Mate"),
                Si(orden.vinil_impresion_uv,"UV"),Si(orden.vinil_impresion_ecosolvente,"Ecosolvente"),Si(orden.vinil_econo,"Econo"),
                Si(orden.vinil_ecogris,"Eco gris"),Si(orden.vinil_alta,"Alta adherencia"),Si(orden.vinil_micro,"Microperforado"),
                Si(orden.vinil_trans,"Trans"),Si(orden.vinil_est_blanco,"Est. blanco"),Si(orden.vinil_est_trans,"Est. trans"),
                Si(orden.vinil_reflejante,"Reflejante"),orden.vinil_observaciones));
            Bloque("Otro material",orden.otro_material);
            Bloque("Especificaciones",orden.especificaciones);
            FichaLona.ScrollToTop();
        }

        private void tbNumeroOrden_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                double NumeroOrden;

                if (double.TryParse(tbNumeroOrden.Text, out NumeroOrden))
                {
                    NumeroOrden = double.Parse(tbNumeroOrden.Text);

                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    {
                        ListaOrdenes = dbContext.Ordenes.Where(A => A.numero == NumeroOrden).OrderByDescending(A => A.id_orden).ToList();
                        dgOrdenes.ItemsSource = null;
                        dgOrdenes.ItemsSource = ListaOrdenes;
                    }
                }
            }
        }

        private void tbClientes_SelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (tbClientes.SelectedItem != null)
            {
                Clientes ClienteElegido = (Clientes)tbClientes.SelectedItem;
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    ListaOrdenes = dbContext.Ordenes.Where(A => A.id_cliente == ClienteElegido.id_cliente).OrderByDescending(A => A.id_orden).ToList();
                    dgOrdenes.ItemsSource = null;
                    dgOrdenes.ItemsSource = ListaOrdenes;
                }
            }
        }

        private static readonly string[] NombresEntrega={"VICTOR","VICTOR JR","DON LUIS","JOSE LUIS","AIDE","JASSIEL","LIDIA"};

        private static bool CoincideNombreEntrega(string registrado,string autorizado)
        {
            string limpio=string.Join(" ",(registrado??"").Replace(".","").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries));
            return FlujoDisenoPruebas.Cultura.CompareInfo.Compare(limpio,autorizado,
                System.Globalization.CompareOptions.IgnoreCase|System.Globalization.CompareOptions.IgnoreNonSpace)==0;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                ListaClientes = dbContext.Clientes.ToList();
                tbClientes.AutoCompleteSource = ListaClientes;

                var activos=dbContext.Usuarios.AsNoTracking().Where(u=>u.estado=="ACTIVO").OrderBy(u=>u.id_usuario).ToList();
                UsuariosEntrega=NombresEntrega.Select(n=>activos.FirstOrDefault(u=>CoincideNombreEntrega(u.nombre,n)))
                    .Where(u=>u!=null).ToList();
                cbPersonaEntrega.ItemsSource = UsuariosEntrega;
                cbPersonaEntrega.DisplayMemberPath = "nombre";
                cbPersonaEntrega.SelectedValuePath = "id_usuario";
                cbPersonaEntrega.SelectedIndex = -1;
            }

            FacturasNotas = new List<FacturaNota>();
            if (cbAreas.SelectedIndex < 0) cbAreas.SelectedIndex = 0;
            if(double.TryParse(FolioInicial,out double folio))
            {
                using(var db=new ImpresosBDEntities())
                    ListaOrdenes=db.Ordenes.AsNoTracking().Where(o=>o.numero==folio).ToList();
                dgOrdenes.ItemsSource=ListaOrdenes;
                tbNumeroOrden.Text=FolioInicial;
                if(dgOrdenes.Items.Count==1)dgOrdenes.SelectedIndex=0;
            }
        }

        private string EnviarOrdenDePruebas()
        {
            if (OrdenElegida == null || (CurrentUser?.tipo != "ADMIN" && CurrentUser?.tipo != "RECEPCION"))
                return null;

            var entrada = FlujoDisenoPruebas.CargarRecepcion().SingleOrDefault(o => o.Id == OrdenElegida.id_orden);
            if (entrada == null || !FlujoDisenoPruebas.Cambiar(entrada, FlujoDisenoPruebas.Recepcion, "Enviar", null, null, CurrentUser.id_usuario))
                return null;

            OrdenElegida.estado = "DISEÑO";
            OrdenElegida.inicio_diseno = DateTime.Today.ToString("yyyy-MM-dd");
            FlujoDisenoPruebas.NotificarCambio();
            return entrada.Area == "Diseño" ? "Diseño gráfico" : entrada.Area;
        }

        private void btnEnviarDiseno_Click(object sender, RoutedEventArgs e)
        {
            if (OrdenElegida == null || (CurrentUser?.tipo!="RECEPCION" && CurrentUser?.tipo!="ADMIN") || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            if (OrdenElegida.estado == "CANCELADA") return;
            if (OrdenElegida.estado == "IMPRESION")
            {
                MessageBox.Show("Desde Impresión solo corresponde Terminado o Recepción — Por entregar.","Seguimiento de Órdenes");
                return;
            }

            try
            {
                if(!EntornoAprobado.Desarrollo && OrdenElegida.estado=="RECEPCION")
                    FlujoDisenoPruebas.IncorporarRecepcion(OrdenElegida.id_orden);
                if (FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))
                {
                    if (CurrentUser?.tipo != "ADMIN" && CurrentUser?.tipo != "RECEPCION") return;
                    string destino = EnviarOrdenDePruebas();
                    if (destino == null)
                    {
                        MessageBox.Show("El folio ya salió de Recepción. Actualiza el seguimiento.", "Seguimiento de Órdenes"+EntornoAprobado.EtiquetaPruebas);
                        return;
                    }
                    VerificarEstadoOrden();
                    CargarHistorial();
                    MessageBox.Show("Folio enviado a " + destino + ".",
                        "Seguimiento de Órdenes"+EntornoAprobado.EtiquetaPruebas);
                    return;
                }
            }
            catch (Exception)
            {
                MessageBox.Show("No se pudo verificar el envío en la base de datos.", "Seguimiento de Órdenes"+EntornoAprobado.EtiquetaPruebas);
                return;
            }


            if (OrdenElegida.estado == "DISEÑO")
            {
                return;
            }
            else
            {
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    Ordenes Orden = dbContext.Ordenes.Where(O => O.id_orden == OrdenElegida.id_orden).FirstOrDefault();

                    Orden.estado = "DISEÑO";
                    Orden.inicio_diseno = DateTime.Now.Date.ToShortDateString();
                    /*
                    Disenos diseno =  new Disenos();

                    diseno.id_orden = OrdenElegida.id_orden;
                    diseno.id_usuario = CurrentUser.id_usuario;
                    diseno.fecha_inicio = DateTime.Now.Date.ToShortDateString();
                    diseno.hora_inicio = DateTime.Now.Date.ToShortTimeString();

                    dbContext.Disenos.Add(diseno);
                    */
                    dbContext.SaveChanges();

                    FlujoDisenoPruebas.NotificarCambio();
                    OrdenElegida.estado = "DISEÑO";
                    OrdenElegida.inicio_diseno = DateTime.Now.Date.ToShortDateString();

                    VerificarEstadoOrden();

                    CargarHistorial();
                }
            }
        }

        private bool TransferirOrdenDePruebas(string destino, string rutaNueva = null, bool confirmaCliente = false)
        {
            if (!FlujoDisenoPruebas.Transferir(OrdenElegida, CurrentUser, destino, rutaNueva, confirmaCliente)) return false;
            FlujoDisenoPruebas.NotificarCambio();
            return true;
        }

        internal string AbrirTransferenciaDiseno(Window padre, int id, string pedido = null)
        {
            using (var db = new ImpresosBDEntities())
                OrdenElegida = db.Ordenes.AsNoTracking().SingleOrDefault(o => o.id_orden == id);
            var orden = OrdenElegida;
            var fila = FlujoDisenoPruebas.ConsultarDiseno(id);
            if (orden == null || orden.estado != "DISEÑO")
                throw new InvalidOperationException("El folio ya salió de Diseño. Actualiza la lista para consultar su destino.");
            if (fila?.Operativa == true && (string.IsNullOrWhiteSpace(fila.Responsable) ||
                (fila.Estado != "Asignada" && fila.Estado != "En proceso" && fila.Estado != "Terminada")))
                throw new InvalidOperationException("Asigna el folio a un diseñador antes de enviarlo.");
            if (!ProduccionDesarrollo.PuedeTransferir(CurrentUser, orden.estado) ||
                (fila?.Operativa == true && CurrentUser.tipo == "DISEÑO" && Login.ActorDeDiseno(CurrentUser) != fila.Responsable) || !AccesosAreaDesarrollo.Vigente(CurrentUser))
                throw new InvalidOperationException("Puede enviar el diseñador responsable, Jefatura, Recepción o Administración.");

            return DialogoSiguienteProceso(padre, orden, "Folio #" + orden.numero + " · " + (fila?.Area ?? "Diseño") + " · " + orden.nombre_trabajo, pedido, requiereAutorizacion:
                !string.Equals(orden.autorizado?.Trim(), "SI", StringComparison.OrdinalIgnoreCase) &&
                (fila?.EsperaAutorizacion == true || !string.IsNullOrWhiteSpace(orden.fecha_muestra) ||
                 (!string.IsNullOrWhiteSpace(orden.muestra) && !string.Equals(orden.muestra.Trim(), "NO", StringComparison.OrdinalIgnoreCase))));
        }

        internal string AbrirTransferenciaImpresion(Window padre, int id, string pedido = null, string etapa = "IMPRESION")
        {
            using (var db = new ImpresosBDEntities())
                OrdenElegida = db.Ordenes.AsNoTracking().SingleOrDefault(o => o.id_orden == id);
            var orden = OrdenElegida;
            if (orden?.estado != etapa || (etapa != "IMPRESION" && etapa != "MILI"))
                throw new InvalidOperationException("El folio cambió de etapa. Actualiza la lista.");
            if (!ProduccionDesarrollo.PuedeTransferir(CurrentUser, etapa) || !AccesosAreaDesarrollo.Vigente(CurrentUser))
                throw new InvalidOperationException("El perfil no está autorizado para transferir desde Impresión.");
            var fila = ProduccionDesarrollo.Consultar(etapa).SingleOrDefault(f => f.Id == id);
            if (fila?.Version == null)
            {
                if (etapa == "MILI") throw new InvalidOperationException("El folio no tiene una etapa de Mili registrada.");
                using (var db = new ImpresosBDEntities())
                {
                    var registro=db.Impresion.AsNoTracking().Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_impresion).FirstOrDefault();
                    if (registro==null || string.IsNullOrWhiteSpace(registro.fecha_fin))
                        throw new InvalidOperationException("Finaliza el trabajo histórico de Impresión antes de enviarlo.");
                    if (CurrentUser.tipo=="IMPRESION" && registro.id_usuario!=CurrentUser.id_usuario)
                        throw new InvalidOperationException("Solicita al responsable del trabajo o a Jefatura que confirme el envío.");
                }
                return DialogoSiguienteProceso(padre,orden,"Folio #"+orden.numero+" · Impresión · Histórica",pedido);
            }
            if (!fila.Fin.HasValue)
                throw new InvalidOperationException("Finaliza el trabajo en esta etapa antes de transferirlo.");
            if ((CurrentUser.tipo == "IMPRESION" || etapa == "MILI" && CurrentUser.tipo == "TALLER") && fila.ResponsableId != CurrentUser.id_usuario)
                throw new InvalidOperationException("Puede enviar el trabajo el responsable que lo terminó o la jefatura.");
            return DialogoSiguienteProceso(padre, orden, "Folio #" + fila.Folio + " · " + NombreDestino(etapa) + " · " + fila.Trabajo, pedido);
        }

        internal string AbrirTransferenciaTerminado(Window padre,int id)
        {
            using(var db=new ImpresosBDEntities())
                OrdenElegida=db.Ordenes.AsNoTracking().SingleOrDefault(o=>o.id_orden==id);
            if(OrdenElegida?.estado!="TERMINADO")
                throw new InvalidOperationException("El folio ya salió de Terminado.");
            if(!ProduccionDesarrollo.PuedeTransferir(CurrentUser,"TERMINADO") || !AccesosAreaDesarrollo.Vigente(CurrentUser))
                throw new InvalidOperationException("El perfil no puede enviar desde Terminado.");
            return DialogoSiguienteProceso(padre,OrdenElegida,"Folio #"+OrdenElegida.numero+" · Terminado",null);
        }

        private string DialogoSiguienteProceso(Window padre,Ordenes orden,string encabezado,string pedido,bool requiereAutorizacion=false,bool redirigirOriginal=false)
        {
            string registrado=FlujoDisenoPruebas.ConsultarPlan(orden);
            bool elegir=orden.estado=="IMPRESION" || orden.estado=="MILI" || orden.estado=="DISEÑO" && FlujoDisenoPruebas.EsLona(orden);
            string obligatorio=elegir?null:
                redirigirOriginal || orden.estado=="RECEPCION" && pedido!=null?pedido:FlujoDisenoPruebas.SiguienteProceso(orden,registrado);
            string[] permitidos=redirigirOriginal && !(orden.estado=="DISEÑO"&&FlujoDisenoPruebas.EsLona(orden))
                ?FlujoDisenoPruebas.DestinosPermitidos("RECEPCION"):FlujoDisenoPruebas.DestinosPermitidos(orden);
            if(pedido!=null && (!permitidos.Contains(pedido) || (obligatorio!=null && obligatorio!=pedido)))
                throw new InvalidOperationException(obligatorio!=null
                    ?"El siguiente proceso registrado es "+NombreDestino(obligatorio)+"."
                    :"El área no permite ese destino.");

            var cuadro=new Window{Owner=padre,Title="Seguimiento de Órdenes · Enviar al siguiente proceso",
                Width=570,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new StackPanel{Margin=new Thickness(18)};
            cuadro.Content=panel;
            panel.Children.Add(new TextBlock{Text=encabezado,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
            string archivo=FlujoDisenoPruebas.AvisoRutaArchivos(orden.ruta);
            if(archivo!=null)panel.Children.Add(new TextBlock{Text=archivo,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,6)});

            var opciones=new List<KeyValuePair<string,string>>();
            if(obligatorio==null && permitidos.Contains("IMPRESION") && (pedido==null || pedido=="IMPRESION"))
            {
                opciones.Add(new KeyValuePair<string,string>("Taller → Terminado → Recepción","IMPRESION > TERMINADO > POR ENTREGAR"));
                opciones.Add(new KeyValuePair<string,string>("Taller → Recepción (sin acabados)","IMPRESION > POR ENTREGAR"));
            }
            if (obligatorio == null && permitidos.Contains("MILI") && (pedido == null || pedido == "MILI"))
                opciones.Add(new KeyValuePair<string,string>("Mili","MILI"));
            if(obligatorio==null && permitidos.Contains("TERMINADO") && (pedido==null || pedido=="TERMINADO"))
                opciones.Add(new KeyValuePair<string,string>("Terminado → Recepción","TERMINADO > POR ENTREGAR"));
            if(obligatorio==null && permitidos.Contains("POR ENTREGAR") && (pedido==null || pedido=="POR ENTREGAR"))
                opciones.Add(new KeyValuePair<string,string>("Recepción — Por entregar","POR ENTREGAR"));
            var rutas=new ComboBox{Name="RutaSiguiente",ItemsSource=opciones,DisplayMemberPath="Key",Margin=new Thickness(0,4,0,6)};
            if(obligatorio==null)
            {
                panel.Children.Add(new TextBlock{Text="Selecciona los procesos que requiere la orden."});
                panel.Children.Add(rutas);
                if(opciones.Count==1)rutas.SelectedIndex=0;
                else if(elegir && registrado!=null)
                {
                    string anterior=FlujoDisenoPruebas.SiguienteProceso(orden,registrado);
                    rutas.SelectedIndex=opciones.FindIndex(o=>FlujoDisenoPruebas.SiguienteProceso(orden,o.Value)==anterior);
                }
            }
            var cliente=new CheckBox{Name="AutorizacionCliente",Content="El cliente autorizó la muestra o el diseño",Margin=new Thickness(0,6,0,6)};
            if(requiereAutorizacion)panel.Children.Add(cliente);
            var aviso=new TextBlock{Name="EstadoEnvio",TextWrapping=TextWrapping.Wrap};
            var boton=new Button{Name="ConfirmarEnvio",Content="Confirmar envío",Margin=new Thickness(0,12,0,0),IsDefault=true};
            panel.Children.Add(aviso);
            panel.Children.Add(boton);
            string resultado=null;
            Func<string> seleccionado=()=>rutas.SelectedItem is KeyValuePair<string,string> item?item.Value:null;
            Action actualizar=()=>
            {
                string siguiente=obligatorio??FlujoDisenoPruebas.SiguienteProceso(orden,seleccionado());
                boton.IsEnabled=siguiente!=null && (!requiereAutorizacion || cliente.IsChecked==true);
                aviso.Text=siguiente==null?"Selecciona los procesos.":"Siguiente proceso autorizado: "+NombreDestino(siguiente)+".";
            };
            rutas.SelectionChanged+=(s,e)=>actualizar();
            cliente.Checked+=(s,e)=>actualizar();
            cliente.Unchecked+=(s,e)=>actualizar();
            actualizar();
            boton.Click+=(s,e)=>
            {
                string plan=seleccionado();
                string destino=obligatorio??FlujoDisenoPruebas.SiguienteProceso(orden,plan);
                if(destino==null)return;
                try
                {
                    bool enviado=redirigirOriginal?FlujoDisenoPruebas.TransferirRecepcion(orden,CurrentUser,destino):
                        TransferirOrdenDePruebas(destino,plan,requiereAutorizacion&&cliente.IsChecked==true);
                    if(!enviado)
                    {aviso.Text="Revisa el cierre, el responsable o el estado actual del folio.";return;}
                    if(redirigirOriginal)FlujoDisenoPruebas.NotificarCambio();
                    resultado=NombreDestino(destino);
                    cuadro.DialogResult=true;
                }
                catch(Exception ex){aviso.Text=ex.GetBaseException().Message;}
            };
            cuadro.ShowDialog();
            return resultado;
        }

        private static string NombreDestino(string destino) =>
            destino=="IMPRESION"?"Taller":destino=="MILI"?"Mili":destino=="TERMINADO"?"Terminado":"Recepción — Por entregar";

        private void AtenderTransferencia(string destino)
        {
            if(OrdenElegida==null){MessageBox.Show("Selecciona un folio.","Seguimiento de Órdenes");return;}
            try
            {
                int id=OrdenElegida.id_orden;
                using(var db=new ImpresosBDEntities())
                    OrdenElegida=db.Ordenes.AsNoTracking().SingleOrDefault(o=>o.id_orden==id);
                if(OrdenElegida==null)return;
                string origen=OrdenElegida.estado;
                if(origen==destino){MessageBox.Show("El folio ya se encuentra en "+NombreDestino(destino)+".","Seguimiento de Órdenes");return;}
                if(origen!="IMPRESION" && origen!="MILI" && (CurrentUser?.tipo=="RECEPCION" || CurrentUser?.tipo=="ADMIN") &&
                    !FlujoDisenoPruebas.TieneFlujo(id))
                {
                    DialogoSiguienteProceso(this,OrdenElegida,"Folio #"+OrdenElegida.numero+" · Seguimiento",destino,redirigirOriginal:true);
                    CargarHistorial();
                    return;
                }
                if(!FlujoDisenoPruebas.DestinosPermitidos(OrdenElegida).Contains(destino))
                    throw new InvalidOperationException("El área "+origen+" no permite ese destino.");
                if(origen=="DISEÑO")AbrirTransferenciaDiseno(this,id,destino);
                else if(origen=="IMPRESION"||origen=="MILI")AbrirTransferenciaImpresion(this,id,destino,origen);
                else if(origen=="TERMINADO")AbrirTransferenciaTerminado(this,id);
                else
                    DialogoSiguienteProceso(this,OrdenElegida,"Folio #"+OrdenElegida.numero+" · Recepción",destino);
                CargarHistorial();
            }
            catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Seguimiento de Órdenes");}
        }

        private void btnEnviarImpresion_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("IMPRESION");
        private void btnEnviarTerminado_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("TERMINADO");
        private void btnEnviarPorEntregar_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("POR ENTREGAR");

        private void btnEnviarEntrega_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo!="RECEPCION" || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            if (OrdenElegida == null || (OrdenElegida.estado == "ENTREGADO" || OrdenElegida.estado == "CANCELADA"))
            {
                return;
            }
            if (OrdenElegida.estado != "POR ENTREGAR" && FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))
            {
                MessageBox.Show("Primero transfiere el folio a Por entregar en Seguimiento de Órdenes.", "Seguimiento de Órdenes"+EntornoAprobado.EtiquetaPruebas);
                return;
            }
            else
            {
                gEntrega.Visibility = Visibility.Visible;
            }
        }

        private void VerificarEstadoOrden()
        {
            if (OrdenElegida.estado == "DISEÑO")
            {
                imgDiseno.Visibility = Visibility.Visible;
                imgImpresion.Visibility = Visibility.Hidden;
                imgTerminado.Visibility = Visibility.Hidden;
                imgPorEntregar.Visibility = Visibility.Hidden;
                imgEntrega.Visibility = Visibility.Hidden;
            }
            else if (OrdenElegida.estado == "IMPRESION")
            {
                imgDiseno.Visibility = Visibility.Hidden;
                imgImpresion.Visibility = Visibility.Visible;
                imgTerminado.Visibility = Visibility.Hidden;
                imgPorEntregar.Visibility = Visibility.Hidden;
                imgEntrega.Visibility = Visibility.Hidden;
            }
            else if (OrdenElegida.estado == "TERMINADO")
            {
                imgDiseno.Visibility = Visibility.Hidden;
                imgImpresion.Visibility = Visibility.Hidden;
                imgTerminado.Visibility = Visibility.Visible;
                imgPorEntregar.Visibility = Visibility.Hidden;
                imgEntrega.Visibility = Visibility.Hidden;
            }
            else if (OrdenElegida.estado == "POR ENTREGAR")
            {
                imgDiseno.Visibility = Visibility.Hidden;
                imgImpresion.Visibility = Visibility.Hidden;
                imgTerminado.Visibility = Visibility.Hidden;
                imgPorEntregar.Visibility = Visibility.Visible;
                imgEntrega.Visibility = Visibility.Hidden;
            }
            else if ((OrdenElegida.estado == "ENTREGADO" || OrdenElegida.estado == "CANCELADA"))
            {
                imgDiseno.Visibility = Visibility.Hidden;
                imgImpresion.Visibility = Visibility.Hidden;
                imgTerminado.Visibility = Visibility.Hidden;
                imgPorEntregar.Visibility = Visibility.Hidden;
                imgEntrega.Visibility = Visibility.Visible;
            }
        }

        private void btnCancelarEntregar_Click(object sender, RoutedEventArgs e)
        {
            gEntrega.Visibility = Visibility.Hidden;
        }

        private void btnEntregar_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo!="RECEPCION" || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            if (OrdenElegida == null || (OrdenElegida.estado == "ENTREGADO" || OrdenElegida.estado == "CANCELADA") ||
                (OrdenElegida.estado != "POR ENTREGAR" && FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))) return;
            if(!(cbPersonaEntrega.SelectedItem is Usuarios responsable))
            {
                MessageBox.Show(this,"Selecciona un colaborador autorizado.","Entrega");
                return;
            }
            using(var db=new ImpresosBDEntities())
            {
                string registrado=db.Usuarios.Where(u=>u.id_usuario==responsable.id_usuario && u.estado=="ACTIVO")
                    .Select(u=>u.nombre).SingleOrDefault();
                if(!NombresEntrega.Any(n=>CoincideNombreEntrega(registrado,n)))
                {
                    MessageBox.Show(this,"El colaborador ya no está autorizado para entregar.","Entrega");
                    return;
                }
            }
            if (FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))
            {
                try
                {
                    using (var db = new ImpresosBDEntities())
                    using (var tx = db.Database.BeginTransaction())
                    {
                        int id = OrdenElegida.id_orden;
                        var hora = DateTime.Now;
                        int filas = db.Database.ExecuteSqlCommand(
                            "UPDATE dbo.Ordenes SET estado=N'ENTREGADO',fecha_entregado=@fecha WHERE id_orden=@id AND estado=N'POR ENTREGAR';",
                            new System.Data.SqlClient.SqlParameter("@id",id),
                            new System.Data.SqlClient.SqlParameter("@fecha",hora.ToShortDateString()));
                        if (filas != 1)
                        {
                            MessageBox.Show("El folio ya fue entregado o cambió de etapa.", "Seguimiento de Órdenes");
                            return;
                        }
                        db.Entrega.Add(new Entrega { id_orden=id,id_usuario=responsable.id_usuario,fecha=hora.ToShortDateString(),
                            hora=hora.ToString("HH:mm:ss"),descripcion=EntornoAprobado.Desarrollo?"ENTORNO DE PRUEBAS":"SEGUIMIENTO" });
                        db.SaveChanges();
                        db.Database.ExecuteSqlCommand(@"INSERT dbo.MovimientosDisenoPruebas(id_orden,momento_utc,actor,accion,anterior,nuevo,id_usuario)
VALUES(@id,SYSUTCDATETIME(),N'Recepción de prueba',N'Entregar',N'POR ENTREGAR',N'ENTREGADO',@usuario);",
                            new System.Data.SqlClient.SqlParameter("@id",id),new System.Data.SqlClient.SqlParameter("@usuario",CurrentUser.id_usuario));
                        tx.Commit();
                        OrdenElegida.estado="ENTREGADO";
                        OrdenElegida.fecha_entregado=hora.ToShortDateString();

                    }
                    gEntrega.Visibility=Visibility.Hidden;
                    CargarHistorial();
                    FlujoDisenoPruebas.NotificarCambio();
                }
                catch(Exception ex) { MessageBox.Show(ex.GetBaseException().Message,"Seguimiento de Órdenes"); }
                return;
            }
            if (cbPersonaEntrega.SelectedIndex >= 0)
            {
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    Ordenes Orden = dbContext.Ordenes.Where(O => O.id_orden == OrdenElegida.id_orden).FirstOrDefault();

                    Orden.estado = "ENTREGADO";
                    Orden.fecha_entregado = DateTime.Now.Date.ToShortDateString();

                    Usuarios uEntrega = (Usuarios)cbPersonaEntrega.SelectedItem;

                    Entrega entrega = new Entrega();

                    entrega.id_orden = OrdenElegida.id_orden;
                    entrega.id_usuario = uEntrega.id_usuario;
                    entrega.fecha = DateTime.Now.Date.ToShortDateString();
                    entrega.hora = DateTime.Now.ToString("HH:mm:ss");
                    entrega.descripcion = "NUEVO SISTEMA";

                    dbContext.Entrega.Add(entrega);

                    dbContext.SaveChanges();

                    FlujoDisenoPruebas.NotificarCambio();
                    OrdenElegida.estado = "ENTREGADO";
                    OrdenElegida.fecha_entregado = DateTime.Now.Date.ToShortDateString();

                    VerificarEstadoOrden();

                    CargarHistorial();

                    gEntrega.Visibility = Visibility.Hidden;
                }
            }
        }
    }
}
