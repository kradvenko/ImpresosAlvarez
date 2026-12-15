using ImpresosAlvarez.Clases;
using ImpresosAlvarez.Entity;
using Syncfusion.Windows.Controls.Input;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Deployment.Application;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public Usuarios CurrentUser;
        private TablerosAreas tablerosAreas;
        private DisenoOrdenesPendientes disenoPruebas;
        private DisenoOrdenesPendientes disenoAsignados;
        private readonly Dictionary<bool, DisenoOrdenesPendientes> ventanasPlotter = new Dictionary<bool, DisenoOrdenesPendientes>();
        private readonly DispatcherTimer vigencia=new DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
        private bool comprobandoSesion;

        public MainWindow()
        {
            InitializeComponent();
            vigencia.Tick+=async(s,e)=>await VerificarSesion();
            Closed += (s, e) =>
            {
                vigencia.Stop();
                foreach (var modulo in modulosOperativos.ToArray())
                    if (modulo.Owner == null) modulo.Close();
            };
        }

        private async Task VerificarSesion()
        {
            var sesion=CurrentUser;
            if(sesion==null || comprobandoSesion || OwnedWindows.OfType<Login>().Any())return;
            comprobandoSesion=true;
            try
            {
                if(!await Task.Run(()=>AccesosAreaDesarrollo.Vigente(sesion)) && ReferenceEquals(sesion,CurrentUser))
                    CambiarSesion(null);
            }
            catch(Exception ex) when(ex.GetBaseException() is System.Data.SqlClient.SqlException)
            {
                // Un corte de conexión no modifica la sesión. Se comprueba de nuevo en el siguiente ciclo.
            }
            finally{comprobandoSesion=false;}
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (EntornoAprobado.EsAislado)
            {
                Title = "Impresos Álvarez · ENTORNO DE PRUEBAS";
                lblVersion.Content = "ENTORNO DE PRUEBAS";
            }
            else
            {
                Actualizaciones.Actualizacion11();
                try
                {
                    string versionVar = ApplicationDeployment.CurrentDeployment.CurrentVersion.ToString();
                    lblVersion.Content = "Versión: " + versionVar;
                }
                catch (Exception)
                {
                    lblVersion.Content = "Versión: Desconocida";
                }
            }

            Login login = new Login(this) { Owner = this };
            if (login.ShowDialog() != true)
            {
                Close();
            }
        }

        internal void CambiarSesion(Usuarios usuario)
        {
            foreach (var hija in OwnedWindows.Cast<Window>().Concat(modulosOperativos).Distinct().ToArray())
                if (!(hija is Login)) hija.Close();
            if (usuario != null) usuario.tipo = Login.TipoDeSesion(usuario.tipo);
            CurrentUser = usuario;
            SetMainWindow();
            if(usuario==null)vigencia.Stop();
            else vigencia.Start();
        }

        public void SetMainWindow()
        {
            gAdministracion.Visibility = gRecepcion.Visibility = gDiseno.Visibility = gImpresion.Visibility =
                gTerminado.Visibility = gInventario.Visibility = Visibility.Hidden;
            btnRecepcion.Visibility = btnDiseno.Visibility = btnImpresion.Visibility = btnTerminado.Visibility =
                btnInventario.Visibility = btnContabilidad.Visibility = btnAdministracion.Visibility = Visibility.Hidden;
            btnTablerosGlobal.Visibility = CurrentUser == null ? Visibility.Collapsed : Visibility.Visible;
            switch (Login.TipoDeSesion(CurrentUser?.tipo))
            {
                case "ADMIN":
                    btnRecepcion.Visibility = Visibility.Visible;
                    btnDiseno.Visibility = Visibility.Visible;
                    btnImpresion.Visibility = Visibility.Visible;
                    btnTerminado.Visibility = Visibility.Visible;
                    btnInventario.Visibility = Visibility.Visible;
                    btnContabilidad.Visibility = Visibility.Visible;
                    btnAdministracion.Visibility = Visibility.Visible;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                case "RECEPCION":
                    btnRecepcion.Visibility = Visibility.Visible;
                    btnDiseno.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = Visibility.Hidden;
                    btnTerminado.Visibility = Visibility.Hidden;
                    btnInventario.Visibility = Visibility.Hidden;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Visible;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                case "DISEÑO":
                    btnRecepcion.Visibility = Visibility.Hidden;
                    btnDiseno.Visibility = Visibility.Visible;
                    btnImpresion.Visibility = Visibility.Hidden;
                    btnTerminado.Visibility = Visibility.Hidden;
                    btnInventario.Visibility = Visibility.Hidden;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Visible;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                case "INVENTARIO":
                    btnRecepcion.Visibility = Visibility.Hidden;
                    btnDiseno.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = Visibility.Hidden;
                    btnTerminado.Visibility = Visibility.Hidden;
                    btnInventario.Visibility = Visibility.Visible;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Visible;
                    break;
                case "IMPRESION":
                    btnRecepcion.Visibility = Visibility.Hidden;
                    btnDiseno.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = Visibility.Visible;
                    btnTerminado.Visibility = Visibility.Hidden;
                    btnInventario.Visibility = Visibility.Hidden;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Visible;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                case "TERMINADO":
                    btnRecepcion.Visibility = Visibility.Hidden;
                    btnDiseno.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = Visibility.Hidden;
                    btnTerminado.Visibility = Visibility.Visible;
                    btnInventario.Visibility = Visibility.Hidden;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Visible;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                case ProduccionDesarrollo.Jefe:
                    btnRecepcion.Visibility = btnInventario.Visibility = btnContabilidad.Visibility = btnAdministracion.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = btnTerminado.Visibility = Visibility.Visible;
                    gImpresion.Visibility = Visibility.Visible;
                    break;
                case "TALLER":
                    btnRecepcion.Visibility = Visibility.Hidden;
                    btnDiseno.Visibility = Visibility.Hidden;
                    btnImpresion.Visibility = Visibility.Visible;
                    btnTerminado.Visibility = Visibility.Visible;
                    btnInventario.Visibility = Visibility.Hidden;
                    btnContabilidad.Visibility = Visibility.Hidden;
                    btnAdministracion.Visibility = Visibility.Hidden;

                    gRecepcion.Visibility = Visibility.Hidden;
                    gImpresion.Visibility = Visibility.Hidden;
                    gTerminado.Visibility = Visibility.Hidden;
                    gDiseno.Visibility = Visibility.Hidden;
                    gInventario.Visibility = Visibility.Hidden;
                    break;
                default:
                    break;
            }

            if (MaterialesDesarrollo.ConsultarInventario(CurrentUser)) btnInventario.Visibility = Visibility.Visible;
            if (ProduccionDesarrollo.EsPerfilTaller(CurrentUser))
            {
                btnImpresion.Visibility = btnTerminado.Visibility = Visibility.Visible;
                if (CurrentUser.tipo != "TERMINADO") gImpresion.Visibility = Visibility.Visible;
            }

            if (!EntornoAprobado.EsAislado)
            {
                try
                {
                    string curFile = @"C:\Impresos\Facturacion\XML_4_0_Template_Cancelacion.xml";
                    if (!File.Exists(curFile))
                    {
                        var curDir = System.IO.Path.GetDirectoryName(curFile);
                        if (!string.IsNullOrEmpty(curDir)) Directory.CreateDirectory(curDir);
                        using (var client = new WebClient())
                        {
                            client.DownloadFile("http://impresosalvarez.atwebpages.com/XML_4_0_Template_Cancelacion.xml", curFile);
                        }
                    }

                    string orden2File = @"C:\Impresos\orden2File.png";
                    if (!File.Exists(orden2File))
                    {
                        var orden2Dir = System.IO.Path.GetDirectoryName(orden2File);
                        if (!string.IsNullOrEmpty(orden2Dir)) Directory.CreateDirectory(orden2Dir);
                        using (var client = new WebClient())
                        {
                            client.DownloadFile("http://impresosalvarez.atwebpages.com/orden2File.png", orden2File);
                        }
                    }

                    string logoFile = @"C:\Impresos\Logo\Logo.png";
                    var logoDir = System.IO.Path.GetDirectoryName(logoFile);
                    if (!string.IsNullOrEmpty(logoDir))
                    {
                        Directory.CreateDirectory(logoDir);
                    }
                    if (!File.Exists(logoFile))
                    {
                        using (var client = new WebClient())
                        {
                            client.DownloadFile("http://impresosalvarez.atwebpages.com/Logo/Logo.png", logoFile);
                        }
                    }
                }
                catch (Exception exc)
                {
                    MessageBox.Show(exc.Message);
                }
            }
        }

        private void btnMinimizar_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void btnCerrar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private static readonly RoutedCommand VolverAlMenu = new RoutedCommand();
        private readonly HashSet<Window> modulosOperativos = new HashSet<Window>();

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Window, MainWindow> MenusOperativos =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Window, MainWindow>();

        internal static MainWindow MenuDelModulo(Window modulo) =>
            MenusOperativos.TryGetValue(modulo, out var menu) ? menu : modulo.Owner as MainWindow;

        internal IEnumerable<T> ModulosAbiertos<T>() where T : Window => modulosOperativos.OfType<T>();

        internal void MostrarModulo(Window modulo)
        {
            MenusOperativos.Add(modulo, this);
            modulo.Owner = modulo is CobranzaPendiente ? this : null;
            if (modulo.Owner == null && modulo.WindowStartupLocation == WindowStartupLocation.CenterOwner)
                modulo.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            modulo.ShowInTaskbar = true;
            if (modulo.ResizeMode == ResizeMode.NoResize)
                modulo.ResizeMode = ResizeMode.CanMinimize;
            PrepararAtajoDeMenu(modulo);
            modulosOperativos.Add(modulo);
            modulo.Closed += (s, e) =>
            {
                modulosOperativos.Remove(modulo);
                MenusOperativos.Remove(modulo);
            };
            modulo.Show();
        }

        private void PrepararAtajoDeMenu(Window modulo)
        {
            System.Windows.Automation.AutomationProperties.SetHelpText(modulo,
                "Ctrl+M activa el menú principal. Puedes volver al módulo desde la barra de tareas.");
            modulo.CommandBindings.Add(new CommandBinding(VolverAlMenu, (s, e) => MostrarMenuPrincipal()));
            modulo.InputBindings.Add(new KeyBinding(VolverAlMenu, Key.M, ModifierKeys.Control));
        }

        private void MostrarMenuPrincipal()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private static void ActivarModulo(Window modulo)
        {
            if (modulo.WindowState == WindowState.Minimized) modulo.WindowState = WindowState.Normal;
            modulo.Activate();
        }

        private void btnNotas_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            VerCotizaciones cotizaciones = new VerCotizaciones() { Owner = this };
            MostrarModulo(cotizaciones);
        }

        private bool AbrirFiscalEnProduccion()
        {
            if (!EntornoAprobado.EsAislado) return true;

            MessageBox.Show(this, "El acceso a los formularios fiscales está bloqueado en el entorno aislado.", "ENTORNO DE PRUEBAS");
            return false;
        }

        private void btnFacturaDigital_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion || !AbrirFiscalEnProduccion()) return;
            new FacturaDigital().Show();
        }

        private void btnComplemento_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion || !AbrirFiscalEnProduccion()) return;
            new ComplementoPago().Show();
        }

        private void btnCobranzaPendiente_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN" && CurrentUser?.tipo != "RECEPCION") return;
            MostrarModulo(new CobranzaPendiente());
        }

        private void btnControlFacturas_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion || !AbrirFiscalEnProduccion()) return;
            new ControlFacturas().Show();
        }

        private void btnControlComplementos_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion || !AbrirFiscalEnProduccion()) return;
            new ControlComplementos().Show();
        }

        private void btnCalculadora_Click(object sender, RoutedEventArgs e)
        {
            Calculadora calc = new Calculadora() { Owner = this };
            MostrarModulo(calc);
        }

        private bool PuedeRecepcion => CurrentUser?.tipo == "ADMIN" || CurrentUser?.tipo == "RECEPCION";

        private void btnRecepcion_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            gDiseno.Visibility = Visibility.Hidden;
            gRecepcion.Visibility = Visibility.Visible;
            gImpresion.Visibility = Visibility.Hidden;
            gInventario.Visibility = Visibility.Hidden;
            gTerminado.Visibility = Visibility.Hidden;
            gAdministracion.Visibility = Visibility.Hidden;
        }

        private void btnExistencias_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.ConsultarInventario(CurrentUser)) return;
            Existencias existencia = new Existencias() { Owner = this, Usuario = CurrentUser };
            MostrarModulo(existencia);
        }

        private void btnMateriales_Click(object sender, RoutedEventArgs e)
        {
            string modo = (sender as Button)?.Tag as string;
            if (modo == "Entrada" ? !MaterialesDesarrollo.Entradas(CurrentUser) : !MaterialesDesarrollo.AdminInventario(CurrentUser)) return;
            string area = gImpresion.Visibility == Visibility.Visible ? "IMPRESION" : gTerminado.Visibility == Visibility.Visible ? "TERMINADO" : "INVENTARIO";
            try { MaterialesDesarrollo.Abrir(this, CurrentUser, area, null, null, modo); }
            catch (Exception ex) { MessageBox.Show(ex.GetBaseException().Message, "Materiales"); }
        }

        private void btnInventario_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.ConsultarInventario(CurrentUser)) return;
            gDiseno.Visibility = Visibility.Hidden;
            gRecepcion.Visibility = Visibility.Hidden;
            gImpresion.Visibility = Visibility.Hidden;
            gInventario.Visibility = Visibility.Visible;
            gTerminado.Visibility = Visibility.Hidden;
            gAdministracion.Visibility = Visibility.Hidden;
        }

        private void btnEntradas_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.ConsultarInventario(CurrentUser)) return;
            Entradas entrada = new Entradas() { Owner = this, Usuario = CurrentUser };
            MostrarModulo(entrada);
        }

        private void btnSalidas_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.ConsultarInventario(CurrentUser)) return;
            Salidas salida = new Salidas() { Owner = this, Usuario = CurrentUser };
            MostrarModulo(salida);
        }

        private void btnImpresion_Click(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, "IMPRESION")) return;
            gDiseno.Visibility = Visibility.Hidden;
            gRecepcion.Visibility = Visibility.Hidden;
            gImpresion.Visibility = Visibility.Visible;
            gInventario.Visibility = Visibility.Hidden;
            gTerminado.Visibility = Visibility.Hidden;
            gAdministracion.Visibility = Visibility.Hidden;
        }

        private void btnOperacionEtapa_Click(object sender, RoutedEventArgs e)
        {
            var area = (sender as Button)?.Tag as string;
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, area)) return;
            MostrarModulo(new TableroSupervision(area));
        }

        private void btnTablerosProduccion_Click(object sender, RoutedEventArgs e)
        {
            btnTablerosAreas_Click(sender, e);
        }

        private void btnTrabajosEnMili_Click(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, ProduccionDesarrollo.Mili)) return;
            MostrarModulo(new TrabajosImpresion(CurrentUser, ProduccionDesarrollo.Mili));
        }

        private void btnTrabajosEnImpresion_Click(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, "IMPRESION")) return;
            TrabajosImpresion pendientes = new TrabajosImpresion(CurrentUser) { Owner = this };
            MostrarModulo(pendientes);
        }

        private void btnDiseno_Click(object sender, RoutedEventArgs e)
        {
            if (Login.ActorDeDiseno(CurrentUser) == null) return;
            gRecepcion.Visibility = Visibility.Hidden;
            gImpresion.Visibility = Visibility.Hidden;
            gTerminado.Visibility = Visibility.Hidden;
            gInventario.Visibility = Visibility.Hidden;
            gAdministracion.Visibility = Visibility.Hidden;
            gDiseno.Visibility = Visibility.Visible;
        }

        private void btnDisenoPendientes_Click(object sender, RoutedEventArgs e) => AbrirOperacionDiseno(false);
        private void btnDisenoAsignados_Click(object sender, RoutedEventArgs e) => AbrirOperacionDiseno(true);

        private void AbrirOperacionDiseno(bool asignados)
        {
            string actor = Login.ActorDeDiseno(CurrentUser);
            if (actor == null) return;
            var existente = asignados ? disenoAsignados : disenoPruebas;
            if (existente != null) { ActivarModulo(existente); return; }
            var ventana = new DisenoOrdenesPendientes(actor, false, asignados) { Owner = this, IdUsuario = CurrentUser.id_usuario };
            if (asignados) disenoAsignados = ventana;
            else disenoPruebas = ventana;
            ventana.Closed += (origen, evento) =>
            {
                if (asignados) disenoAsignados = null;
                else disenoPruebas = null;
            };
            MostrarModulo(ventana);
        }

        private void btnPlotterPendientes_Click(object sender, RoutedEventArgs e) => AbrirOperacionPlotter(false);
        private void btnPlotterAsignados_Click(object sender, RoutedEventArgs e) => AbrirOperacionPlotter(true);

        private void AbrirOperacionPlotter(bool asignados)
        {
            string actor = Login.ActorDeDiseno(CurrentUser);
            if (actor == null) return;
            if (ventanasPlotter.TryGetValue(asignados, out var existente))
            {
                ActivarModulo(existente);
                return;
            }
            var ventana = new DisenoOrdenesPendientes(actor, false, asignados, true) { Owner = this, IdUsuario = CurrentUser.id_usuario };
            ventanasPlotter.Add(asignados, ventana);
            ventana.Closed += (origen, evento) => ventanasPlotter.Remove(asignados);
            MostrarModulo(ventana);
        }

        private void btnTablerosAreas_Click(object sender, RoutedEventArgs e)
        {
            if (!AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            if (tablerosAreas == null)
            {
                tablerosAreas = new TablerosAreas { Owner = this };
                tablerosAreas.Closed += (origen, evento) => tablerosAreas = null;
                MostrarModulo(tablerosAreas);
            }
            else ActivarModulo(tablerosAreas);
        }

        private void btnNuevaOrden_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN" && CurrentUser?.tipo != "RECEPCION") return;
            var orden = new NuevaOrden { Owner = this, UsuarioRecepcion = CurrentUser };
            MostrarModulo(orden);
        }

        private void btnReimprimirOrden_Click(object sender, RoutedEventArgs e)
        {
            ReimprimirOrden Re = new ReimprimirOrden() { Owner = this };
            MostrarModulo(Re);
        }

        private void btnTrabajosEntregados_Click(object sender, RoutedEventArgs e)
        {
            TrabajosEntregados entregados = new TrabajosEntregados() { Owner = this };
            MostrarModulo(entregados);
        }

        private void btnServiciosProductos_Click(object sender, RoutedEventArgs e)
        {
            ControlServiciosProductos servicios = new ControlServiciosProductos() { Owner = this };
            MostrarModulo(servicios);
        }

        private void btnTrabajosEnTerminado_Click(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, "TERMINADO")) return;
            TrabajosTerminado pendienste = new TrabajosTerminado() { Owner = this };
            MostrarModulo(pendienste);
        }

        private void btnTerminado_Click(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(CurrentUser, "TERMINADO")) return;
            gDiseno.Visibility = Visibility.Hidden;
            gRecepcion.Visibility = Visibility.Hidden;
            gImpresion.Visibility = Visibility.Hidden;
            gInventario.Visibility = Visibility.Hidden;
            gTerminado.Visibility = Visibility.Visible;
            gAdministracion.Visibility = Visibility.Hidden;
        }

        private void btnControlOrdenes_Click(object sender, RoutedEventArgs e)
        {
            ControlOrdenes ordenes = new ControlOrdenes() { Owner = this };
            MostrarModulo(ordenes);
        }

        private void btnSesion_Click(object sender, RoutedEventArgs e)
        {
            Login login = new Login(this) { Owner = this };
            login.ShowDialog();
        }

        private void btnUsuarios_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN") return;
        }

        private void btnControlFinanciero_Click(object sender, RoutedEventArgs e) => IngresosDesarrollo.Abrir(this, CurrentUser);

        private void btnBonosOperativos_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN" || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            MostrarModulo(new BonosOperativos(CurrentUser));
        }

        private void btnControlUsuarios_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN") return;
            if (!AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            ControlUsuarios usuarios = new ControlUsuarios(CurrentUser) { Owner = this };
            MostrarModulo(usuarios);
        }

        private void btnAdministracion_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN") return;
            gRecepcion.Visibility = Visibility.Hidden;
            gImpresion.Visibility = Visibility.Hidden;
            gTerminado.Visibility = Visibility.Hidden;
            gDiseno.Visibility = Visibility.Hidden;
            gInventario.Visibility = Visibility.Hidden;
            gAdministracion.Visibility = Visibility.Visible;
        }

        private void btnSeguimiento_Click(object sender, RoutedEventArgs e)
        {
            SeguimientoOrdenes seg = new SeguimientoOrdenes(CurrentUser) { Owner = this };
            MostrarModulo(seg);
        }

        private void btnClientes_Click(object sender, RoutedEventArgs e)
        {
            ControlClientes clientes = new ControlClientes() { Owner = this };
            MostrarModulo(clientes);
        }

        private void btnOrdenesSinFactura_Click(object sender, RoutedEventArgs e)
        {
            if (CurrentUser?.tipo != "ADMIN") return;
            OrdenesSinPago ordenes = new OrdenesSinPago() { Owner = this };
            ordenes.Show();
        }

        private void btnControlNotas_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            ControlNotas notas = new ControlNotas() { Owner = this };
            MostrarModulo(notas);
        }

        private void btnClientesSinOrdenes_Click(object sender, RoutedEventArgs e)
        {
            ClientesSinOrdenes cso = new ClientesSinOrdenes() { Owner = this };
            MostrarModulo(cso);
        }

        private void btnVentaDirecta_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            NuevaVentaDirecta ventadirecta = new NuevaVentaDirecta(this) { Owner = this };
            MostrarModulo(ventadirecta);
        }

        private void btnReporteVentasDirectas_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            ReporteVentasDirectas reporte = new ReporteVentasDirectas() { Owner = this };
            MostrarModulo(reporte);
        }

        private void btnCorteDiario_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            CorteDiario corte = new CorteDiario() { Owner = this };
            MostrarModulo(corte);
        }

        private void btnFacturasPendientesPago_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion || !AbrirFiscalEnProduccion()) return;
            new PendientesPorPagar().ShowDialog();
        }

        private void btnNotasPendientesPorPagar_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeRecepcion) return;
            NotasPendientesPorPagar pendientes = new NotasPendientesPorPagar() { Owner = this };
            MostrarModulo(pendientes);
        }
    }
}
