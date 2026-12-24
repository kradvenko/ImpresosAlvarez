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

    public sealed class MarcaSeguimientoConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            string.Equals((value as string)?.Trim(), "SI", StringComparison.OrdinalIgnoreCase);

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            Binding.DoNothing;
    }

    public partial class SeguimientoOrdenes : Window
    {
        List<Ordenes> ListaOrdenes;
        private string areaConsulta;
        private double? folioConsulta;
        private int? clienteConsulta;
        private readonly System.Windows.Threading.DispatcherTimer refrescoOrdenes=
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
            if(TallerOperativo.Gestion(CurrentUser))
            {
                btnMaquila.Visibility=Visibility.Visible;
                Loaded+=(s,e)=>ActualizarMaquila();
                refrescoOrdenes.Tick+=(s,e)=>ActualizarMaquila();
            }
            refrescoOrdenes.Tick += (origen,args) => { ActualizarListaOperativa(); CargarHistorial(); ActualizarRepartoVisible(); };
            Loaded += (origen, args) =>
            {
                FlujoDisenoPruebas.OrdenesActualizadas += ActualizarHistorialAlCambiar;
                refrescoOrdenes.Start();
            };
            Closed += (origen, args) =>
            {
                FlujoDisenoPruebas.OrdenesActualizadas -= ActualizarHistorialAlCambiar;
                refrescoOrdenes.Stop();
            };
        }

        private void ActualizarHistorialAlCambiar(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsLoaded) return;
                ActualizarListaOperativa();
                CargarHistorial();
                ActualizarRepartoVisible();
            }));
        }

        private sealed class FechaOrden
        {
            public int Id { get; set; }
            public string Entrega { get; set; }
        }

        private void ConsultarLista(bool conservarSeleccion)
        {
            int? seleccion=conservarSeleccion ? OrdenElegida?.id_orden : null;
            using(var db=new ImpresosBDEntities())
            {
                IQueryable<Ordenes> consulta=db.Ordenes.AsNoTracking();
                if(folioConsulta.HasValue) consulta=consulta.Where(o=>o.numero==folioConsulta.Value);
                else if(clienteConsulta.HasValue) consulta=consulta.Where(o=>o.id_cliente==clienteConsulta.Value);
                else if(areaConsulta!=null) consulta=consulta.Where(o=>o.estado==areaConsulta);
                else return;
                // Una sola lectura de fechas; misma preferencia que la ficha de Seguimiento.
                const string sql=@"SELECT o.id_orden AS Id,COALESCE(NULLIF(LTRIM(RTRIM(propia.fecha_entrega)),N''), historica.fecha_entrega) AS Entrega
FROM dbo.Ordenes o
LEFT JOIN dbo.FlujoDisenoPruebas f ON f.id_orden=o.id_orden
LEFT JOIN dbo.Bitacora propia ON propia.id_bitacora=f.id_bitacora
OUTER APPLY (SELECT TOP(1) b.fecha_entrega FROM dbo.Bitacora b WHERE b.id_orden=o.id_orden
 AND NULLIF(LTRIM(RTRIM(b.fecha_entrega)),N'') IS NOT NULL ORDER BY b.id_bitacora DESC) historica
WHERE (@folio IS NOT NULL AND o.numero=@folio)
 OR (@folio IS NULL AND @cliente IS NOT NULL AND o.id_cliente=@cliente)
 OR (@folio IS NULL AND @cliente IS NULL AND o.estado=@area);";
                var fechas=db.Database.SqlQuery<FechaOrden>(sql,
                    new System.Data.SqlClient.SqlParameter("@folio",System.Data.SqlDbType.Float){Value=(object)folioConsulta??DBNull.Value},
                    new System.Data.SqlClient.SqlParameter("@cliente",System.Data.SqlDbType.Int){Value=(object)clienteConsulta??DBNull.Value},
                    new System.Data.SqlClient.SqlParameter("@area",System.Data.SqlDbType.NVarChar,30){Value=(object)areaConsulta??DBNull.Value})
                    .ToDictionary(f=>f.Id,f=>FlujoDisenoPruebas.LeerFecha(f.Entrega));
                ListaOrdenes=SemaforoEntrega.Ordenar(consulta.ToList(),o=>fechas.TryGetValue(o.id_orden,out var fecha)?fecha:null,
                    o=>SemaforoEntrega.EsUrgente(o.prioridad),o=>o.id_orden).ToList();
            }
            if(conservarSeleccion && dgOrdenes.ItemsSource is ICollection<Ordenes> anterior &&
                anterior.Select(o=>o.id_orden).SequenceEqual(ListaOrdenes.Select(o=>o.id_orden))) return;
            dgOrdenes.ItemsSource=ListaOrdenes;
            dgOrdenes.SelectedItem=ListaOrdenes.FirstOrDefault(o=>o.id_orden==seleccion);
        }

        private void Maquila_Click(object sender,RoutedEventArgs e)
        {
            try
            {
                new MaquilaOrden(CurrentUser,OrdenElegida?.id_orden){Owner=this}.ShowDialog();
                ActualizarMaquila();
            }
            catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message);}
        }

        private bool consultandoMaquila;
        private async void ActualizarMaquila()
        {
            if(consultandoMaquila || !IsVisible)return;
            consultandoMaquila=true;
            try
            {
                var avisos=await System.Threading.Tasks.Task.Run(()=>MaquilaOrden.Vencidas());
                btnMaquila.Content=avisos.Count==0?"Maquila":"Maquila · "+avisos.Count;
                btnMaquila.Foreground=avisos.Count==0?System.Windows.Media.Brushes.Black:System.Windows.Media.Brushes.DarkRed;
                btnMaquila.ToolTip=avisos.Count==0?"Control interno de proveedores":string.Join(Environment.NewLine,avisos.Take(10));
            }
            catch(Exception ex){btnMaquila.Content="Maquila · ?";btnMaquila.ToolTip=ex.GetBaseException().Message;}
            finally{consultandoMaquila=false;}
        }

        private void ActualizarListaOperativa()
        {
            if (!IsLoaded || (!folioConsulta.HasValue && !clienteConsulta.HasValue && (areaConsulta==null || areaConsulta=="ENTREGADO"))) return;
            try { ConsultarLista(true); }
            catch(Exception){ dgOrdenes.ToolTip="No se pudo actualizar la lista. Se conserva la consulta anterior."; }
        }

        private void CargarHistorial()
        {
            var tablas=new[]{dgDiseno,dgImpresion,dgMili,dgTerminado,dgPorEntregar,dgEntrega};
            if (OrdenElegida==null)
            {
                foreach (var tabla in tablas){tabla.ItemsSource=null;tabla.ToolTip=null;}
                return;
            }
            try
            {
                var h=HistorialSeguimiento.Leer(OrdenElegida.id_orden);
                EntregaNormal.Text = EntregaLona.Text = h.FechaEntrega?.ToString("dd/MM/yyyy") ?? "Sin fecha";
                var listas=new[]{h.Diseno,h.Impresion,h.Mili,h.Terminado,h.PorEntregar,h.Entrega};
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
                tabla==dgMili?"Mili":tabla==dgTerminado?"Terminado":tabla==dgPorEntregar?"Por entregar":"Entregado";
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
            if (dgOrdenes == null || !((cbAreas.SelectedItem as ComboBoxItem)?.Tag is string area)) return;
            areaConsulta=area;
            folioConsulta=null;
            clienteConsulta=null;
            ConsultarLista(false);
        }

        private void dgOrdenes_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            OrdenElegida = dgOrdenes.SelectedItem as Ordenes;
            if (btnTipoDiseno != null) btnTipoDiseno.IsEnabled = OrdenElegida != null && ClasificacionDiseno.PuedeCorregir(CurrentUser);
            if (OrdenElegida == null)
            {
                FichaLona.Visibility=Visibility.Collapsed;
                FichaNormal.Visibility=Visibility.Visible;
                DatosLona.DataContext = null;
                CargarHistorial();
                return;
            }

            {
                String Cliente;

                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    Cliente = dbContext.Clientes.Where(C => C.id_cliente == OrdenElegida.id_cliente).First().nombre;
                    MostrarFichaLona(OrdenElegida, Cliente, dbContext);
                }

                tbNombreCliente.Text = Cliente;
                tbTrabajo.Text = OrdenElegida.nombre_trabajo;
                tbFechaSolicito.Text = OrdenElegida.fecha_solicita;
                tbHoraSolicito.Text = OrdenElegida.hora_solicita;
                tbRecibio.Text = OrdenElegida.quien_recibio;
                tbCantidad.Text = FormatoOrden.Unidades(OrdenElegida.cantidad);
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
                tbTotal.Text = FormatoOrden.Dinero(OrdenElegida.total);
                tbAnticipo.Text = FormatoOrden.Dinero(OrdenElegida.anticipo);
                tbCostoAnterior.Text = FormatoOrden.Dinero(OrdenElegida.costo_anterior);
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

        private void MostrarFichaLona(Ordenes orden, string cliente, ImpresosBDEntities db)
        {
            bool lona=FlujoDisenoPruebas.EsLona(orden);
            FichaNormal.Visibility=lona?Visibility.Collapsed:Visibility.Visible;
            FichaLona.Visibility=lona?Visibility.Visible:Visibility.Collapsed;
            DatosLona.DataContext = lona ? orden : null;
            if(!lona)return;
            ClienteLona.Text = cliente ?? "";
            var detalle = DetalleLona.Leer(db, orden);
            CorreoLona.Text = detalle.Correo ?? "";
            SeccionLona.Visibility = TituloLona.Visibility = detalle.Lona ? Visibility.Visible : Visibility.Collapsed;
            SeccionVinil.Visibility = TituloVinil.Visibility = detalle.Vinil ? Visibility.Visible : Visibility.Collapsed;
            SeccionOtro.Visibility = detalle.Otro ? Visibility.Visible : Visibility.Collapsed;
            SeguimientoMedidaOtro.Text = detalle.MedidaOtro ?? "";
            SeguimientoObsOtro.Text = detalle.ObservacionesOtro ?? "";
            SeguimientoOtrosVinil.Text = detalle.OtrosVinil ?? "";
            EntregaLona.Text = FlujoDisenoPruebas.LeerFecha(FlujoDisenoPruebas.EntregaGuardada(db,orden.id_orden))?.ToString("dd/MM/yyyy") ?? "Sin fecha";
            ImportesLona.Visibility = CurrentUser?.tipo == "ADMIN" || CurrentUser?.tipo == "RECEPCION"
                ? Visibility.Visible : Visibility.Collapsed;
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

                    folioConsulta=NumeroOrden;
                    clienteConsulta=null;
                    ConsultarLista(false);
                }
            }
        }

        private void tbClientes_SelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (tbClientes.SelectedItem != null)
            {
                Clientes ClienteElegido = (Clientes)tbClientes.SelectedItem;
                clienteConsulta=ClienteElegido.id_cliente;
                folioConsulta=null;
                ConsultarLista(false);
            }
        }


        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                ListaClientes = dbContext.Clientes.ToList();
                tbClientes.AutoCompleteSource = ListaClientes;

                cbPersonaEntrega.DisplayMemberPath = "nombre";
                cbPersonaEntrega.SelectedValuePath = "id_usuario";
                ActualizarPersonasQueEntregan();
            }

            FacturasNotas = new List<FacturaNota>();
            if (cbAreas.SelectedIndex < 0) cbAreas.SelectedIndex = 0;
            if(double.TryParse(FolioInicial,out double folio))
            {
                folioConsulta=folio;
                clienteConsulta=null;
                ConsultarLista(false);
                tbNumeroOrden.Text=FolioInicial;
                if(dgOrdenes.Items.Count==1)dgOrdenes.SelectedIndex=0;
            }
        }

        private void btnEnviarDiseno_Click(object sender, RoutedEventArgs e) =>
            AtenderTransferencia(string.Equals(OrdenElegida?.tipo_orden, "LONA/VINIL", StringComparison.OrdinalIgnoreCase) ? "PLOTTER" : "DISEÑO");
        private void EnviarDisenoGrafico_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("DISEÑO");
        private void EnviarPlotter_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("PLOTTER");
        private void EnviarRecepcion_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("RECEPCION");

        private void TrasladarAdministrativamente(string destino)
        {
            if (!FlujoDisenoPruebas.TransferirRecepcion(OrdenElegida, CurrentUser, destino))
                throw new InvalidOperationException("El folio cambió de estado, ya está en ese destino o debe reactivarse.");
            OrdenElegida.estado = destino == "PLOTTER" ? "DISEÑO" : destino;
            FlujoDisenoPruebas.NotificarCambio();
            VerificarEstadoOrden();
            CargarHistorial();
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
                (fila?.Operativa == true && CurrentUser.tipo == "DISEÑO" && (fila.ResponsableId.HasValue ? fila.ResponsableId!=CurrentUser.id_usuario : Login.ActorDeDiseno(CurrentUser)!=fila.Responsable)) || !AccesosAreaDesarrollo.Vigente(CurrentUser))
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
            if (!AccesosAreaDesarrollo.EsSesionCompartida(CurrentUser) &&
                (CurrentUser.tipo == "IMPRESION" || etapa == "MILI" && CurrentUser.tipo == "TALLER") && fila.ResponsableId != CurrentUser.id_usuario)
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
            bool elegir=orden.estado=="IMPRESION" || orden.estado=="MILI" || orden.estado=="DISEÑO";
            string obligatorio=elegir?null:
                redirigirOriginal || orden.estado=="RECEPCION" && pedido!=null?pedido:FlujoDisenoPruebas.SiguienteProceso(orden,registrado);
            string[] permitidos=redirigirOriginal && !FlujoDisenoPruebas.EsPlotter(orden)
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

            var opciones = permitidos.Where(d => pedido == null || pedido == d)
                .Select(d => new KeyValuePair<string,string>(NombreDestino(d), d)).ToList();
            var rutas=new ComboBox{Name="RutaSiguiente",ItemsSource=opciones,DisplayMemberPath="Key",Margin=new Thickness(0,4,0,6)};
            if(obligatorio==null)
            {
                panel.Children.Add(new TextBlock{Text="Selecciona el destino inmediato."});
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
                aviso.Text=siguiente==null?"Selecciona un destino.":"Siguiente proceso autorizado: "+NombreDestino(siguiente)+".";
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

        private static string NombreDestino(string destino)
        {
            switch (destino)
            {
                case "DISEÑO": return "Diseño gráfico";
                case "PLOTTER": return "Plotter";
                case "IMPRESION": return "Impresión";
                case "MILI": return "Mili";
                case "TERMINADO": return "Terminado";
                case "RECEPCION": return "Recepción";
                case "POR ENTREGAR": return "Por entregar";
                default: return destino;
            }
        }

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
                if(origen==destino && (origen!="DISEÑO" || !FlujoDisenoPruebas.EsPlotter(OrdenElegida))){MessageBox.Show("El folio ya se encuentra en "+NombreDestino(destino)+".","Seguimiento de Órdenes");return;}
                if (ClasificacionDiseno.PuedeCorregir(CurrentUser))
                {
                    if (MessageBox.Show(this, "¿Enviar el folio a " + NombreDestino(destino) + "?", "Seguimiento de Órdenes", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                        TrasladarAdministrativamente(destino);
                    return;
                }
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
        private void btnEnviarMili_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("MILI");
        private void btnEnviarTerminado_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("TERMINADO");
        private void btnEnviarPorEntregar_Click(object sender, RoutedEventArgs e) => AtenderTransferencia("POR ENTREGAR");

        private void btnEnviarEntrega_Click(object sender, RoutedEventArgs e)
        {
            if (!ClasificacionDiseno.PuedeCorregir(CurrentUser) || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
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
                ActualizarPersonasQueEntregan();
                gEntrega.Visibility = Visibility.Visible;
            }
        }

        private void VerificarEstadoOrden()
        {
            string estado = OrdenElegida?.estado;
            imgDiseno.Visibility = estado=="DISEÑO" ? Visibility.Visible : Visibility.Hidden;
            imgImpresion.Visibility = estado=="IMPRESION" ? Visibility.Visible : Visibility.Hidden;
            imgMili.Visibility = estado=="MILI" ? Visibility.Visible : Visibility.Hidden;
            imgTerminado.Visibility = estado=="TERMINADO" ? Visibility.Visible : Visibility.Hidden;
            imgPorEntregar.Visibility = estado=="POR ENTREGAR" ? Visibility.Visible : Visibility.Hidden;
            imgEntrega.Visibility = estado=="ENTREGADO" ? Visibility.Visible : Visibility.Hidden;
            bool operativa = estado != null && estado != "ENTREGADO" && estado != "CANCELADA";
            bool administrativa = operativa && ClasificacionDiseno.PuedeCorregir(CurrentUser);
            btnEnviarDiseno.IsEnabled = administrativa;
            var permitidos = operativa && !administrativa && ProduccionDesarrollo.PuedeTransferir(CurrentUser, estado)
                ? FlujoDisenoPruebas.DestinosPermitidos(OrdenElegida) : Array.Empty<string>();
            btnEnviarImpresion.IsEnabled = administrativa || permitidos.Contains("IMPRESION");
            btnEnviarMili.IsEnabled = administrativa || permitidos.Contains("MILI");
            btnEnviarTerminado.IsEnabled = administrativa || permitidos.Contains("TERMINADO");
            btnEnviarPorEntregar.IsEnabled = administrativa || permitidos.Contains("POR ENTREGAR");
        }

        private void btnCancelarEntregar_Click(object sender, RoutedEventArgs e)
        {
            gEntrega.Visibility = Visibility.Hidden;
        }

        private void ActualizarRepartoVisible()
        {
            if (!IsLoaded || gEntrega.Visibility!=Visibility.Visible) return;
            try { ActualizarPersonasQueEntregan(); }
            catch (Exception) { UsuariosEntrega=null; cbPersonaEntrega.ItemsSource=null; }
        }

        private void ActualizarPersonasQueEntregan()
        {
            var seleccionado = cbPersonaEntrega.SelectedValue;
            var vigentes = AccesosAreaDesarrollo.PersonasQueEntregan()
                .Select(p=>new Usuarios { id_usuario=p.Id, nombre=p.Nombre }).ToList();
            if (UsuariosEntrega!=null && UsuariosEntrega.Select(u=>new {u.id_usuario,u.nombre})
                .SequenceEqual(vigentes.Select(u=>new {u.id_usuario,u.nombre}))) return;
            UsuariosEntrega=vigentes;
            cbPersonaEntrega.ItemsSource = UsuariosEntrega;
            cbPersonaEntrega.SelectedValue = seleccionado;
        }

        private void btnEntregar_Click(object sender, RoutedEventArgs e)
        {
            if (!ClasificacionDiseno.PuedeCorregir(CurrentUser) || !AccesosAreaDesarrollo.Vigente(CurrentUser)) return;
            if (OrdenElegida == null || (OrdenElegida.estado == "ENTREGADO" || OrdenElegida.estado == "CANCELADA") ||
                (OrdenElegida.estado != "POR ENTREGAR" && FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))) return;
            if(!(cbPersonaEntrega.SelectedItem is Usuarios responsable))
            {
                MessageBox.Show(this,"Selecciona un colaborador autorizado.","Entrega");
                return;
            }
            if(!AccesosAreaDesarrollo.PersonasQueEntregan().Any(p=>p.Id==responsable.id_usuario))
            {
                MessageBox.Show(this,"El colaborador ya no está autorizado para entregar.","Entrega");
                return;
            }
            if (FlujoDisenoPruebas.TieneFlujo(OrdenElegida.id_orden))
            {
                try
                {
                    using (var db = new ImpresosBDEntities())
                    using (var tx = db.Database.BeginTransaction())
                    {
                        AccesosAreaDesarrollo.ExigirReparto(db,responsable.id_usuario);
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
                try
                {
                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    using (var tx = dbContext.Database.BeginTransaction())
                    {
                        AccesosAreaDesarrollo.ExigirReparto(dbContext,responsable.id_usuario);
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
                        tx.Commit();

                        FlujoDisenoPruebas.NotificarCambio();
                        OrdenElegida.estado = "ENTREGADO";
                        OrdenElegida.fecha_entregado = DateTime.Now.Date.ToShortDateString();

                        VerificarEstadoOrden();

                        CargarHistorial();

                        gEntrega.Visibility = Visibility.Hidden;
                    }
                }
                catch(Exception ex) { MessageBox.Show(ex.GetBaseException().Message,"Seguimiento de Órdenes"); }
            }
        }
    }
}
