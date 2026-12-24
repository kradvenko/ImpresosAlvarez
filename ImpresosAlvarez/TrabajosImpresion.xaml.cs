using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace ImpresosAlvarez
{
    public partial class TrabajosImpresion : Window
    {
        private readonly string Area = "IMPRESION";
        private bool EsMili => Area == ProduccionDesarrollo.Mili;
        private string NombreArea => EsMili ? "Mili" : "Impresión";
        private readonly DispatcherTimer refresco = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        private List<TrabajoTaller> trabajos = new List<TrabajoTaller>();
        private Usuarios actor;
        private bool cargando, recargaPendiente, cerrada;
        private TrabajoTaller Elegida => dgTrabajos.SelectedItem as TrabajoTaller;
        private int? ResponsableElegido => (Responsable.SelectedItem as ProduccionDesarrollo.Persona)?.Id;

        public TrabajosImpresion()
        {
            InitializeComponent();
            MenuReimpresion.Agregar(dgTrabajos,f=>((TrabajoTaller)f).numero);
            refresco.Tick += (s,e) => { if (!cargando) CargarOrdenes(); };
            StateChanged += (s,e) => { if (WindowState != WindowState.Minimized) CargarOrdenes(); };
        }

        internal TrabajosImpresion(Usuarios usuario, string area = "IMPRESION") : this()
        {
            actor = usuario;
            Area = area;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (actor == null) actor = MainWindow.MenuDelModulo(this)?.CurrentUser;
            if (!AutoridadVigente) { Close(); return; }
            if (EsMili)
            {
                ColumnaProcesoMili.Visibility = Visibility.Visible;
                ProcesoMili.Visibility = Visibility.Visible;
                ProcesoMili.ItemsSource = ProduccionDesarrollo.ProcesosMili;

            }
            Title = "Trabajos en " + NombreArea + EntornoAprobado.EtiquetaPruebas;
            FlujoDisenoPruebas.OrdenesActualizadas += Cambiaron;
            refresco.Start();
            CargarOrdenes();
            tbBuscar.Focus();
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            cerrada = true;
            refresco.Stop();
            FlujoDisenoPruebas.OrdenesActualizadas -= Cambiaron;
        }

        private void Cambiaron(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() => { if(IsLoaded)CargarOrdenes(); }));
        private void btnCancelar_Click(object sender, RoutedEventArgs e) => Close();
        private void btnMostrarTodas_Click(object sender, RoutedEventArgs e) { tbBuscar.Clear(); CargarOrdenes(); tbBuscar.Focus(); }

        private void ActualizarPersonal(List<ProduccionDesarrollo.Persona> actuales)
        {
            var anterior=(Responsable.ItemsSource as System.Collections.Generic.IEnumerable<ProduccionDesarrollo.Persona>)?.ToArray();
            if(anterior!=null && anterior.Select(p=>p.Id+"|"+p.Nombre).SequenceEqual(actuales.Select(p=>p.Id+"|"+p.Nombre)))return;
            var encargado=Responsable.SelectedValue;
            Responsable.ItemsSource=actuales;
            if(encargado!=null)Responsable.SelectedValue=encargado;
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
                    var personal = ProduccionDesarrollo.Personal(Area);
                    var filas = ProduccionDesarrollo.Consultar(Area).Where(f => f.Etapa == Area).ToList();
                    using (var db = new ImpresosBDEntities())
                    {
                        var anteriores = (EsMili ? new List<vOrdenesImpresion>() : db.vOrdenesImpresion.AsNoTracking().Where(o => o.estado == Area).ToList())
                            .GroupBy(o => o.id_orden).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.id_impresion).First());
                        return new { Personal = personal, Maquinas = TallerOperativo.Catalogo(Area), Trabajos = filas.Select(f => new TrabajoTaller(f,
                            anteriores.TryGetValue(f.Id, out var anterior) ? anterior : null)).ToList() };
                    }
                });
                if (cerrada || WindowState == WindowState.Minimized || recargaPendiente) return;
                ActualizarPersonal(lectura.Personal);
                var nombres=new[]{"Sin máquina"}.Concat(lectura.Maquinas).ToArray();
                if (!Maquina.Items.Cast<string>().SequenceEqual(nombres))
                {
                    var anterior=Maquina.SelectedItem;
                    Maquina.ItemsSource=nombres;
                    Maquina.SelectedItem=anterior;
                    if (Maquina.SelectedIndex<0) Maquina.SelectedIndex=0;
                    folioEquipo=null;
                }
                trabajos = lectura.Trabajos;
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

        private void Buscar_Cambio(object sender, TextChangedEventArgs e) { if(IsLoaded)Mostrar(); }

        private void Buscar_Tecla(object sender, KeyEventArgs e)
        {
            if ((e.Key!=Key.Enter && e.Key!=Key.Down) || dgTrabajos.Items.Count==0) return;
            if (dgTrabajos.SelectedIndex<0) dgTrabajos.SelectedIndex=0;
            dgTrabajos.ScrollIntoView(dgTrabajos.SelectedItem);
            dgTrabajos.UpdateLayout();
            (dgTrabajos.ItemContainerGenerator.ContainerFromItem(dgTrabajos.SelectedItem) as DataGridRow)?.Focus();
            e.Handled=true;
        }

        private void Mostrar()
        {
            int? id=Elegida?.Operacion.Id;
            string filtro=tbBuscar.Text.Trim().TrimStart('#');
            var filas=SemaforoEntrega.Ordenar(trabajos.Where(f=>MaterialesDesarrollo.CoincideMaterial(filtro,f.numero,f.Cliente,f.nombre_trabajo,f.Operacion.Especificaciones)),
                f=>f.Operacion.FechaEntrega,f=>SemaforoEntrega.EsUrgente(f.Operacion.Prioridad),
                f=>f.Operacion.Id,f=>!string.IsNullOrWhiteSpace(f.fecha_fin)).ToList();
            dgTrabajos.ItemsSource=filas;
            dgTrabajos.SelectedItem=filas.FirstOrDefault(f=>f.Operacion.Id==id)??(filas.Count==1?filas[0]:null);
            Botones();
        }

        private string Equipo => Maquina.SelectedIndex>0 ? Maquina.SelectedItem as string : null;
        private int? folioEquipo;
        private string ultimoEquipo;
        private void Seleccion_Cambio(object sender, SelectionChangedEventArgs e)
        {
            Botones();
            if (!ReferenceEquals(sender,dgTrabajos) || Historial==null) return;
            var fila=Elegida?.Operacion;
            if (fila!=null && (folioEquipo!=fila.Id || ultimoEquipo!=fila.Maquina))
            {
                folioEquipo=fila.Id;
                ultimoEquipo=fila.Maquina;
                Maquina.SelectedItem=fila.Maquina;
                if(Maquina.SelectedIndex<0) Maquina.SelectedIndex=0;
            }
            try
            {
                Historial.ItemsSource=fila?.Version!=null?(System.Collections.IEnumerable)ProduccionDesarrollo.Historial(fila.Id,Area):
                    Elegida?.Anterior?.id_impresion!=null?new[]{ "Inicio · "+Elegida.fecha_inicio+" "+Elegida.hora_inicio,
                        "Fin · "+Elegida.fecha_fin+" "+Elegida.hora_fin }:null;
            }
            catch(Exception) { Aviso.Text="No se pudo consultar el historial del folio."; }
        }

        private bool AutoridadVigente => (EsMili ? ProduccionDesarrollo.PuedeOperarMili(actor) : ProduccionDesarrollo.PuedeOperar(actor,Area)) &&
            AccesosAreaDesarrollo.Vigente(actor);

        private void Botones()
        {
            if(btnEnviar==null||btnAsignar==null)return;
            var p=Elegida?.Operacion;
            bool operativo=p?.Version!=null;
            bool sinCerrar=operativo&&!p.Fin.HasValue;
            bool asignado=p?.ResponsableId.HasValue==true;
            Responsable.IsEnabled=actor!=null;
            Responsable.ToolTip = "Selecciona al responsable del folio.";
            bool incorporar = p != null && !operativo && p.Etapa == Area;
            btnAsignar.IsEnabled=(sinCerrar || incorporar)&&!asignado&&ResponsableElegido.HasValue;
            btnDesasignar.IsEnabled=sinCerrar&&asignado;
            bool cambiarEquipo=sinCerrar && p.Inicio.HasValue && Maquina.SelectedIndex>=0 && (p.Maquina??"")!=(Equipo??"") &&
                (!ResponsableElegido.HasValue || ResponsableElegido==p.ResponsableId);
            btnReasignar.Content=cambiarEquipo?"Cambiar máquina":"Reasignar";
            btnReasignar.Tag=cambiarEquipo?"Cambiar máquina":"Reasignar";
            btnReasignar.IsEnabled=cambiarEquipo || (sinCerrar&&asignado&&ResponsableElegido.HasValue&&ResponsableElegido!=p.ResponsableId);
            // Mantener los botones accesibles para explicar por qué una acción está bloqueada.
            btnIniciar.ToolTip = "Inicia el trabajo con el responsable del folio.";
            btnTerminar.ToolTip = "Registra el fin del trabajo en el folio.";
            btnMateriales.ToolTip = "Abre el registro de materiales del folio.";
            btnEnviar.ToolTip = "Confirma el destino autorizado en Seguimiento.";
        }

        private bool ValidarFolio()
        {
            if (Elegida == null)
            {
                Aviso.Text="Selecciona un folio de " + NombreArea + " en la tabla.";
                return false;
            }
            if (!AutoridadVigente)
            {
                Aviso.Text = "La sesión no tiene permiso vigente en " + NombreArea + ".";
                return false;
            }
            return true;
        }

        private string Impedimento(string accion)
        {
            var p = Elegida.Operacion;
            bool actual = p.Version != null;
            var anterior = Elegida.Anterior;
            int? responsable = actual ? p.ResponsableId : anterior?.id_usuario;
            bool inicio = actual ? p.Inicio.HasValue : !string.IsNullOrWhiteSpace(anterior?.fecha_inicio);
            bool fin = actual ? p.Fin.HasValue : !string.IsNullOrWhiteSpace(anterior?.fecha_fin);
            switch (accion)
            {
                case "Iniciar":
                    if (fin) return "El trabajo ya finalizó. Usa Enviar al siguiente proceso.";
                    if (inicio) return "El trabajo ya está iniciado.";
                    if (!responsable.HasValue && !ResponsableElegido.HasValue) return "Selecciona un responsable para iniciar.";
                    break;
                case "Terminar":
                    if (fin) return "El trabajo ya finalizó. Usa Enviar al siguiente proceso.";
                    if (!inicio) return "Primero pulsa Iniciar trabajo.";
                    break;
            }
            return null;
        }

        private bool PuedeContinuar(string accion)
        {
            if(!ValidarFolio())return false;
            string razon = Impedimento(accion);
            if(razon==null)return true;
            Aviso.Text=razon;
            return false;
        }

        private void Asignacion_Click(object sender,RoutedEventArgs e)
        {
            string accion=(string)((Button)sender).Tag;
            if (ValidarFolio()) Ejecutar(accion);
        }

        private void Ejecutar(string accion)
        {
            var fila=Elegida?.Operacion;
            if(fila==null || (fila.Version==null && accion!="Asignar" && accion!="Tomar" && accion!="Iniciar") || !AutoridadVigente)return;
            try
            {
                if(!ProduccionDesarrollo.Cambiar(fila,Area,actor,accion,ResponsableElegido,Motivo.Text,Equipo,ProcesoMili.SelectedItem as string))
                { Aviso.Text="El folio cambió de estado o responsable. Actualiza y vuelve a seleccionar."; CargarOrdenes(); return; }
                folioEquipo=null;
                Aviso.Text="#" + fila.Folio + (accion=="Iniciar"?" · Trabajo en proceso.":accion=="Terminar"?" · Finalizado en " + NombreArea + ". Ya puedes enviarlo.":" · " + accion + " registrada.");
                Motivo.Clear();
                CargarOrdenes();
                if(accion=="Terminar" && Elegida?.Operacion.Inicio is DateTime inicio && Elegida.Operacion.Fin is DateTime fin)
                    Aviso.Text+=" Duración: "+(fin-inicio).TotalMinutes.ToString("0.##")+" min.";
                FlujoDisenoPruebas.NotificarCambio();
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void btnIniciar_Click(object sender,RoutedEventArgs e)
        {
            if (!PuedeContinuar("Iniciar")) return;
            if (Elegida.Operacion.Version!=null || Elegida.Anterior?.id_usuario==null) Ejecutar("Iniciar");
            else if (!EsMili) RegistrarImpresionOriginal(false);
        }

        private void btnTerminar_Click(object sender,RoutedEventArgs e)
        {
            if (!PuedeContinuar("Terminar")) return;
            if (Elegida.Operacion.Version!=null) Ejecutar("Terminar");
            else if (!EsMili) RegistrarImpresionOriginal(true);
        }

        private void RegistrarImpresionOriginal(bool terminar)
        {
            int id = Elegida.Operacion.Id;
            try
            {
                using (var db = new ImpresosBDEntities())
                using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    bool enImpresion = db.Database.SqlQuery<int>(
                        "SELECT id_orden FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0 AND estado=N'IMPRESION' AND NOT EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas WHERE id_orden=@p0 AND area=N'IMPRESION');",id).Any();
                    if (!enImpresion) { Aviso.Text="El folio cambió de etapa. Actualiza la lista."; return; }
                    var reg = db.Impresion.Where(x=>x.id_orden==id).OrderByDescending(x=>x.id_impresion).FirstOrDefault();
                    var ahora = DateTime.Now;
                    if (terminar)
                    {
                        if(reg==null || string.IsNullOrWhiteSpace(reg.fecha_inicio) || !string.IsNullOrWhiteSpace(reg.fecha_fin) ||
                            reg.id_usuario!=Elegida.Anterior?.id_usuario)
                        { Aviso.Text="El responsable o el estado del folio cambió. Actualiza la lista."; return; }
                        reg.fecha_fin=ahora.ToShortDateString();reg.hora_fin=ahora.ToString("HH:mm:ss");
                    }
                    else
                    {
                        if(reg!=null && (!string.IsNullOrWhiteSpace(reg.fecha_inicio) || !string.IsNullOrWhiteSpace(reg.fecha_fin) || reg.id_usuario!=Elegida.Anterior?.id_usuario))
                        { Aviso.Text="El folio ya tiene un registro de Impresión. Actualiza la lista."; return; }
                        if(reg==null)
                        {
                            throw new InvalidOperationException("Asigna un responsable antes de iniciar.");
                        }
                        reg.fecha_inicio=ahora.ToShortDateString();reg.hora_inicio=ahora.ToString("HH:mm:ss");
                        db.Ordenes.Single(x=>x.id_orden==id).inicio_impresion=ahora.ToString("yyyy-MM-dd");
                    }
                    db.SaveChanges();
                    tx.Commit();
                }
                Aviso.Text=terminar?"Trabajo finalizado. Ya puedes enviarlo.":"Trabajo iniciado.";
                CargarOrdenes();
                FlujoDisenoPruebas.NotificarCambio();
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void Materiales_Click(object sender,RoutedEventArgs e)
        {
            var fila=Elegida?.Operacion;
            if(!ValidarFolio())return;
            try{MaterialesDesarrollo.Abrir(this,actor,Area,fila.Id,fila.Folio,"Movimiento");}
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }

        private void btnEnviar_Click(object sender,RoutedEventArgs e) => EnviarSeleccion();

        private bool EnviarSeleccion()
        {
            var fila=Elegida?.Operacion;
            if(!ValidarFolio())return false;
            try
            {
                var destino=new SeguimientoOrdenes(actor).AbrirTransferenciaImpresion(this,fila.Id,etapa:Area);
                if(destino==null)return false;
                folioEquipo=null;
                Aviso.Text="#" + fila.Folio + " enviado a " + destino + ".";
                CargarOrdenes();
                return true;
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message; return false;}
        }

        // Compatibilidad con la ficha original de lámina y negativo.
        public void EnviarOrden(bool aplica,int idLamina,int idNegativo,Usuarios usuarioGuarda)
        {
            if(!AutoridadVigente)return;
            if(!EnviarSeleccion() || !aplica)return;
            using(var db=new ImpresosBDEntities())
            {
                db.InfoTaller.Add(new Entity.InfoTaller{IdUsuarioLamina=idLamina,IdUsuarioNegativo=idNegativo,
                    Fecha=DateTime.Now,IdUsuarioGuarda=actor.id_usuario});
                db.SaveChanges();
            }
        }

        public sealed class TrabajoTaller
        {
            internal ProduccionDesarrollo.Fila Operacion {get;}
            internal vOrdenesImpresion Anterior {get;}
            internal TrabajoTaller(ProduccionDesarrollo.Fila fila,vOrdenesImpresion anterior){Operacion=fila;Anterior=anterior;}
            public string TipoProceso => Operacion.TipoProceso;
            public DateTime? FechaComprometida => Operacion.FechaEntrega;
            public int? DiasRestantes => SemaforoEntrega.Restantes(FechaComprometida);
            public string AlertaEntrega => SemaforoEntrega.Calcular(FechaComprometida,false).Texto;
            public string ColorEntrega => SemaforoEntrega.Calcular(FechaComprometida,false).Color;
            public string numero => Operacion.Folio;
            public string solicitante => Operacion.Solicita;
            public string quien_recibio => Operacion.Recibio;
            public string nombre_trabajo => Operacion.Trabajo;
            public int? cantidad => Operacion.Cantidad;
            public string Cliente => Operacion.Cliente;
            public string Responsable => Operacion.Responsable;
            public string Estado => Operacion.Estado;
            public string notas => Operacion.Notas==""?Anterior?.notas:Operacion.Notas;
            public string fecha_inicio => Operacion.Inicio?.ToString("dd/MM/yyyy")??(Operacion.Version==null?Anterior?.fecha_inicio:null);
            public string hora_inicio => Operacion.Inicio?.ToString("HH:mm:ss")??(Operacion.Version==null?Anterior?.hora_inicio:null);
            public string fecha_fin => Operacion.Fin?.ToString("dd/MM/yyyy")??(Operacion.Version==null?Anterior?.fecha_fin:null);
            public string hora_fin => Operacion.Fin?.ToString("HH:mm:ss")??(Operacion.Version==null?Anterior?.hora_fin:null);
        }
    }
}
