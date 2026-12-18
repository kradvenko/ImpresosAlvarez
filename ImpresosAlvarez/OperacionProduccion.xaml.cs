using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Fila = ImpresosAlvarez.ProduccionDesarrollo.Fila;

namespace ImpresosAlvarez
{
    public partial class OperacionProduccion : Window
    {
        private readonly string area;
        private Usuarios usuario;
        private readonly bool consulta;
        private readonly DispatcherTimer refresco = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        private List<Fila> datos = new List<Fila>();
        private bool cargando, cerrada, pantallaCompleta;
        private Fila Elegida => Ordenes.SelectedItem as Fila;

        internal OperacionProduccion(string area, Usuarios usuario, bool consulta)
        {
            this.area = area;
            this.usuario = usuario;
            this.consulta = consulta;
            InitializeComponent();
            string nombre = area == "IMPRESION" ? "Impresión" : "Terminado";
            Title = Titulo.Text = nombre + (consulta ? " · Supervisión" : " · " + usuario.nombre) + EntornoAprobado.EtiquetaPruebas;
            Responsable.IsEnabled = !consulta && (ProduccionDesarrollo.EsJefe(usuario) || usuario.tipo == "ADMIN");
            foreach (Button b in Acciones.Children.OfType<Button>())
                if (b.Tag is string tag && new[] {"Asignar","Desasignar","Reasignar","Corregir"}.Contains(tag))
                    b.IsEnabled = Responsable.IsEnabled;
            ColMaquina.Visibility = Maquina.Visibility = area == "IMPRESION" ? Visibility.Visible : Visibility.Collapsed;
            ColAvance.Visibility = area == "TERMINADO" ? Visibility.Visible : Visibility.Collapsed;
            NombreAcabado.ItemsSource = new[] {"Corte","Doblado","Engrapado","Empastado","Laminado","Suajado","Empacado","Bastilla","Ojillos","Montaje"};
            if (!consulta && usuario.AreaAutenticada == area && usuario.RevisionAcceso.HasValue)
            {
                var cambiar = new Button { Content="Cambiar colaborador", Margin=new Thickness(4) };
                cambiar.Click += (s,e) =>
                {
                    if(!AccesosAreaDesarrollo.Vigente(this.usuario))return;
                    var nuevo = AccesosAreaDesarrollo.Solicitar(this, area,this.usuario.RevisionAcceso.Value);
                    if (nuevo == null) return;
                    this.usuario = nuevo;
                    Title = Titulo.Text = nombre + " · " + nuevo.nombre + EntornoAprobado.EtiquetaPruebas;
                    Responsable.SelectedValue = nuevo.id_usuario;
                    Aviso.Text="Colaborador activo: "+nuevo.nombre;
                };
                Acciones.Children.Insert(0, cambiar);
            }
            PanelProductividad.Visibility=area=="TERMINADO"?Visibility.Visible:Visibility.Collapsed;
            ColResponsable.Visibility=area=="TERMINADO"?Visibility.Collapsed:Visibility.Visible;
            OcultarEdicion();
            refresco.Tick += async (s,e) => await Cargar();
        }

        private async void Cargada(object sender, RoutedEventArgs e)
        {
            FlujoDisenoPruebas.OrdenesActualizadas += Cambio;
            refresco.Start();
            if (!consulta)
            {
                try
                {
                    var personal = await Task.Run(() => ProduccionDesarrollo.Personal(area));
                    Responsable.ItemsSource = Colaboradores.ItemsSource = personal;
                    if (personal.Any(p => p.Id == usuario.id_usuario)) Responsable.SelectedValue = usuario.id_usuario;
                }
                catch (Exception) { Aviso.Text = "No se pudo cargar el personal autorizado."; }
            }
            await Cargar();
        }

        private void Cerrada(object sender, EventArgs e)
        {
            cerrada = true;
            refresco.Stop();
            FlujoDisenoPruebas.OrdenesActualizadas -= Cambio;
        }

        private void Cambio(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(async () => await Cargar()));
        private async void Actualizar_Click(object sender, RoutedEventArgs e) { await Cargar(); }

        private async Task Cargar()
        {
            if (cargando || cerrada) return;
            cargando = true;
            try
            {
                datos = await Task.Run(() => ProduccionDesarrollo.Consultar(area));
                if (cerrada) return;
                Mostrar();
                MostrarProductividad();
                Conexion.Text = "LocalDB · " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception) { Conexion.Text = "Consulta no disponible"; }
            finally { cargando = false; }
        }

        private void CambiarPeriodo(object sender,SelectionChangedEventArgs e){if(IsLoaded)MostrarProductividad();}

        private void MostrarProductividad()
        {
            if(area!="TERMINADO")return;
            DateTime hoy=DateTime.Today;
            DateTime desde=hoy,hasta=hoy.AddDays(1);
            switch(Periodo.SelectedIndex)
            {
                case 1: desde=hoy.AddDays(-((int)hoy.DayOfWeek+6)%7);hasta=desde.AddDays(7);break;
                case 2: desde=new DateTime(hoy.Year,hoy.Month,1);hasta=desde.AddMonths(1);break;
                case 3: desde=new DateTime(hoy.Year,1,1);hasta=desde.AddYears(1);break;
            }
            try{Productividad.ItemsSource=ProduccionDesarrollo.Productividad(desde,hasta);}
            catch(Exception){Aviso.Text="No se pudo consultar la productividad.";}
        }

        private void Filtrar(object sender, RoutedEventArgs e) { if (IsLoaded) Mostrar(); }

        private void Mostrar()
        {
            int? id = Elegida?.Id;
            string estado = (Filtro.SelectedItem as ComboBoxItem)?.Content as string ?? "Activas";
            string buscar = Buscar.Text.Trim().TrimStart('#');
            var comparador = FlujoDisenoPruebas.Cultura.CompareInfo;
            var alcance = datos.Where(f => buscar == "" || comparador.IndexOf(f.Folio+" "+f.Trabajo+" "+f.Cliente,
                buscar,CompareOptions.IgnoreCase|CompareOptions.IgnoreNonSpace)>=0).ToList();
            var visibles = SemaforoEntrega.Ordenar(alcance.Where(f => estado == "Terminadas" ? f.Estado == "Terminada" : estado == "Históricas" ?
                f.Estado == "Histórica" : f.Estado != "Terminada" && f.Estado != "Histórica" && f.Etapa == area),
                f => f.FechaEntrega,f => SemaforoEntrega.EsUrgente(f.Prioridad),f => f.Id).ToList();
            Ordenes.ItemsSource = visibles;
            Ordenes.SelectedItem = visibles.FirstOrDefault(f => f.Id == id);
            if(area=="TERMINADO")
            {
                var activas=alcance.Where(f=>f.Etapa==area&&f.Estado!="Histórica"&&!f.Fin.HasValue).ToList();
                Indicadores.Text="Pendientes "+activas.Count(f=>!f.Inicio.HasValue)+"   En proceso "+activas.Count(f=>f.Inicio.HasValue)+
                    "   Vencidas "+activas.Count(f=>f.Riesgo<0)+"   Próximas "+activas.Count(f=>f.Riesgo>=1&&f.Riesgo<=2)+
                    "   Entrega hoy "+activas.Count(f=>f.Riesgo==0)+"   Finalizadas hoy "+alcance.Count(f=>f.Fin?.Date==DateTime.Today)+
                    "   Listas para enviar "+alcance.Count(f=>f.Etapa==area&&f.Fin.HasValue);
                return;
            }
            Indicadores.Text = "Sin asignar " + visibles.Count(f=>f.Estado=="Sin asignar") + "     Asignadas " +
                visibles.Count(f=>f.Estado=="Asignada") + "     En proceso " + visibles.Count(f=>f.Estado=="En proceso") +
                "     Vencidas " + visibles.Count(f=>f.Riesgo<0&&!f.Fin.HasValue) +
                "     Terminadas hoy " + alcance.Count(f=>f.Fin?.Date==DateTime.Today);
        }

        private void Seleccionar(object sender, SelectionChangedEventArgs e)
        {
            var fila=Elegida;
            if (fila == null) { Resumen.Text="Selecciona un folio."; Historial.ItemsSource=Actividades.ItemsSource=null; return; }
            Resumen.Text = "#" + fila.Folio + " · " + fila.Prioridad + " · " + fila.Especificaciones +
                (fila.Inicio.HasValue ? " · Inicio "+fila.Inicio.Value.ToString("dd/MM HH:mm") : "") +
                (fila.Fin.HasValue ? " · Fin "+fila.Fin.Value.ToString("dd/MM HH:mm") : "") +
                (fila.Notas == "" ? "" : " · "+fila.Notas);
            try
            {
                Historial.ItemsSource=ProduccionDesarrollo.Historial(fila.Id,area);
                Actividades.ItemsSource=area=="TERMINADO"?ProduccionDesarrollo.Acabados(fila.Id):null;
            }
            catch (Exception) { Aviso.Text="No se pudo consultar el historial."; }
        }

        private async void Accion(object sender,RoutedEventArgs e)
        {
            if (consulta || pantallaCompleta) return;
            var accion=(string)((Button)sender).Tag;
            await Ejecutar(() => ProduccionDesarrollo.Cambiar(Elegida,area,usuario,accion,Responsable.SelectedValue as int?,Detalle.Text,Maquina.Text));
        }

        private async void AgregarAcabado(object sender,RoutedEventArgs e)
        {
            if (consulta || pantallaCompleta) return;
            var personas=Colaboradores.SelectedItems.Cast<ProduccionDesarrollo.Persona>().ToList();
            if (personas.Count==0) { Aviso.Text="Selecciona uno o más colaboradores."; return; }
            await Ejecutar(() =>
            {
                bool cambio=false;
                foreach (var persona in personas)
                    cambio |= ProduccionDesarrollo.RegistrarAcabado(Elegida,usuario,persona.Id,NombreAcabado.Text,null);
                return cambio;
            });
        }

        private async void CerrarAcabado(object sender,RoutedEventArgs e)
        {
            if (consulta || pantallaCompleta || !(Actividades.SelectedItem is ProduccionDesarrollo.Acabado actividad)) return;
            await Ejecutar(() => ProduccionDesarrollo.RegistrarAcabado(Elegida,usuario,null,actividad.Nombre,actividad.Id));
        }

        private async Task Ejecutar(Func<bool> accion)
        {
            if (Elegida == null) { Aviso.Text="Selecciona un folio."; return; }
            try
            {
                if (!accion()) Aviso.Text="Revisa el estado, responsable o actividades pendientes. Otro usuario pudo cambiar el folio.";
                else
                {
                    Aviso.Text="Movimiento registrado.";
                    Detalle.Clear();
                    FlujoDisenoPruebas.NotificarCambio();
                }
                await Cargar();
            }
            catch(Exception ex) { Aviso.Text=ex.GetBaseException().Message; }
        }

        private void Materiales(object sender,RoutedEventArgs e)
        {
            if(consulta||pantallaCompleta||Elegida?.Version==null)return;
            try{MaterialesDesarrollo.Abrir(this,usuario,area,Elegida.Id,Elegida.Folio,"Movimiento");}
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void VerSeguimiento(object sender,RoutedEventArgs e)
        {
            if (consulta || pantallaCompleta || Elegida == null) return;
            new SeguimientoOrdenes(usuario) {Owner=this,FolioInicial=Elegida.Folio}.ShowDialog();
        }

        private void OcultarEdicion()
        {
            Acciones.Visibility = (consulta || pantallaCompleta) ? Visibility.Collapsed : Visibility.Visible;
            RegistroAcabados.Visibility = !consulta && !pantallaCompleta && area=="TERMINADO"?Visibility.Visible:Visibility.Collapsed;
            Historial.Visibility=Resumen.Visibility=pantallaCompleta?Visibility.Collapsed:Visibility.Visible;
            Actividades.Visibility=area=="TERMINADO"&&!pantallaCompleta?Visibility.Visible:Visibility.Collapsed;
        }

        private void Pantalla_Click(object sender,RoutedEventArgs e) => Pantalla();
        private void Tecla(object sender,KeyEventArgs e)
        {
            if(e.Key==Key.F11 || (pantallaCompleta && e.Key==Key.Escape)){Pantalla(); e.Handled=true;}
        }
        private void Pantalla()
        {
            pantallaCompleta=!pantallaCompleta;
            WindowState=WindowState.Normal;
            WindowStyle=pantallaCompleta?WindowStyle.None:WindowStyle.SingleBorderWindow;
            if(pantallaCompleta) WindowState=WindowState.Maximized;
            Ordenes.FontSize=pantallaCompleta?18:12;
            OcultarEdicion();
        }
    }
}