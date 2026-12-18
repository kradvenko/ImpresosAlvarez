using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using OrdenTablero = ImpresosAlvarez.FlujoDisenoPruebas.OrdenTablero;

namespace ImpresosAlvarez
{
    public partial class DisenoOrdenesPendientes : Window
    {
        private readonly DispatcherTimer reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly DispatcherTimer consulta = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        private readonly DispatcherTimer rotacionTv = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        private int paginaTv, paginasTv = 1;
        private List<OrdenTablero> datos = new List<OrdenTablero>();
        private OrdenTablero seleccion;
        private bool consultando, operando, dibujando, completa;
        private int versionHistorial;
        private ListBox[] listas=new ListBox[0];
        private string[] personal=new string[0];

        private readonly string actor;
        private string actorActual;
        internal int? IdUsuario { get; set; }
        private readonly bool supervision;
        private readonly bool? asignados;
        private int? folioRuta;
        private string rutaLeida;
        private bool cargandoRuta;
        private int? folioEntrega;
        private DateTime? fechaLeida;
        private bool cargandoEntrega;

        private bool UsaSolapas => asignados == true;
        private bool EsCola => asignados == false;
        private string NombreOperacion => asignados.HasValue
            ? "Impresos Álvarez · " + (asignados.Value ? "Trabajos asignados" : "Selección de trabajos") +
                (Vista == "Plotter" ? " · Plotter" : "")
            : "Impresos Álvarez · Diseño y Plotter";
        private bool cerrada, refrescoPendiente;

        internal DisenoOrdenesPendientes(string actor) : this(actor, false) { }

        internal DisenoOrdenesPendientes(string actor, bool supervision) : this(actor, supervision, null) { }

        internal DisenoOrdenesPendientes(string actor, bool supervision, bool? asignados)
        {
            this.actor = actor;
            this.supervision = supervision;
            this.asignados = asignados;
            InitializeComponent();

            PerfilActual.Text = supervision ? "Supervisión" : actor;
            ControlesOperativos.Visibility = supervision ? Visibility.Collapsed : Visibility.Visible;
            Title = (supervision ? "Impresos Álvarez · Supervisión de Diseño" : "Impresos Álvarez · Operación de Diseño") + SufijoEntorno;
            BarraRuta.Visibility = supervision ? Visibility.Collapsed : Visibility.Visible;
            if (asignados.HasValue)
                Title = NombreOperacion + SufijoEntorno;
            Cabecera.Text = NombreOperacion + SufijoEntorno;
            if (asignados == true) FiltroEstado.SelectedItem = ListasParaEnviar;
            reloj.Tick += (o, e) => Reloj.Text = DateTime.Now.ToString("dd MMM · HH:mm:ss", FlujoDisenoPruebas.Cultura);
            consulta.Tick += async (o, e) => { if (!operando) await Actualizar(); };
            rotacionTv.Tick += (o, e) =>
            {
                paginaTv = (paginaTv + 1) % paginasTv;
                MostrarTv();
            };
        }

        private string Actor => personal.Length==0 ? actor : actorActual??actor;
        private string Vista { get { return (Area.SelectedItem as ComboBoxItem)?.Tag as string; } }

        private string EstadoVista => (FiltroEstado?.SelectedItem as ComboBoxItem)?.Tag as string ?? "Activas";

        private string TipoVisible => (FiltroTipoDiseno?.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

        private static bool PendienteDeIncorporar(OrdenTablero orden) =>
            !orden.Operativa && orden.Departamento == "DISEÑO";

        private static string NombreConexion => EntornoAprobado.EsAislado ? "LocalDB" : "SQL Server";
        private static string SufijoEntorno => EntornoAprobado.EsAislado ? " · ENTORNO DE PRUEBAS" : "";

        private void Productividad_Click(object sender, RoutedEventArgs e)
        {
            try { ClasificacionDiseno.Productividad(this, Vista); }
            catch (Exception ex) { MessageBox.Show(this, ex.GetBaseException().Message, "Productividad de Diseño"); }
        }

        private List<OrdenTablero> OrdenesVisibles()
        {
            string estado = EstadoVista;
            return datos.Where(o => o.Area == Vista && Coincide(o, Buscar.Text) &&
                (completa || (!UsaSolapas && !EsCola) || (UsaSolapas ? o.Responsable != "" : o.Responsable == "")) &&
                (TipoVisible == "" || o.TipoDiseno == TipoVisible) &&
                (estado == "Todos" || (estado == "Activas" ? o.Departamento == "DISEÑO" && o.Estado != "Terminada" :
                 estado == "Por transferir" ? o.Departamento == "DISEÑO" && o.Responsable != "" &&
                     (o.Estado == "Asignada" || o.Estado == "En proceso" || o.Estado == "Terminada") : o.Estado == estado))).ToList();
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            FlujoDisenoPruebas.OrdenesActualizadas += AlCambiarOrdenes;
            reloj.Start();
            consulta.Start();
            Reloj.Text = DateTime.Now.ToString("dd MMM · HH:mm:ss", FlujoDisenoPruebas.Cultura);
            Aviso.Text = supervision ? "Consulta y supervisión. Selecciona una orden para ver sus tiempos y movimientos."
                : EntornoAprobado.EsAislado ? "Las acciones se habilitan solo para órdenes de prueba y según el perfil."
                : "Las asignaciones requieren un perfil autorizado y que la orden esté incorporada al flujo.";
            await Actualizar();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            cerrada = true;
            FlujoDisenoPruebas.OrdenesActualizadas -= AlCambiarOrdenes;
            reloj.Stop();
            consulta.Stop();
            rotacionTv.Stop();
        }

        private void AlCambiarOrdenes(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(async () => await Actualizar()));
        }

        private async Task Actualizar()
        {
            if (cerrada) return;
            if (consultando) { refrescoPendiente = true; return; }
            consultando = true;
            try
            {
                var usuario=MainWindow.MenuDelModulo(this)?.CurrentUser;
                var lectura=await Task.Run(() => new { Ordenes=FlujoDisenoPruebas.CargarDiseno(),
                    Personal=FlujoDisenoPruebas.DisenadoresAsignables(),Actor=Login.ActorDeDiseno(usuario) });
                actorActual=lectura.Actor;
                if(!supervision)PerfilActual.Text=actorActual??"Sin permiso operativo";
                datos=lectura.Ordenes;
                if(!personal.SequenceEqual(lectura.Personal))
                {
                    personal=lectura.Personal;
                    var anterior=Asignado.SelectedItem;
                    Asignado.ItemsSource=personal;
                    Asignado.SelectedItem=anterior??actor;
                    if(Asignado.SelectedIndex<0)Asignado.SelectedIndex=0;
                }
                if (cerrada) return;
                Mostrar();
                Conexion.Text = NombreConexion + " · " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception)
            {
                Conexion.Text = NombreConexion + " · consulta no disponible";
                Aviso.Text = "No se pudo consultar la base de datos. Se conservan los últimos datos.";
            }
            finally
            {
                consultando = false;
                if (refrescoPendiente && !cerrada)
                {
                    refrescoPendiente = false;
                    await Actualizar();
                }
            }
        }

        private async void Actualizar_Click(object sender, RoutedEventArgs e) { await Actualizar(); }
        private void Filtro_Cambio(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded) return;
            if (ReferenceEquals(sender, FiltroTipoDiseno) && TipoVisible == ClasificacionDiseno.SinClasificar && EstadoVista == "Activas")
                FiltroEstado.SelectedItem = TodosEstados;
            if (ReferenceEquals(sender, Area) && asignados.HasValue)
                Title = Cabecera.Text = NombreOperacion + SufijoEntorno;
            paginaTv = 0;
            Mostrar();
        }
        private void Buscar_Cambio(object sender, TextChangedEventArgs e) { if (IsLoaded) Mostrar(); }
        private void Perfil_Cambio(object sender, SelectionChangedEventArgs e) { if (IsLoaded) Botones(); }

        private void Mostrar()
        {
            if (listas == null || Vista == null) return;
            var ordenes = OrdenesVisibles();
            var alcance = datos.Where(o => o.Area == Vista && Coincide(o, Buscar.Text)).ToList();
            ConteosTipoDiseno.Text = string.Join("    ", ClasificacionDiseno.Tipos.Concat(new[]{ClasificacionDiseno.SinClasificar}).Select(tipo =>
            {
                var grupo = alcance.Where(o => o.TipoDiseno == tipo).ToList();
                return tipo + " " + string.Join("/", new[]{"Pendiente","Asignada","En proceso","Terminada"}.Select(e => grupo.Count(o=>o.Estado==e)));
            })) + "  ·  Pendientes / asignadas / en proceso / terminadas";
            IndicadorPendiente.Text = "Sin asignar · " + ordenes.Count(o => o.Estado == "Pendiente");
            int porIncorporar = ordenes.Count(PendienteDeIncorporar);
            if (porIncorporar > 0) IndicadorPendiente.Text += " · Por incorporar " + porIncorporar;
            IndicadorAsignado.Text = "Asignadas · " + ordenes.Count(o => o.Estado == "Asignada");
            IndicadorProceso.Text = "En proceso · " + ordenes.Count(o => o.Estado == "En proceso");
            IndicadorVencido.Text = "Vencidas · " + ordenes.Count(o => o.Estado != "Terminada" && o.Entrega < DateTime.Today);
            IndicadorTerminado.Text = "Terminadas · " + ordenes.Count(o => o.Estado == "Terminada");
            if (completa) { MostrarTv(); return; }
            OperacionColumnas.Visibility = UsaSolapas ? Visibility.Collapsed : Visibility.Visible;
            OperacionColumnas.HorizontalScrollBarVisibility = EsCola ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            SolapasAsignadas.Visibility = UsaSolapas ? Visibility.Visible : Visibility.Collapsed;
            Asignar.Visibility = UsaSolapas ? Visibility.Collapsed : Visibility.Visible;
            Reasignar.Visibility = Desasignar.Visibility = Motivo.Visibility = EsCola ? Visibility.Collapsed : Visibility.Visible;
            IniciarTrabajo.Visibility = FinalizarTrabajo.Visibility = UsaSolapas ? Visibility.Visible : Visibility.Collapsed;
            Historial.Visibility = EsCola && seleccion == null ? Visibility.Collapsed : Visibility.Visible;
            var visibles = ordenes
                .Select(o => new Fila(o))
                .OrderBy(f => !f.Orden.Operativa)
                .ThenBy(f => f.Orden.Estado == "Terminada")
                .ThenBy(f => f.Riesgo)
                .ThenBy(f => f.Orden.Entrega ?? DateTime.MaxValue)
                .ThenByDescending(f => string.Equals(f.Orden.Prioridad, "URGENTE", StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(f => f.Orden.Id).ToList();

            int seleccionado = seleccion?.Id ?? 0;
            dibujando = true;
            try
            {
                var responsables=personal.Concat(visibles.Select(f=>f.Orden.Responsable))
                    .Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var columnas=new List<ListBox>();
                string solapa = (SolapasAsignadas.SelectedItem as TabItem)?.Tag as string;
                ColumnasArea.Children.Clear();
                SolapasAsignadas.Items.Clear();
                IEnumerable<string> nombres = UsaSolapas ? responsables : EsCola ? new[]{""} : new[]{""}.Concat(responsables);
                foreach(var nombre in nombres)
                {
                    var lista=new ListBox{Style=(Style)FindResource("ListaOrdenes")};
                    if (EsCola) lista.ItemTemplate = (DataTemplate)FindResource("OrdenCompacta");
                    lista.SelectionChanged+=Orden_Seleccionada;
                    if(!supervision)MenuReimpresion.Agregar(lista,f=>((Fila)f).Orden.Numero);
                    var titulo=new TextBlock{Background=System.Windows.Media.Brushes.MidnightBlue,
                        Foreground=System.Windows.Media.Brushes.White,Padding=new Thickness(7),FontSize=15,FontWeight=FontWeights.Bold};
                    var panel=new DockPanel();
                    DockPanel.SetDock(titulo,Dock.Top);
                    panel.Children.Add(titulo);panel.Children.Add(lista);
                    var columna = new Border { Child=panel, Margin=new Thickness(4), Padding=new Thickness(6),
                        MinWidth=220, Background=System.Windows.Media.Brushes.White, CornerRadius=new CornerRadius(5) };
                    if (UsaSolapas)
                    {
                        var pestana = new TabItem { Header=nombre, Tag=nombre, Content=columna };
                        SolapasAsignadas.Items.Add(pestana);
                        if (nombre == solapa) SolapasAsignadas.SelectedItem = pestana;
                    }
                    else ColumnasArea.Children.Add(columna);
                    Llenar(lista,titulo,nombre==""?"Cola general":nombre,visibles.Where(f=>string.Equals(f.Orden.Responsable,nombre,StringComparison.OrdinalIgnoreCase)));
                    columnas.Add(lista);
                }
                listas=columnas.ToArray();
                foreach (var lista in listas)
                {
                    var fila = ((IEnumerable<Fila>)lista.ItemsSource).FirstOrDefault(f => f.Orden.Id == seleccionado);
                    if (fila != null)
                    {
                        lista.SelectedItem = fila;
                        if (UsaSolapas) SolapasAsignadas.SelectedItem = SolapasAsignadas.Items.Cast<TabItem>()
                            .Single(t=>Equals(t.Tag, fila.Orden.Responsable));
                    }
                }
                seleccion = visibles.FirstOrDefault(f => f.Orden.Id == seleccionado)?.Orden;
            }
            finally { dibujando = false; }
            Detalles();
        }

        private static bool Coincide(OrdenTablero orden, string filtro)
        {
            filtro = (filtro ?? "").Trim().TrimStart('#');
            if (filtro == "") return true;
            var comparador = FlujoDisenoPruebas.Cultura.CompareInfo;
            return new[] { orden.Numero, orden.Cliente, orden.Trabajo, orden.Descripcion }.Any(valor =>
                comparador.IndexOf(valor, filtro, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
        }

        private static void Llenar(ListBox lista, TextBlock titulo, string nombre, IEnumerable<Fila> ordenes)
        {
            var filas = ordenes.ToList();
            lista.ItemsSource = filas;
            titulo.Text = nombre + " · " + filas.Count +
                (nombre == "Cola general" ? "" : " · " + filas.Count(f => f.Orden.DiaFin == DateTime.Today) + " terminadas hoy");
        }

        private void Solapa_Cambio(object sender, SelectionChangedEventArgs e)
        {
            if (dibujando || !ReferenceEquals(sender, e.Source) || !(SolapasAsignadas.SelectedItem is TabItem solapa)) return;
            if (seleccion != null && !Equals(solapa.Tag, seleccion.Responsable))
                foreach (var lista in listas) lista.UnselectAll();
        }

        private void Orden_Seleccionada(object sender, SelectionChangedEventArgs e)
        {
            if (dibujando) return;
            var lista = (ListBox)sender;
            if (lista.SelectedItem is Fila fila)
            {
                dibujando = true;
                try { foreach (var otra in listas) if (!ReferenceEquals(otra, lista)) otra.UnselectAll(); }
                finally { dibujando = false; }
                seleccion = fila.Orden;
            }
            else seleccion = null;
            Detalles();
        }

        private async void Detalles()
        {
            if (EsCola) Historial.Visibility = seleccion == null ? Visibility.Collapsed : Visibility.Visible;
            MostrarRuta();
            MostrarEntrega();
            Botones();
            var orden = seleccion;
            int peticion = ++versionHistorial;
            Historial.ItemsSource = null;
            if (orden == null)
            {
                DetalleSeleccion.Text = "Selecciona una orden para ver el responsable y el historial.";
                return;
            }
            string responsable = !orden.Operativa ? "No registrado" : orden.Responsable == "" ? "Sin asignar" : orden.Responsable;
            DetalleSeleccion.Text = "#" + orden.Numero + " · " + orden.Estado +
                (orden.Asignada.HasValue ? " · Asignación " + orden.Asignada.Value.ToString("dd/MM HH:mm:ss") : "") +
                (orden.Inicio.HasValue ? " · Inicio histórico " + orden.Inicio.Value.ToString("dd/MM HH:mm") : "") +
                (orden.Fin.HasValue ? " · Fin " + orden.Fin.Value.ToString("dd/MM HH:mm") : "") +
                (orden.Estado == "Terminada" ? " · Responsable al cerrar " : " · Responsable actual ") + responsable +
                (orden.Participante == "" ? "" : " · Último participante histórico " + orden.Participante) +
                (orden.Descripcion == "" ? "" : " · " + orden.Descripcion);
            try
            {
                var historial = await Task.Run(() => FlujoDisenoPruebas.Historial(orden));
                if (peticion == versionHistorial) Historial.ItemsSource = historial;
            }
            catch (Exception)
            {
                if (peticion == versionHistorial) Aviso.Text = "No se pudo consultar el historial de la orden.";
            }
        }

        private void MostrarEntrega()
        {
            if (supervision) return;
            if (folioEntrega != seleccion?.Id || FechaEntregaEdicion.SelectedDate == fechaLeida)
            {
                cargandoEntrega = true;
                try { FechaEntregaEdicion.SelectedDate = seleccion?.Entrega; }
                finally { cargandoEntrega = false; }
                folioEntrega = seleccion?.Id;
                fechaLeida = seleccion?.Entrega;
            }
        }

        private void FechaEntrega_Cambio(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded && !cargandoEntrega) Botones();
        }

        private async void GuardarEntrega_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeEditarRuta || !FechaEntregaEdicion.SelectedDate.HasValue) return;
            var orden = seleccion;
            var usuario = MainWindow.MenuDelModulo(this)?.CurrentUser;
            var fecha = FechaEntregaEdicion.SelectedDate.Value.Date;
            var anterior = fechaLeida;
            operando = true;
            Botones();
            try
            {
                await Task.Run(() => FlujoDisenoPruebas.GuardarFechaDiseno(orden.Id, usuario, anterior, fecha));
                var actual = datos.FirstOrDefault(o=>o.Id==orden.Id);
                if (actual != null) actual.Entrega = fecha;
                if (seleccion?.Id == orden.Id) { fechaLeida = fecha; seleccion.Entrega = fecha; }
                Mostrar();
                Aviso.Text = "#" + orden.Numero + " · Fecha de entrega guardada.";
                FlujoDisenoPruebas.NotificarCambio();
            }
            catch (Exception ex) { Aviso.Text = ex.GetBaseException().Message; }
            finally { operando = false; Botones(); }
        }

        private bool PuedeEditarRuta => !supervision && !completa && !operando &&
            seleccion?.Departamento == "DISEÑO" && GestionaAsignaciones;

        private void MostrarRuta()
        {
            if (supervision) return;
            string vigente = seleccion?.Ruta ?? "";
            if (folioRuta != seleccion?.Id || Ruta.Text == rutaLeida)
            {
                cargandoRuta = true;
                try { Ruta.Text = vigente; }
                finally { cargandoRuta = false; }
                folioRuta = seleccion?.Id;
                rutaLeida = vigente;
            }
            Ruta.ToolTip = vigente.Length == 0 ? "Sin ruta" : vigente;
        }

        private void Ruta_Cambio(object sender, TextChangedEventArgs e)
        {
            if (IsLoaded && !cargandoRuta) Botones();
        }

        private async void GuardarRuta_Click(object sender, RoutedEventArgs e)
        {
            if (!PuedeEditarRuta) return;
            var orden = seleccion;
            var usuario = MainWindow.MenuDelModulo(this)?.CurrentUser;
            string texto = Ruta.Text;
            string anterior = rutaLeida;
            operando = true;
            Botones();
            try
            {
                await Task.Run(() => FlujoDisenoPruebas.GuardarRuta(orden.Id, usuario, anterior, texto));
                if (seleccion?.Id == orden.Id) rutaLeida = Ruta.Text;
                Aviso.Text = "#" + orden.Numero + " · Ruta guardada.";
                FlujoDisenoPruebas.NotificarCambio();
            }
            catch (Exception ex) { Aviso.Text = ex.GetBaseException().Message; }
            finally { operando = false; Botones(); }
        }

        private void CopiarRuta_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(Ruta.Text)) return;
            try { Clipboard.SetText(Ruta.Text); }
            catch (System.Runtime.InteropServices.ExternalException) { Aviso.Text = "No se pudo copiar. Inténtalo de nuevo."; }
        }

        private bool Encargado => MainWindow.MenuDelModulo(this)?.CurrentUser?.tipo=="ADMIN";
        private bool GestionaAsignaciones => Encargado ||
            (MainWindow.MenuDelModulo(this)?.CurrentUser?.tipo=="DISEÑO" && actorActual!=null);

        private bool PuedeEnviar =>
            seleccion?.Departamento == "DISEÑO" && (!seleccion.Operativa ||
            (seleccion.Responsable != "" &&
            (seleccion.Estado == "Asignada" || seleccion.Estado == "En proceso" || seleccion.Estado == "Terminada") &&
            (Encargado || (seleccion.ResponsableId.HasValue ? seleccion.ResponsableId==IdUsuario : seleccion.Responsable==Actor))));

        private void Botones()
        {
            if (Asignar == null || Desasignar == null || Motivo == null || EnviarSiguiente == null || MaterialesFolio == null) return;
            bool activa = !supervision && !completa && !operando && seleccion?.Operativa == true && seleccion.Departamento == "DISEÑO";
            string estado = seleccion?.Estado;
            Asignado.IsEnabled = !supervision && GestionaAsignaciones;
            bool propio = activa && !Encargado && GestionaAsignaciones &&
                (seleccion.ResponsableId.HasValue ? seleccion.ResponsableId == IdUsuario : seleccion.Responsable == Actor);
            IniciarTrabajo.IsEnabled = propio && estado == "Asignada";
            FinalizarTrabajo.IsEnabled = propio && estado == "En proceso" && !seleccion.EsperaAutorizacion;
            FechaEntregaEdicion.IsEnabled = PuedeEditarRuta;
            GuardarEntrega.IsEnabled = PuedeEditarRuta && FechaEntregaEdicion.SelectedDate.HasValue &&
                FechaEntregaEdicion.SelectedDate != fechaLeida;
            Ruta.IsReadOnly = !PuedeEditarRuta;
            GuardarRuta.IsEnabled = PuedeEditarRuta && Ruta.Text != rutaLeida;
            CopiarRuta.IsEnabled = seleccion != null && !string.IsNullOrWhiteSpace(Ruta.Text);
            bool incorporar = !supervision && !completa && !operando && seleccion != null && PendienteDeIncorporar(seleccion);
            Asignar.IsEnabled = ((activa && estado == "Pendiente") || incorporar) && GestionaAsignaciones && Asignado.SelectedItem != null;
            bool cambiar = activa && GestionaAsignaciones && (estado == "Asignada" || estado == "En proceso");
            Reasignar.IsEnabled = cambiar && Asignado.SelectedItem is string nuevo && nuevo != seleccion.Responsable;
            Desasignar.IsEnabled = cambiar;
            Motivo.IsEnabled = cambiar;
            MaterialesFolio.IsEnabled = activa;
            EnviarSiguiente.IsEnabled = !supervision && !completa && !operando && PuedeEnviar;
            EnviarSiguiente.ToolTip = EnviarSiguiente.IsEnabled ? "Abre Seguimiento y cierra Diseño al confirmar el destino." :
                seleccion == null ? "Selecciona un folio de Diseño o Plotter." :
                seleccion.Departamento != "DISEÑO" ? "Este folio ya salió de Diseño." :
                seleccion.Responsable == "" ? "Asigna el folio a un diseñador." :
                "Puede enviar el diseñador responsable o Jefatura.";
        }

        private async void EnviarSiguiente_Click(object sender, RoutedEventArgs e)
        {
            if (supervision || completa || operando || !PuedeEnviar || !(MainWindow.MenuDelModulo(this) is MainWindow principal)) return;
            int id = seleccion.Id;
            string folio = seleccion.Numero;
            operando = true;
            Botones();
            try
            {
                var seguimiento = new SeguimientoOrdenes(principal.CurrentUser);
                string destino = seguimiento.AbrirTransferenciaDiseno(this, id);
                if (destino == null) return;
                Aviso.Text = "#" + folio + " · Diseño cerrado y enviado a " + destino + ".";
                await Actualizar();
            }
            catch (Exception ex) { Aviso.Text = ex.GetBaseException().Message; }
            finally { operando = false; Botones(); }
        }

        private async void Accion_Click(object sender, RoutedEventArgs e)
        {
            if (supervision || completa || operando || seleccion == null) return;
            var orden = seleccion;
            string accion = (string)((Button)sender).Tag;
            if (!GestionaAsignaciones) return;
            string nuevo = Asignado.SelectedItem as string;
            string motivo = Motivo.Text.Trim();
            if ((accion == "Reasignar" || accion == "Desasignar") && motivo == "")
            {
                Aviso.Text = "Escribe el motivo de la operación.";
                Motivo.Focus();
                return;
            }
            operando = true;
            Botones();
            try
            {
                var usuario = MainWindow.MenuDelModulo(this)?.CurrentUser;
                bool aceptada = await Task.Run(() =>
                {
                    if (!AccesosAreaDesarrollo.Vigente(usuario))
                        throw new InvalidOperationException("Identidad sin permiso vigente. Vuelve a iniciar sesión.");
                    return FlujoDisenoPruebas.Cambiar(orden, usuario, accion, nuevo, motivo);
                });
                string confirmacion = accion + " registrada.";
                Aviso.Text = aceptada ? "#" + orden.Numero + " · " + confirmacion : "La orden cambió o la acción ya se aplicó. Selecciónala de nuevo.";
                if (aceptada)
                {
                    Motivo.Clear();
                    FlujoDisenoPruebas.NotificarCambio();
                }
                else await Actualizar();
            }
            catch (Exception ex) { Aviso.Text = "No se aplicó la acción. " + ex.Message; }
            finally { operando = false; Botones(); }
        }

        private void Materiales_Click(object sender,RoutedEventArgs e)
        {
            if(supervision||completa||seleccion?.Operativa!=true||seleccion.Departamento!="DISEÑO"||!(MainWindow.MenuDelModulo(this) is MainWindow principal))return;
            try{MaterialesDesarrollo.Abrir(this,principal.CurrentUser,seleccion.Area=="Plotter"?"PLOTTER":"DISEÑO",seleccion.Id,seleccion.Numero,"Movimiento");}
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void Completa_Click(object sender, RoutedEventArgs e) { AlternarPantalla(); }
        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F11 || (completa && e.Key == Key.Escape))
            {
                AlternarPantalla();
                e.Handled = true;
            }
        }
        private void AlternarPantalla()
        {
            completa = !completa;
            WindowState = WindowState.Normal;
            WindowStyle = completa ? WindowStyle.None : WindowStyle.SingleBorderWindow;
            WindowState = WindowState.Maximized;
            Herramientas.Visibility = Acciones.Visibility = OperacionColumnas.Visibility = completa ? Visibility.Collapsed : Visibility.Visible;
            ColumnasTv.Visibility = PieTv.Visibility = completa ? Visibility.Visible : Visibility.Collapsed;
            if (completa) SolapasAsignadas.Visibility = Visibility.Collapsed;
            Cabecera.Text = (completa ? "Impresos Álvarez · " + (Vista == "Plotter" ? "Plotter" : "Diseño gráfico")
                : NombreOperacion) + SufijoEntorno;
            Cabecera.FontSize = completa ? 24 : 19;
            foreach (var indicador in new[] { IndicadorPendiente, IndicadorAsignado, IndicadorProceso, IndicadorVencido, IndicadorTerminado })
                indicador.FontSize = completa ? 24 : 16;
            paginaTv = 0;
            if (completa) rotacionTv.Start();
            else rotacionTv.Stop();
            Mostrar();
        }

        private void ColumnasTv_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (completa) MostrarTv();
        }

        private void MostrarTv()
        {
            if (!completa || TvLista3 == null) return;
            var ordenes = OrdenesVisibles();
            var cola = ordenes.Select(o => new Fila(o))
                .OrderBy(f => f.Riesgo)
                .ThenBy(f => f.Orden.Entrega ?? DateTime.MaxValue)
                .ThenByDescending(f => string.Equals(f.Orden.Prioridad, "URGENTE", StringComparison.OrdinalIgnoreCase)).ThenBy(f => f.Orden.Id).ToList();
            var equipo=personal.Concat(cola.Select(f=>f.Orden.Responsable)).Where(n=>!string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            int capacidad=Math.Max(1,(int)((ColumnasTv.ActualHeight-70)/138));
            int paginasOrden=Math.Max(1,(cola.GroupBy(f=>f.Orden.Responsable).Select(g=>g.Count()).DefaultIfEmpty().Max()+capacidad-1)/capacidad);
            int grupos=Math.Max(1,(equipo.Length+2)/3);
            paginasTv=paginasOrden*grupos;
            paginaTv=Math.Min(paginaTv,paginasTv-1);
            var responsables=new[]{""}.Concat(equipo.Skip((paginaTv/paginasOrden)*3).Take(3)).ToArray();
            var titulos = new[] { TvTitulo0, TvTitulo1, TvTitulo2, TvTitulo3 };
            var listasTv = new[] { TvLista0, TvLista1, TvLista2, TvLista3 };
            var columnas=responsables.Select(n=>cola.Where(f=>f.Orden.Responsable==n).ToList()).ToArray();
            for(int i=0;i<listasTv.Length;i++)
            {
                ((UIElement)ColumnasTv.Children[i]).Visibility=i<responsables.Length?Visibility.Visible:Visibility.Collapsed;
                if(i>=responsables.Length)continue;
                string persona = responsables[i];
                int cantidad = columnas[i].Count;
                if (i == 0) titulos[i].Text = "Cola general · " + cantidad;
                else
                {
                    int terminadas = ordenes.Count(o => o.Responsable == persona && o.DiaFin == DateTime.Today);
                    titulos[i].Text = persona + " · " + cantidad + " | Hoy " + terminadas;
                }
                listasTv[i].ItemsSource = columnas[i].Skip((paginaTv % paginasOrden) * capacidad).Take(capacidad).ToList();
            }

            EstadoTv.Text = "Página " + (paginaTv + 1) + " de " + paginasTv + "   ·   " +
                EstadoVista + (TipoVisible == "" ? "" : " · "+TipoVisible) + "   ·   " + cola.Count + " órdenes   ·   F11 o Esc para salir";
        }

        public sealed class Fila
        {
            internal OrdenTablero Orden { get; }
            internal int Riesgo { get; }
            public string Encabezado => "#" + Orden.Numero + " · " + Orden.Modalidad;
            public string Trabajo => Orden.Trabajo;
            public string Cliente => Orden.Cliente;
            public string Descripcion => Orden.Descripcion;
            public string Clasificacion => Orden.TipoDiseno;
            public string ColorClasificacion => Clasificacion == "SIN CAMBIOS" ? "#C9EBD3" :
                Clasificacion == "CON CAMBIOS" ? "#FAE6A6" : Clasificacion == "DISEÑO NUEVO" ? "#CCE3FD" : "#E0E3E8";
            public string Detalle => (Orden.Operativa ? (Orden.EsperaAutorizacion ? "En espera de autorización" : Orden.Estado) + " · " + Orden.Area :
                PendienteDeIncorporar(Orden) ? "En Diseño · pendiente de incorporar al flujo" : "Histórica · solo consulta") +
                (Orden.Entrega.HasValue ? " · Entrega " + Orden.Entrega.Value.ToString("dd/MM/yyyy") : "") +
                (Orden.Ingreso.HasValue ? " · " + Math.Max(0, (DateTime.Today - Orden.Ingreso.Value.Date).Days) + " d transcurridos" : "") +
                TiempoTrabajo + (Orden.Prioridad == "" ? "" : " · " + Orden.Prioridad);
            public string ResumenTv => (Orden.EsperaAutorizacion ? "Espera cliente" : Orden.Estado) +
                (Orden.Entrega.HasValue ? " · Entrega " + Orden.Entrega.Value.ToString("dd/MM") : "") +
                (Orden.Ingreso.HasValue ? " · " + Math.Max(0, (DateTime.Today - Orden.Ingreso.Value.Date).Days) + " d en área" : "");
            private string TiempoTrabajo
            {
                get
                {
                    if (!Orden.Asignada.HasValue) return "";
                    var lapso = (Orden.Fin ?? DateTime.Now) - Orden.Asignada.Value;
                    if (lapso < TimeSpan.Zero) return "";
                    return " · " + (Orden.Fin.HasValue ? "Asignación a cierre " : "Desde asignación ") +
                        (lapso.TotalHours >= 1 ? (int)lapso.TotalHours + " h " : "") + lapso.Minutes + " min";
                }
            }
            public string Semaforo { get; }
            public string Color { get; }

            internal Fila(OrdenTablero orden)
            {
                Orden = orden;
                var entrega = SemaforoEntrega.Calcular(orden.Entrega, orden.Estado == "Terminada");
                Riesgo = entrega.Orden;
                Semaforo = entrega.Texto;
                Color = entrega.Color;
            }
        }
    }
}
