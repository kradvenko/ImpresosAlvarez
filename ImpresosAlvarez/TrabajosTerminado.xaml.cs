using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Data.Entity;

using System.Windows.Threading;
using Fila = ImpresosAlvarez.ProduccionDesarrollo.Fila;
using System.Windows;
using System.Windows.Controls;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para TrabajosTerminado.xaml
    /// </summary>
    public partial class TrabajosTerminado : Window
    {
        private const string Area="TERMINADO";
        private bool cargando, recargaPendiente, cerrada;
        private List<Trabajo> filas=new List<Trabajo>();
        private readonly DispatcherTimer refresco=new DispatcherTimer{Interval=TimeSpan.FromSeconds(20)};
        private Usuarios Actor => (Owner as MainWindow)?.CurrentUser;
        private bool Encargado => Actor?.tipo=="ADMIN" || ProduccionDesarrollo.EsJefe(Actor);
        private Trabajo Seleccion => dgTrabajos.SelectedItem as Trabajo;
        public TrabajosTerminado()
        {
            InitializeComponent();
            Title = "Trabajos en Terminado" + EntornoAprobado.EtiquetaPruebas;
            MenuReimpresion.Agregar(dgTrabajos,f=>((Trabajo)f).numero);
            refresco.Tick += (s,e) => { if (!cargando) CargarOrdenes(); };
            StateChanged += (s,e) => { if (WindowState != WindowState.Minimized) CargarOrdenes(); };
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!ProduccionDesarrollo.PuedeOperar(Actor,Area) || !AccesosAreaDesarrollo.Vigente(Actor)) { Close(); return; }
            btnCorregir.Visibility=Encargado?Visibility.Visible:Visibility.Collapsed;
            FlujoDisenoPruebas.OrdenesActualizadas+=AlCambiar;
            refresco.Start();
            CargarOrdenes();
            tbBuscar.Focus();
        }

        private void AlCerrar(object sender,EventArgs e)
        {
            cerrada = true;
            refresco.Stop();
            FlujoDisenoPruebas.OrdenesActualizadas-=AlCambiar;
        }

        private void AlCambiar(object sender,EventArgs e) => Dispatcher.BeginInvoke(new Action(CargarOrdenes));

        private bool Validar(bool exigeActual=true)
        {
            if (Seleccion==null) { Aviso.Text="Selecciona un folio de la tabla."; return false; }
            if (!ProduccionDesarrollo.PuedeOperar(Actor,Area) || !AccesosAreaDesarrollo.Vigente(Actor))
            { Aviso.Text="El perfil no tiene permiso vigente."; return false; }
            if (exigeActual && Seleccion.Fila.Etapa!=Area)
            { Aviso.Text="El folio ya salió de Terminado."; return false; }
            return true;
        }

        private void btnIniciar_Click(object sender,RoutedEventArgs e)
        {
            if (!Validar()) return;
            var f=Seleccion;
            try
            {
                if(f.Fila.Version==null)
                {
                    using(var db=new ImpresosBDEntities())
                    using(var tx=db.Database.BeginTransaction())
                    {
                        bool vigente=db.Database.SqlQuery<int>(
                            "SELECT id_orden FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0 AND estado=N'TERMINADO'",f.Fila.Id).Any();
                        if(!vigente || db.Terminado.Any(x=>x.id_orden==f.Fila.Id))
                        { Aviso.Text="Ya existe un inicio o el folio cambió de etapa."; return; }
                        db.Terminado.Add(new Terminado{id_orden=f.Fila.Id,id_usuario=Actor.id_usuario,
                            fecha_inicio=DateTime.Today.ToShortDateString(),hora_inicio=DateTime.Now.ToString("HH:mm:ss"),
                            fecha_fin="",hora_fin="",tipo_terminado="",descripcion=""});
                        db.SaveChanges();
                        tx.Commit();
                    }
                }
                else if (!ProduccionDesarrollo.IniciarTerminado(f.Fila,Actor))
                { Aviso.Text="Ya existe un inicio o el folio cambió. Actualiza la lista."; CargarOrdenes(); return; }
                Cambio("Trabajo en proceso.");
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void btnTerminar_Click(object sender,RoutedEventArgs e) => Finalizar(false);
        private void Corregir_Click(object sender,RoutedEventArgs e) => Finalizar(true);

        private void Finalizar(bool corregir)
        {
            if (!Validar(!corregir)) return;
            var f=Seleccion;
            if (!corregir && string.IsNullOrWhiteSpace(f.fecha_inicio)) { Aviso.Text="Primero inicia el trabajo."; return; }
            if (corregir && (!Encargado || !f.Fila.Fin.HasValue)) { Aviso.Text="Selecciona una finalización del flujo actual."; return; }
            if(!corregir && !string.IsNullOrWhiteSpace(f.fecha_fin)) { Aviso.Text="El trabajo ya está finalizado."; return; }
            try
            {
                if (!DialogoFinalizacion(f,corregir)) return;
                Cambio(corregir?"Participantes corregidos.":"Trabajo finalizado. Puedes enviarlo a Recepción.");
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private bool DialogoFinalizacion(Trabajo trabajo,bool corregir)
        {
            var f = trabajo.Fila;
            var ventana=new Window{Owner=this,Title=(corregir?"Corregir participantes":"Finalizar trabajo")+" · #"+f.Folio,
                Width=720,Height=600,MinWidth=580,MinHeight=455,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new DockPanel{Margin=new Thickness(14)};
            ventana.Content=panel;
            var superiores=new StackPanel();
            DockPanel.SetDock(superiores,Dock.Top);
            panel.Children.Add(superiores);
            superiores.Children.Add(new TextBlock{Text="Quién registra la finalización"});
            var registro=new ComboBox{ItemsSource=ProduccionDesarrollo.Personal(Area),DisplayMemberPath="Nombre",
                SelectedValuePath="Id",SelectedValue=Actor.id_usuario,Margin=new Thickness(0,3,0,9)};
            superiores.Children.Add(registro);
            superiores.Children.Add(new TextBlock{Text="Busca y marca a los participantes. Separa sus actividades con punto y coma."});
            var buscar=new TextBox{Margin=new Thickness(0,4,0,7)};
            superiores.Children.Add(buscar);

            var pie=new StackPanel();
            DockPanel.SetDock(pie,Dock.Bottom);
            panel.Children.Add(pie);
            pie.Children.Add(new TextBlock{Text="Observaciones generales"});
            var notas=new TextBox{Text=f.Notas,MaxLength=300,TextWrapping=TextWrapping.Wrap,MinHeight=42};
            pie.Children.Add(notas);
            var aviso=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};
            pie.Children.Add(aviso);
            var guardar=new Button{Content="Guardar finalización",Padding=new Thickness(8,4,8,4)};
            pie.Children.Add(guardar);

            var filas=new StackPanel();
            panel.Children.Add(new ScrollViewer{Content=filas,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            var previas=corregir ? ProduccionDesarrollo.ActividadesTerminadas(f.Id,DateTime.Today,DateTime.Today) :
                new List<ProduccionDesarrollo.ActividadParticipante>();
            var personas=ProduccionDesarrollo.ParticipantesTerminado();
            var sugerencias=new[]{"Corte","Doblado","Engrapado","Empastado","Laminado","Suajado","Empacado","Bastilla","Ojillos","Montaje"};
            var entradas=new Dictionary<int,Tuple<DockPanel,CheckBox,ComboBox,string>>();
            foreach(var p in personas)
            {
                string actividades=string.Join("; ",previas.Where(a=>a.Id==p.Id).Select(a=>a.Actividad));
                var fila=new DockPanel{Margin=new Thickness(0,2,0,2)};
                var elegir=new CheckBox{Content=p.Nombre,Width=175,VerticalAlignment=VerticalAlignment.Center,IsChecked=actividades.Length>0};
                var actividad=new ComboBox{IsEditable=true,ItemsSource=sugerencias,Text=actividades,
                    IsTextSearchEnabled=false,ToolTip="Elige una sugerencia o escribe una o más actividades separadas por punto y coma."};
                DockPanel.SetDock(elegir,Dock.Left);
                fila.Children.Add(elegir);
                fila.Children.Add(actividad);
                filas.Children.Add(fila);
                entradas[p.Id]=Tuple.Create(fila,elegir,actividad,p.Nombre);
            }
            buscar.TextChanged+=(s,e)=>
            {
                foreach(var p in entradas.Values)
                    p.Item1.Visibility=MaterialesDesarrollo.CoincideMaterial(buscar.Text,p.Item4)?Visibility.Visible:Visibility.Collapsed;
            };
            guardar.Click+=(s,e)=>
            {
                if (!(registro.SelectedValue is int registrador)) { aviso.Text="Selecciona quién registra la finalización."; return; }
                try
                {
                    var actividades=entradas.Where(p=>p.Value.Item2.IsChecked==true).ToDictionary(p=>p.Key,
                        p=>p.Value.Item3.Text.Split(';').Select(a=>a.Trim()).Where(a=>a.Length>0).ToArray());
                    bool guardado;
                    if (!corregir && f.Version == null && trabajo.Anterior?.id_terminado is int legado)
                    {
                        var dia = FlujoDisenoPruebas.LeerFecha(trabajo.fecha_inicio);
                        DateTime? inicio = dia.HasValue && DateTime.TryParse(trabajo.hora_inicio, FlujoDisenoPruebas.Cultura,
                            System.Globalization.DateTimeStyles.NoCurrentDateDefault, out var hora) ?
                            dia.Value.Add(hora.TimeOfDay).ToUniversalTime() : (DateTime?)null;
                        guardado = ProduccionDesarrollo.GuardarTerminadoHistorico(f,Actor,registrador,actividades,notas.Text,legado,inicio);
                    }
                    else guardado = ProduccionDesarrollo.GuardarTerminado(f,Actor,registrador,actividades,notas.Text,corregir);
                    if(!guardado)
                    { aviso.Text="El registro cambió. Cierra esta ventana y vuelve a seleccionar el folio."; return; }
                    ventana.DialogResult=true;
                }
                catch(Exception ex){aviso.Text=ex.GetBaseException().Message;}
            };
            return ventana.ShowDialog()==true;
        }

        private void Materiales_Click(object sender,RoutedEventArgs e)
        {
            if(!Validar())return;
            try{MaterialesDesarrollo.Abrir(this,Actor,Area,Seleccion.Fila.Id,Seleccion.Fila.Folio,"Movimiento");}
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void btnEnviar_Click(object sender,RoutedEventArgs e)
        {
            if(!Validar())return;
            if(Seleccion.Fila.Version!=null && !Seleccion.Fila.Fin.HasValue) { Aviso.Text="Finaliza el trabajo antes de enviarlo."; return; }
            try
            {
                if(Seleccion.Fila.Version==null)
                {
                    using(var db=new ImpresosBDEntities())
                    {
                        int id=Seleccion.Fila.Id;
                        var fecha=db.Terminado.AsNoTracking().Where(t=>t.id_orden==id).OrderByDescending(t=>t.id_terminado)
                            .Select(t=>t.fecha_fin).FirstOrDefault();
                        if(string.IsNullOrWhiteSpace(fecha)){Aviso.Text="Finaliza el trabajo antes de enviarlo.";return;}
                    }
                    new InfoTallerTerminado(this){Owner=this}.ShowDialog();
                    return;
                }
                var destino=new SeguimientoOrdenes(Actor).AbrirTransferenciaTerminado(this,Seleccion.Fila.Id);
                if(destino!=null){Aviso.Text="Enviado a "+destino+"."; CargarOrdenes();}
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        public void EnviarOrden(bool aplica,int idLamina,int idNegativo,Usuarios usuarioGuarda)
        {
            if(!Validar() || Seleccion.Fila.Version!=null)return;
            Ordenes orden;
            using(var db=new ImpresosBDEntities())
                orden=db.Ordenes.AsNoTracking().SingleOrDefault(o=>o.id_orden==Seleccion.Fila.Id);
            if(orden?.estado!=Area || !FlujoDisenoPruebas.Transferir(orden,Actor,"POR ENTREGAR"))
            {Aviso.Text="Revisa el cierre o el estado del folio.";return;}
            if(aplica)
            {
                using(var db=new ImpresosBDEntities())
                {
                    db.InfoTaller.Add(new Entity.InfoTaller{IdUsuarioLamina=idLamina,IdUsuarioNegativo=idNegativo,Fecha=DateTime.Now,IdUsuarioGuarda=Actor.id_usuario});
                    db.SaveChanges();
                }
            }
            Cambio("Enviado a Recepción — Por entregar.");
        }

        private void Cambio(string mensaje)
        {
            Aviso.Text=mensaje;
            CargarOrdenes();
            FlujoDisenoPruebas.NotificarCambio();
        }

        public async void CargarOrdenes()
        {
            if (cerrada || !IsLoaded || WindowState == WindowState.Minimized) return;
            if (cargando) { recargaPendiente = true; return; }
            cargando = true;
            try
            {
                var lectura = await Task.Run(() =>
                {
                    var datos = ProduccionDesarrollo.Consultar(Area);
                    using (var db = new ImpresosBDEntities())
                    {
                        var anterior = db.vOrdenesTerminado.AsNoTracking().Where(x => x.estado == Area).ToList()
                            .GroupBy(x => x.id_orden).ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.id_terminado).First());
                        return datos.Select(f => new Trabajo(f, anterior.TryGetValue(f.Id, out var a) ? a : null)).ToList();
                    }
                });
                if (cerrada || WindowState == WindowState.Minimized || recargaPendiente) return;
                filas = lectura;
                Mostrar();
            }
            catch (Exception ex) { if (!cerrada) Aviso.Text = ex.GetBaseException().Message; }
            finally
            {
                cargando = false;
                if (recargaPendiente)
                {
                    recargaPendiente = false;
                    CargarOrdenes();
                }
            }
        }

        private void Filtrar(object sender,RoutedEventArgs e){if(IsLoaded)Mostrar();}
        private void Mostrar()
        {
            int? id=Seleccion?.Fila.Id;
            var buscar=tbBuscar.Text.Trim().TrimStart('#');
            var visibles=filas.Where(f=>(VerArchivadas.IsChecked==true?f.Fila.Fin.HasValue:f.Fila.Etapa==Area)&&
                MaterialesDesarrollo.CoincideMaterial(buscar,f.numero,f.Cliente,f.nombre_trabajo))
                .OrderBy(f=>string.IsNullOrWhiteSpace(f.fecha_fin))
                .ThenByDescending(f=>f.Fila.Fin ?? FlujoDisenoPruebas.LeerFecha(f.fecha_fin))
                .ThenBy(f=>SemaforoEntrega.Calcular(f.Fila.FechaEntrega,false).Orden)
                .ThenBy(f=>f.Fila.FechaEntrega ?? DateTime.MaxValue).ThenByDescending(f=>f.Prioridad=="URGENTE").ThenBy(f=>f.Fila.Id).ToList();
            dgTrabajos.ItemsSource=visibles;
            dgTrabajos.SelectedItem=visibles.FirstOrDefault(f=>f.Fila.Id==id)??(visibles.Count==1?visibles[0]:null);
        }

        private void btnMostrarTodas_Click(object sender,RoutedEventArgs e){tbBuscar.Clear();CargarOrdenes();}
        private void btnCancelar_Click(object sender,RoutedEventArgs e)=>Close();

        public sealed class Trabajo
        {
            internal readonly Fila Fila;
            internal readonly vOrdenesTerminado Anterior;
            internal Trabajo(Fila fila,vOrdenesTerminado anterior){Fila=fila;Anterior=anterior;}
            public DateTime? FechaComprometida => Fila.FechaEntrega;
            public int? DiasRestantes => SemaforoEntrega.Restantes(FechaComprometida);
            public string AlertaEntrega => SemaforoEntrega.Calcular(FechaComprometida,false).Texto;
            public string ColorEntrega => SemaforoEntrega.Calcular(FechaComprometida,false).Color;
            public string numero => Fila.Folio;
            public string solicitante => Fila.Solicita;
            public string quien_recibio => Fila.Recibio;
            public string nombre_trabajo => Fila.Trabajo;
            public int? cantidad => Fila.Cantidad;
            public string inicio_terminado => Fila.Ingreso?.ToString("dd/MM/yyyy")??Anterior?.inicio_terminado;
            public string fecha_inicio => Fila.Inicio?.ToString("dd/MM/yyyy")??(Fila.Version==null?Anterior?.fecha_inicio:null);
            public string hora_inicio => Fila.Inicio?.ToString("HH:mm:ss")??(Fila.Version==null?Anterior?.hora_inicio:null);
            public string fecha_fin => Fila.Fin?.ToString("dd/MM/yyyy")??(Fila.Version==null?Anterior?.fecha_fin:null);
            public string hora_fin => Fila.Fin?.ToString("HH:mm:ss")??(Fila.Version==null?Anterior?.hora_fin:null);
            public string tipo_terminado => Fila.Version==null?Anterior?.tipo_terminado:Fila.Avance;
            public string Cliente => Fila.Cliente;
            public string Prioridad => Fila.Prioridad;
            public string Estado => Fila.Version==null ? (!string.IsNullOrWhiteSpace(fecha_fin)?"Finalizada":
                !string.IsNullOrWhiteSpace(fecha_inicio)?"En proceso":"Pendiente") :
                Fila.Estado=="Sin asignar"?"Pendiente":Fila.Estado;
            public DateTime? FechaEntrega => Fila.FechaEntrega;
            public string Semaforo => Fila.Semaforo;
        }
    }
}
