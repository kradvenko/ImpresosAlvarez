using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ImpresosAlvarez
{
    internal sealed class TableroSupervision : Window
    {
        private const string Azul="#092D57", Fondo="#EDF3FA", Tinta="#102843", Blanco="#FFFFFF";
        private readonly string area;
        private readonly TextBlock conexion, reloj;
        private readonly ComboBox periodo=new ComboBox{ItemsSource=new[]{"Hoy","Semana","Mes","Año"},SelectedIndex=0};
        private readonly UniformGridHost metricas=new UniformGridHost();
        private readonly Grid contenido=new Grid();
        private readonly DispatcherTimer consulta=new DispatcherTimer{Interval=TimeSpan.FromSeconds(Ajuste("ActualizacionSegundos",15,5))};
        private readonly DispatcherTimer giro=new DispatcherTimer{Interval=TimeSpan.FromSeconds(Ajuste("PaginacionSegundos",12,4))};
        private readonly DispatcherTimer marca=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        private Datos datos;
        private int pagina;
        private bool cargando,cerrado,tv,cobrando,recargaPendiente;
        private bool privado=ConfigurationManager.AppSettings["TV.RecepcionPublica"]!="false";
        private DateTime? ultimaActualizacion;
        private DateTime siguienteCobranza;
        private Cobros cobros;
        private List<EvidenciaProductiva.Trabajo> detalleDiario = new List<EvidenciaProductiva.Trabajo>();
        private DateTime proximaDetalle;
        private bool leyendoDetalle;
        private readonly Func<string,int,Datos> leer;
        private static readonly int umbral=Ajuste("DiasHabilesAviso",2,0);
        private static readonly Dictionary<string,int> estancamiento=CargarLimites();
        private static readonly HashSet<DateTime> feriados=new HashSet<DateTime>(
            (ConfigurationManager.AppSettings["TV.Feriados"]??"").Split(';')
            .Select(x=>FechaIso(x.Trim())).Where(x=>x.HasValue).Select(x=>x.Value));
        private static DateTime? FechaIso(string fecha)=>DateTime.TryParseExact(fecha,"yyyy-MM-dd",
            CultureInfo.InvariantCulture,DateTimeStyles.None,out var d)?d:(DateTime?)null;
        private static int Ajuste(string clave,int defecto,int minimo)=>
            int.TryParse(ConfigurationManager.AppSettings["TV."+clave],out var n)&&n>=minimo?n:defecto;
        private static Dictionary<string,int> CargarLimites()
        {
            var limites=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var conf in (ConfigurationManager.AppSettings["TV.HorasSinMovimiento"]??"").Split(';'))
            {
                var par=conf.Split('=');
                if(par.Length==2 && int.TryParse(par[1],out var horas) && horas>0)limites[par[0].Trim()]=horas;
            }
            return limites;
        }
        private static SemaforoEntrega Plazo(DateTime? fecha,bool finalizada=false)=>SemaforoEntrega.Calcular(fecha,finalizada,umbral,feriados);
        private string alertaConexion="Conectando…";

        private static Brush Color(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex);
        private static TextBlock Texto(string texto,int tam,string color= Tinta,bool fuerte=false) =>
            new TextBlock{Text=texto,FontSize=tam,Foreground=Color(color),FontWeight=fuerte?FontWeights.Bold:FontWeights.Normal};
        private static Border FondoPanel(string color,int radio=12) =>
            new Border{Background=Color(color),CornerRadius=new CornerRadius(radio),ClipToBounds=true};

        private readonly bool verFinanzas;

        internal TableroSupervision(string area, bool verFinanzas = false)
            : this(area, (seleccion, periodo) => Consultar(seleccion, periodo, verFinanzas))
        {
            this.verFinanzas = verFinanzas;
        }
        private TableroSupervision(string area,Func<string,int,Datos> leer)
        {
            this.area=area;this.leer=leer;
            string nombre=area=="RECEPCION"?"Recepción":area=="IMPRESION"?"Impresión":area=="DISEÑO"?"Diseño":"Terminado";
            Title=nombre+" · Tablero de supervisión"+(EntornoAprobado.EsAislado?" · ENTORNO DE PRUEBAS":"");
            Width=1240;Height=730;MinWidth=620;MinHeight=390;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Background=Color(Azul);
            FontFamily=new FontFamily("Segoe UI");
            var lienzo=new DockPanel{Width=1600,Height=900,Background=Color(Fondo)};
            Content=new Viewbox{Stretch=Stretch.Uniform,Child=lienzo};

            var encabezado=new DockPanel{Background=Color(Azul),Height=96,LastChildFill=true};
            DockPanel.SetDock(encabezado,Dock.Top);lienzo.Children.Add(encabezado);
            var logo=FondoPanel(Blanco,8);logo.Margin=new Thickness(18,12,14,12);logo.Width=170;
            logo.Child=new Image{Stretch=Stretch.Uniform,Margin=new Thickness(7),
                Source=new BitmapImage(new Uri("pack://application:,,,/ImpresosAlvarez;component/Imagenes/Imagen1.jpg",UriKind.Absolute))};
            DockPanel.SetDock(logo,Dock.Left);encabezado.Children.Add(logo);
            var derecha=new StackPanel{Margin=new Thickness(20,12,26,0)};
            conexion=Texto(alertaConexion,23,"#93E5BD",true);
            reloj=Texto("",19,Blanco,true);
            derecha.Children.Add(conexion);derecha.Children.Add(reloj);
            DockPanel.SetDock(derecha,Dock.Right);encabezado.Children.Add(derecha);
            var cabecera=new StackPanel{Margin=new Thickness(0,7,0,0)};
            cabecera.Children.Add(Texto("ÁREA DE "+nombre.ToUpper(),42,Blanco,true));
            cabecera.Children.Add(Texto("Impresos Álvarez · "+(area=="RECEPCION"?"Pedidos y entregas":area=="DISEÑO"?"Diseño gráfico y Plotter":area=="IMPRESION"?"Seguimiento del taller":"Acabados y productividad"),21,"#B8DBFA"));
            var icono=Texto(area=="RECEPCION"?"☎":area=="DISEÑO"?"✎":area=="IMPRESION"?"⎙":"▤",54,Blanco,true);
            icono.Margin=new Thickness(8,4,17,0);
            DockPanel.SetDock(icono,Dock.Left);encabezado.Children.Add(icono);
            encabezado.Children.Add(cabecera);

            metricas.Margin=new Thickness(13,10,13,6);metricas.Height=99;
            DockPanel.SetDock(metricas,Dock.Top);lienzo.Children.Add(metricas);
            var leyenda=new DockPanel{Background=Color(Azul),Height=45};
            var modo=new Button{Content="Pantalla completa · F11",Margin=new Thickness(9,5,14,5),Padding=new Thickness(10,0,10,0)};
            modo.Click+=(s,e)=>Pantalla();
            DockPanel.SetDock(modo,Dock.Right);leyenda.Children.Add(modo);
            var marcas=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(14,8,0,0)};
            foreach(var indicador in new[]{("En tiempo","#7CE1A7"),("Por vencer","#FFDC6E"),("Hoy","#FFA45E"),("Vencida","#FF8C9C"),("Sin fecha","#CBD4E0")})
            {
                var t=Texto("● "+indicador.Item1,20,indicador.Item2,true);
                t.Margin=new Thickness(0,0,25,0);marcas.Children.Add(t);
            }
            if(area=="TERMINADO")
            {
                periodo.Margin=new Thickness(6,5,5,5);
                periodo.ToolTip="Periodo de productividad";
                periodo.SelectionChanged+=async(s,e)=>await Cargar();
                DockPanel.SetDock(periodo,Dock.Right);leyenda.Children.Add(periodo);
            }
            if(area=="RECEPCION")
            {
                var privacidad=new CheckBox{Content="Privacidad TV",IsChecked=privado,Foreground=Brushes.White,
                    FontSize=17,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,10,0),
                    ToolTip="Oculta nombres de clientes, trabajos y folios de cobro."};
                privacidad.Checked+=(s,e)=>CambiarPrivacidad(true);
                privacidad.Unchecked+=(s,e)=>CambiarPrivacidad(false);
                DockPanel.SetDock(privacidad,Dock.Right);leyenda.Children.Add(privacidad);
            }
            leyenda.Children.Add(marcas);
            DockPanel.SetDock(leyenda,Dock.Bottom);lienzo.Children.Add(leyenda);
            contenido.Margin=new Thickness(13,4,13,8);lienzo.Children.Add(contenido);
            Loaded+=async(s,e)=>{ActualizarReloj();marca.Start();giro.Start();consulta.Start();await Cargar();};
            Closed+=(s,e)=>{cerrado=true;marca.Stop();giro.Stop();consulta.Stop();FlujoDisenoPruebas.OrdenesActualizadas-=Cambio;};
            FlujoDisenoPruebas.OrdenesActualizadas+=Cambio;
            consulta.Tick+=async(s,e)=>{if(!cargando)await Cargar();};
            StateChanged+=async(s,e)=>{if(WindowState!=WindowState.Minimized)await Cargar();};
            marca.Tick+=(s,e)=>ActualizarReloj();
            giro.Tick+=(s,e)=>{if(datos!=null && WindowState!=WindowState.Minimized){pagina++;Pintar();}};
            PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F11 || (tv && e.Key==Key.Escape)){Pantalla();e.Handled=true;}};
        }

        private void Pantalla()
        {
            tv=!tv;WindowState=WindowState.Normal;
            WindowStyle=tv?WindowStyle.None:WindowStyle.SingleBorderWindow;
            if(tv)WindowState=WindowState.Maximized;
        }
        private void ActualizarReloj()
        {
            reloj.Text=DateTime.Now.ToString("ddd dd/MM/yyyy · HH:mm:ss");
            conexion.Text=alertaConexion+(ultimaActualizacion.HasValue?" · "+ultimaActualizacion.Value.ToString("HH:mm:ss"):"");
        }
        private void Cambio(object sender,EventArgs args)=>Dispatcher.BeginInvoke(new Action(async()=>await Cargar()));

        private async Task Cargar()
        {
            if(cerrado || !IsLoaded || WindowState==WindowState.Minimized)return;
            if(cargando){recargaPendiente=true;return;}
            cargando=true;
            try
            {
                int seleccionado=periodo.SelectedIndex;
                var nuevo=await Task.Run(()=>leer(area,seleccionado));
                if(cerrado || recargaPendiente || WindowState==WindowState.Minimized)return;
                datos=nuevo;ultimaActualizacion=DateTime.Now;alertaConexion="● EN VIVO · SQL";
                conexion.Foreground=Color("#93E5BD");conexion.ToolTip=null;
                Pintar();
                if(area=="RECEPCION"&&verFinanzas&&!cobrando&&DateTime.UtcNow>=siguienteCobranza)_=CargarCobros();
                if (!leyendoDetalle && DateTime.UtcNow >= proximaDetalle) _ = CargarDetalleDiario();
            }
            catch(Exception ex)
            {
                conexion.ToolTip=ex.GetBaseException().Message;
                alertaConexion=ultimaActualizacion.HasValue?"● SIN CONEXIÓN · Última lectura":"● SIN CONEXIÓN";
                conexion.Foreground=Color("#FF9CAC");
            }
            finally
            {
                cargando=false;
                if(!cerrado)ActualizarReloj();
                if(recargaPendiente)
                {
                    recargaPendiente=false;
                    await Cargar();
                }
            }
        }

        private async Task CargarDetalleDiario()
        {
            leyendoDetalle = true;
            proximaDetalle = DateTime.UtcNow.AddMinutes(1);
            try
            {
                var hoy = DateTime.Today;
                var lectura = await Task.Run(() =>
                {
                    using (var db = new ImpresosBDEntities()) return EvidenciaProductiva.Leer(db, hoy, hoy.AddDays(1), area);
                });
                if (cerrado) return;
                detalleDiario = lectura;
                if (WindowState != WindowState.Minimized && datos != null) Pintar();
            }
            catch (Exception ex)
            {
                if (!cerrado) conexion.ToolTip = "Detalle diario: " + ex.GetBaseException().Message;
            }
            finally { leyendoDetalle = false; }
        }

        private void CambiarPrivacidad(bool valor)
        {
            privado=valor;
            if(datos!=null)Pintar();
        }

        private async Task CargarCobros()
        {
            cobrando=true;
            try
            {
                var resultado=await Task.Run(ConsultarCobros);
                if(cerrado)return;
                cobros=resultado;
                siguienteCobranza=DateTime.UtcNow.AddMinutes(2);
                Pintar();
            }
            catch
            {
                if(cobros==null)cobros=new Cobros{Error=true};else cobros.Error=true;
                siguienteCobranza=DateTime.UtcNow.AddSeconds(30);
                if(!cerrado)Pintar();
            }
            finally{cobrando=false;}
        }

        private static Cobros ConsultarCobros()
        {
            var resultado=new Cobros();
            var notas=ConsultaCobranza.CargarNotas().Filas.Where(d=>d.Saldo>0).ToList();
            resultado.TotalNotas=notas.Count;
            resultado.Documentos=notas.OrderBy(d=>d.Vencimiento??DateTime.MaxValue)
                .ThenBy(d=>d.Fecha??DateTime.MaxValue).ToList();
            using(var db=new ImpresosBDEntities())
            {
                resultado.ConceptosNota=db.DetalleNota.AsNoTracking().Where(x=>x.descripcion!=null&&
                    db.Notas.Any(n=>n.id_nota==x.id_nota&&n.estado=="ACTIVO"&&n.pagada=="NO"))
                    .GroupBy(x=>x.id_nota).Select(g=>new{Id=g.Key,Concepto=g.OrderBy(x=>x.id_detallenota).Select(x=>x.descripcion).FirstOrDefault()})
                    .ToDictionary(x=>x.Id,x=>x.Concepto);
            }
            return resultado;
        }


        private static Datos Consultar(string area,int periodo,bool verFinanzas)
        {
            if(area=="RECEPCION")return ConsultarRecepcion(verFinanzas);
            var datos=new Datos();
            if(area=="DISEÑO")
            {
                datos.Disenadores=FlujoDisenoPruebas.DisenadoresAsignables();
                var ordenes=FlujoDisenoPruebas.CargarDiseno();
                foreach(var f in ordenes)
                {
                    if(f.Departamento=="DISEÑO")
                        datos.Activas.Add(new Trabajo{Id=f.Id,Folio=f.Numero,Nombre=f.Trabajo,Cliente=f.Cliente,Responsable=f.Responsable,Cantidad=f.Cantidad,
                            Inicio=f.Inicio,Estado=f.Estado,                            Tipo=f.TipoDiseno,Fecha=f.Entrega,Prioridad=f.Prioridad,Origen=f.Area,Ingreso=f.Ingreso,
                            Movimiento=f.Inicio??f.Asignada??f.Ingreso,Bloqueo=f.EsperaAutorizacion?"Autorización del cliente":null});
                    if(f.DiaFin==DateTime.Today)
                        datos.Cerradas.Add(new Trabajo{Id=f.Id,Folio=f.Numero,Nombre=f.Trabajo,Tipo=f.TipoDiseno,Origen=f.Area,Responsable=f.Responsable,Inicio=f.Inicio,Fin=f.Fin,Fecha=f.Entrega});
                }
                var hoy=DateTime.Today;
                datos.Medicion=ClasificacionDiseno.Movimientos("Diseño",hoy,hoy.AddDays(1))
                    .Concat(ClasificacionDiseno.Movimientos("Plotter",hoy,hoy.AddDays(1)))
                    .Where(m=>m.Fin.HasValue).GroupBy(m=>m.Id).Select(g=>g.Last()).ToList();
                var cierres=datos.Medicion.ToDictionary(x=>x.Id);
                foreach(var o in datos.Cerradas)
                    if(cierres.TryGetValue(o.Id,out var m))o.Fecha=m.Entrega;
                AplicarBloqueos(datos.Activas,"DISEÑO");
                return datos;
            }
            var filas=ProduccionDesarrollo.Consultar(area);
            var personal=ProduccionDesarrollo.Personal(area).ToLookup(p=>p.Id);
            datos.Personal=personal.SelectMany(g=>g).Select(p=>p.Nombre).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(area=="IMPRESION")datos.Supervisor=AccesosAreaDesarrollo.Personal("MELE").SingleOrDefault()?.Nombre;
            Dictionary<int,EtapaAnterior> anteriores;
            using(var db=new ImpresosBDEntities())
            {
                string tabla=area=="IMPRESION"?"Impresion":"Terminado";
                string pk=area=="IMPRESION"?"id_impresion":"id_terminado";
                anteriores=db.Database.SqlQuery<EtapaAnterior>(@"
SELECT o.id_orden AS Id,COALESCE(p.alias,u.nombre) AS Responsable,h.fecha_inicio AS Inicio,h.fecha_fin AS Fin
FROM dbo.Ordenes o
CROSS APPLY(SELECT TOP(1) x.id_usuario,x.fecha_inicio,x.fecha_fin FROM dbo."+tabla+@" x
 WHERE x.id_orden=o.id_orden ORDER BY x."+pk+$@" DESC) h
LEFT JOIN dbo.Usuarios u ON u.id_usuario=h.id_usuario LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} p ON p.id_usuario=h.id_usuario
WHERE o.estado=@p0 AND NOT EXISTS(SELECT 1 FROM dbo.TrabajoProduccionPruebas w WHERE w.id_orden=o.id_orden AND w.area=@p0);",area)
                    .ToDictionary(o=>o.Id);
            }
            foreach(var f in filas)
            {
                var orden=new Trabajo{Id=f.Id,Folio=f.Folio,Nombre=f.Trabajo,Cliente=f.Cliente,Cantidad=f.Cantidad,Responsable=f.ResponsableId.HasValue ? personal[f.ResponsableId.Value].FirstOrDefault()?.Nombre ?? f.Responsable : f.Responsable,Fecha=f.FechaEntrega,
                    Origen=f.Origen,Estado=f.Estado,Inicio=f.Inicio,Fin=f.Fin,Ingreso=f.Ingreso,Prioridad=f.Prioridad,Maquina=f.Maquina,Movimiento=f.Fin??f.Inicio??f.Ingreso};
                if(anteriores.TryGetValue(f.Id,out var anterior))
                {
                    orden.Inicio=FlujoDisenoPruebas.LeerFecha(anterior.Inicio);
                    orden.Fin=FlujoDisenoPruebas.LeerFecha(anterior.Fin);
                    orden.Responsable=anterior.Responsable;
                    orden.Estado=orden.Fin.HasValue?"Terminada":orden.Inicio.HasValue?"En proceso":"Pendiente";
                }
                if(f.Etapa==area)datos.Activas.Add(orden);
                if(orden.Fin?.Date==DateTime.Today)datos.Cerradas.Add(orden);
            }
            if (area == "IMPRESION")
            {
                datos.TiemposTaller = ProduccionDesarrollo.TiemposTaller(DateTime.Today);
                foreach (var fila in ProduccionDesarrollo.Consultar("MILI"))
                {
                    var trabajo = new Trabajo { Id = fila.Id, Folio = fila.Folio, Nombre = fila.Trabajo, Cliente = fila.Cliente, Cantidad=fila.Cantidad,
                        Origen = "Mili", Estado = fila.Estado,
                        Responsable = fila.ResponsableId.HasValue ? personal[fila.ResponsableId.Value].FirstOrDefault()?.Nombre ?? fila.Responsable : fila.Responsable,
                        Fecha = fila.FechaEntrega,
                        Tipo = fila.TipoProceso, Maquina = fila.TipoProceso, Ingreso = fila.Ingreso, Inicio = fila.Inicio,
                        Fin = fila.Fin, Prioridad = fila.Prioridad, Movimiento = fila.Fin ?? fila.Inicio ?? fila.Ingreso };
                    if (fila.Etapa == "MILI") datos.Activas.Add(trabajo);
                    if (fila.Fin?.Date == DateTime.Today) datos.Cerradas.Add(trabajo);
                }
            }
            if(area=="TERMINADO")
            {
                DateTime hoy=DateTime.Today, desde=hoy,hasta=hoy.AddDays(1);
                if(periodo==1){desde=hoy.AddDays(-((int)hoy.DayOfWeek+6)%7);hasta=desde.AddDays(7);}
                if(periodo==2){desde=new DateTime(hoy.Year,hoy.Month,1);hasta=desde.AddMonths(1);}
                if(periodo==3){desde=new DateTime(hoy.Year,1,1);hasta=desde.AddYears(1);}
                datos.Productividad=ProduccionDesarrollo.Productividad(desde,hasta);
                using(var db=new ImpresosBDEntities())
                {
                    var acabados=db.Database.SqlQuery<AcabadoRegistrado>(@"
SELECT DISTINCT s.id_orden Id,s.actividad Actividad FROM dbo.ActividadTerminadoPruebas s
JOIN dbo.Ordenes o ON o.id_orden=s.id_orden WHERE o.estado=N'TERMINADO'
UNION SELECT t.id_orden,NULLIF(t.tipo_terminado,N'') FROM dbo.Terminado t
JOIN dbo.Ordenes o ON o.id_orden=t.id_orden WHERE o.estado=N'TERMINADO' AND NULLIF(t.tipo_terminado,N'') IS NOT NULL;").ToList().ToLookup(x=>x.Id);
                    foreach(var o in datos.Activas)o.Maquina=string.Join(", ",acabados[o.Id].Select(x=>x.Actividad).Distinct());
                }
                datos.Periodo=new[]{"hoy","semana","mes","año"}[Math.Max(0,periodo)];
            }
            AplicarBloqueos(datos.Activas,area);
            return datos;
        }

        private static Datos ConsultarRecepcion(bool verFinanzas)
        {
            var datos=new Datos();
            DateTime hoy=DateTime.Today;
            var formatos=new[]{"yyyy-MM-dd","d/M/yyyy","dd/MM/yyyy","d/MM/yyyy","dd/M/yyyy","d-M-yyyy","dd-MM-yyyy","d/M/yy"};
            string[] fechas=formatos.Select(f=>hoy.ToString(f,CultureInfo.InvariantCulture)).ToArray();
            object[] parametros=fechas.Cast<object>().ToArray();
            string iso=fechas[0];
            using(var db=new ImpresosBDEntities())
            {
                datos.Recepcion=db.Database.SqlQuery<RecepcionFila>($@"
SELECT o.id_orden AS Id,CONVERT(varchar(24),o.numero) AS Folio,o.nombre_trabajo AS Nombre,ISNULL(c.nombre,N'') AS Cliente, o.cantidad AS Cantidad,
 COALESCE(receptor.nombre COLLATE DATABASE_DEFAULT,o.quien_recibio) AS Capturo, o.hora_solicita AS Hora,o.estado AS Estado,o.prioridad AS Prioridad,o.fecha_solicita AS FechaCaptura,
 b.fecha_entrega AS Entrega, CASE WHEN o.estado=N'DISEÑO' THEN COALESCE(disenador.nombre COLLATE DATABASE_DEFAULT,f.responsable) WHEN o.estado IN(N'IMPRESION',N'MILI',N'TERMINADO')
 THEN COALESCE(pa.alias,u.nombre) WHEN o.estado=N'RECEPCION' THEN COALESCE(receptor.nombre COLLATE DATABASE_DEFAULT,o.quien_recibio) END AS Responsable,
 CASE WHEN o.estado=N'DISEÑO' AND (f.area=N'Plotter' OR (f.area IS NULL AND o.tipo_orden=N'LONA/VINIL')) THEN N'Plotter' ELSE o.estado END AS Departamento,
 CAST(CASE WHEN o.estado=N'DISEÑO' AND EXISTS(SELECT 1 FROM dbo.EsperaAutorizacionDisenoPruebas e WHERE e.id_orden=o.id_orden AND e.fin_utc IS NULL) THEN 1 ELSE 0 END AS bit) AS Espera,
 CASE WHEN o.estado=N'DISEÑO' THEN COALESCE(dm.Momento,f.ingresada_utc) WHEN o.estado IN(N'IMPRESION',N'MILI',N'TERMINADO') THEN COALESCE(pm.Momento,p.ingreso_utc) END AS MovimientoUtc
FROM dbo.Ordenes o LEFT JOIN dbo.Clientes c ON c.id_cliente=o.id_cliente
LEFT JOIN dbo.FlujoDisenoPruebas f ON f.id_orden=o.id_orden
LEFT JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=o.id_orden AND p.area=o.estado
LEFT JOIN dbo.ColaboradorOperativo receptor ON receptor.id_usuario=o.id_receptor_operativo
LEFT JOIN dbo.ColaboradorOperativo disenador ON disenador.id_usuario=f.id_responsable_operativo
LEFT JOIN dbo.Usuarios u ON u.id_usuario=p.id_responsable
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} pa ON pa.id_usuario=u.id_usuario
OUTER APPLY(SELECT MAX(m.momento_utc) Momento FROM dbo.MovimientosDisenoPruebas m WHERE m.id_orden=o.id_orden AND o.estado=N'DISEÑO') dm
OUTER APPLY(SELECT MAX(m.instante_utc) Momento FROM dbo.EventosProduccionPruebas m WHERE m.id_orden=o.id_orden AND m.area=o.estado) pm
OUTER APPLY(SELECT TOP(1) b.fecha_entrega FROM dbo.Bitacora b WHERE b.id_orden=o.id_orden ORDER BY b.id_bitacora DESC)b
WHERE (LTRIM(RTRIM(o.fecha_solicita)) IN(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7) OR LEFT(o.fecha_solicita,10)=@p0)
 OR o.estado IN(N'RECEPCION',N'DISEÑO',N'IMPRESION',N'MILI',N'TERMINADO',N'POR ENTREGAR');",parametros).ToList();
                if (verFinanzas)
                    datos.Notas=db.Notas.Count(n=>fechas.Contains(n.fecha.Trim())||n.fecha.StartsWith(iso));
                datos.EntregasPorPersona=db.Database.SqlQuery<ConteoPersona>($@"
SELECT COALESCE(p.alias,u.nombre) Nombre,COUNT(*) Total
FROM dbo.Ordenes o
CROSS APPLY (SELECT TOP(1) e.id_usuario,e.fecha FROM dbo.Entrega e WHERE e.id_orden=o.id_orden ORDER BY e.id_entrega DESC) e
LEFT JOIN dbo.Usuarios u ON u.id_usuario=e.id_usuario
LEFT JOIN {AccesosAreaDesarrollo.OrigenAlias()} p ON p.id_usuario=e.id_usuario
WHERE o.estado=N'ENTREGADO' AND (LTRIM(RTRIM(e.fecha)) IN(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7) OR LEFT(e.fecha,10)=@p0)
GROUP BY COALESCE(p.alias,u.nombre);",parametros).ToList();
                datos.HayConfirmacion=db.Database.SqlQuery<int>("SELECT CASE WHEN OBJECT_ID(N'dbo.IA_RecepcionFisica',N'U') IS NULL THEN 0 ELSE 1 END").Single()==1;
                datos.ConfirmacionFisica=new HashSet<int>(db.Database.SqlQuery<int>(@"
IF OBJECT_ID(N'dbo.IA_RecepcionFisica',N'U') IS NULL SELECT CAST(NULL AS int) WHERE 1=0
ELSE EXEC(N'SELECT DISTINCT r.id_orden FROM dbo.IA_RecepcionFisica r JOIN dbo.Ordenes o ON o.id_orden=r.id_orden
 WHERE o.estado=N''POR ENTREGAR'' AND r.vigente=1');"));
            }
            var lista=AccesosAreaDesarrollo.Receptores().Select(p=>p.Nombre);
            var capturas=datos.Recepcion.Where(o=>o.Captura==hoy&&o.Estado!="CANCELADA").Select(o=>o.Capturo);
            datos.Personal=lista.Concat(capturas)
                .Concat(datos.EntregasPorPersona.Select(x=>x.Nombre))
                .Where(n=>!string.IsNullOrWhiteSpace(n)).GroupBy(ClavePersona).Select(g=>g.First()).ToArray();
            datos.Activas.AddRange(datos.Recepcion.Where(o=>ActivaRecepcion(o.Estado)).Select(o=>o.Trabajo));
            AplicarBloqueos(datos.Activas,"RECEPCION");
            return datos;
        }

        private static bool ActivaRecepcion(string estado)=>estado=="RECEPCION"||estado=="DISEÑO"||
            estado=="IMPRESION"||estado=="MILI"||estado=="TERMINADO"||estado=="POR ENTREGAR";

        private static string ClavePersona(string valor)=>string.IsNullOrWhiteSpace(valor)?"":
            new string(valor.ToUpperInvariant().Normalize(System.Text.NormalizationForm.FormD)
                .Where(char.IsLetterOrDigit).ToArray());

        private static void AplicarBloqueos(IEnumerable<Trabajo> trabajos,string area)
        {
            using(var db=new ImpresosBDEntities())
            {
                var bloqueos=db.Database.SqlQuery<BloqueoFila>(@"
IF OBJECT_ID(N'dbo.IA_BloqueoOrden',N'U') IS NULL
 SELECT CAST(NULL AS int) Id,CAST(NULL AS nvarchar(100)) Area,CAST(NULL AS nvarchar(400)) Motivo,CAST(NULL AS datetime2) InicioUtc WHERE 1=0
ELSE EXEC(N'SELECT b.id_orden Id,b.area Area,b.motivo Motivo,b.inicio_utc InicioUtc FROM dbo.IA_BloqueoOrden b WHERE b.fin_utc IS NULL');")
                    .ToList().ToLookup(x=>x.Id);
                foreach(var trabajo in trabajos)
                {
                    string etapa=area=="RECEPCION"?trabajo.Origen:area=="DISEÑO"&&trabajo.Origen=="Plotter"?"PLOTTER":area;
                    if(etapa=="Plotter")etapa="PLOTTER";
                    var b=bloqueos[trabajo.Id].Where(x=>Igual(x.Area,etapa)).OrderByDescending(x=>x.InicioUtc).FirstOrDefault();
                    if(b!=null){trabajo.Bloqueo=b.Motivo;trabajo.Movimiento=DateTime.SpecifyKind(b.InicioUtc,DateTimeKind.Utc).ToLocalTime();}
                    if(etapa!=null&&estancamiento.TryGetValue(etapa,out int maximo) && trabajo.Movimiento.HasValue)
                        trabajo.Demorada=trabajo.Movimiento.Value.AddHours(maximo)<=DateTime.Now;
                }
            }
        }

        private static bool Igual(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);

        private static readonly string[] coloresPersonal={"#0067B8","#007A59","#5633AB","#A04A07"};
        private void Pintar()
        {
            metricas.Children.Clear();contenido.Children.Clear();contenido.ColumnDefinitions.Clear();contenido.RowDefinitions.Clear();
            if(area=="RECEPCION"){Recepcion();return;}
            var activas=Ordenar(datos.Activas.Where(o=>o.Fin==null && o.Estado!="Terminada")).ToList();
            var listas=datos.Activas.Where(o=>o.Fin.HasValue || o.Estado=="Terminada")
                .OrderByDescending(o=>o.Fin).ThenBy(o=>o.Riesgo).ThenBy(o=>o.Id).ToList();
            var alertas=Ordenar(activas.Where(Alerta).Concat(listas)).ToList();
            if(area=="DISEÑO")Diseno(activas,alertas);
            else if(area=="IMPRESION")Impresion(activas,listas,alertas);
            else Terminado(activas,listas);
        }

        private void Diseno(List<Trabajo> activas,List<Trabajo> alertas)
        {
            var quienes=datos.Disenadores.Concat(activas.Select(o=>o.Responsable))
                .Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var plotter=activas.Where(o=>o.Origen=="Plotter").ToList();
            Indicador("Sin asignar",activas.Count(o=>o.SinAsignar),"#C7E5FA","☷");
            Indicador("Asignadas",activas.Count(o=>!o.SinAsignar),"#C9DDFB","●");
            Indicador("En proceso",activas.Count(o=>o.Inicio.HasValue),"#D6E7FA","↻");
            Indicador("Próximas a vencer",activas.Count(o=>o.Riesgo==2),"#FFE8AE","◷");
            Indicador("Vencidas",activas.Count(o=>o.Riesgo==0),"#FFD5DD","!");
            Indicador("Terminadas hoy",datos.Cerradas.Count,"#CCF3DB","✓");
            Indicador("Plotter activas",plotter.Count,"#E4D8FF","⎙");
            Cuadricula(4,4.65,2.15,1.65);
            Tabla("☷  Órdenes sin asignar",activas.Where(o=>o.SinAsignar),0,0,1,4,Azul);
            var visibles=Pagina(quienes.ToList(),3,false).ToArray();
            for(int i=0;i<visibles.Length;i++)
            {
                string nombre=visibles[i];
                Tabla(Iniciales(nombre)+"  "+nombre,activas.Where(o=>Igual(o.Responsable,nombre)),
                    0,i+1,1,4,coloresPersonal[i]);
            }
            var panel=Seccion("⎙  Plotter · flujo independiente",1,0,1,"#523AA3");
            var p=new StackPanel{Margin=new Thickness(10,4,10,0)};
            p.Children.Add(Texto(plotter.Count(o=>o.SinAsignar)+" sin asignar   ·   "+plotter.Count(o=>!o.SinAsignar)+" asignadas",16,Tinta,true));
            p.Children.Add(Texto(plotter.Count(o=>o.Inicio.HasValue)+" en proceso   ·   "+datos.Cerradas.Count(x=>x.Origen=="Plotter")+" terminadas hoy",16,Tinta,true));
            p.Children.Add(Texto(plotter.Count(o=>o.Riesgo==0)+" vencidas   ·   "+plotter.Count(o=>o.Riesgo==2)+" por vencer",16,"#9A3048",true));
            foreach(var o in Pagina(plotter,1,false))p.Children.Add(FilaCompacta(o,1));
            panel.Children.Add(p);
            var baseDiseno=datos.Cerradas.Where(x=>x.Origen!="Plotter").ToList();
            if (pagina % 2 != 0) ProductividadDetallada(quienes,1,1,3,4);
            else Resumen("▤  Productividad del área",new[]{
                ResumenDiseno(datos.Medicion),
                "Terminadas hoy · "+baseDiseno.Count+" diseño gráfico · "+(datos.Cerradas.Count-baseDiseno.Count)+" Plotter",
                string.Join("   ·   ",ClasificacionDiseno.Tipos.Concat(new[]{"Sin clasificar"}).Select(k=>
                    k+" "+baseDiseno.Count(o=>k=="Sin clasificar"?!ClasificacionDiseno.Tipos.Any(x=>Igual(x,o.Tipo)):Igual(o.Tipo,k)))),
                string.Join("   ·   ",visibles.Select(k=>k+": "+CountActivas(activas,k)+" activas / "+CountActivas(datos.Cerradas,k)+" terminadas"))
            },1,1,3);
            Alertas("!  Alertas prioritarias · Diseño y Plotter",alertas,2,0,4);
        }

        private void Impresion(List<Trabajo> activas,List<Trabajo> listas,List<Trabajo> alertas)
        {
            Indicador("Pendientes",activas.Count(o=>!o.Inicio.HasValue),"#C7E5FA","☷");
            Indicador("En proceso",activas.Count(o=>o.Inicio.HasValue),"#C7DDF9","↻");
            Plazos(activas);
            Indicador("Terminados hoy",datos.Cerradas.Select(o=>o.Id).Distinct().Count(),"#CCF3DB","✓");
            Indicador("Listos para enviar",listas.Count,"#E4D8FF","➜");
            var colaboradores=datos.Personal.Concat(activas.Select(o=>o.Responsable)).Concat(datos.TiemposTaller.Select(t=>t.Nombre))
                .Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool tieneJefe=!string.IsNullOrWhiteSpace(datos.Supervisor);
            var taller=colaboradores.Where(n=>!Igual(n,datos.Supervisor)).ToList();
            var visibles=Pagina(taller,4,false).ToArray();
            Cuadricula(10,1.12,3.35,2.0,1.5);
            var supervision=Seccion(tieneJefe?datos.Supervisor+" · supervisión y apoyo del taller":"Supervisión del taller",0,0,10,Azul);
            var tareas=Texto("Coordinación   ·   Balanceo de cargas   ·   Apoyo en impresión y acabados   ·   Atención de urgentes"+
                (tieneJefe?"   ·   "+CountActivas(activas,datos.Supervisor)+" trabajos asignados":""),17,Tinta,true);
            tareas.Margin=new Thickness(12,1,0,0);supervision.Children.Add(tareas);
            Tabla("☷  Sin asignar",activas.Where(o=>o.SinAsignar),1,0,2,3,Azul);
            for(int i=0;i<4;i++)
            {
                string nombre=i<visibles.Length?visibles[i]:null;
                Tabla(nombre==null?"Trabajos asignados":Iniciales(nombre)+"  "+nombre,
                    activas.Where(o=>nombre!=null&&Igual(o.Responsable,nombre)),1,(i+1)*2,2,3,coloresPersonal[i]);
            }
            Tabla("➜  Finalizadas · pendientes de transferir",listas,2,0,3,2,"#533399",compacta:true);
            var mili = activas.Concat(listas).Where(o => o.Origen == "Mili").ToList();
            int miliHoy = datos.Cerradas.Count(o => o.Origen == "Mili");
            Tabla("Mili · " + mili.Count(o=>o.SinAsignar && !o.Fin.HasValue) + " en cola · " + mili.Count(o=>!o.SinAsignar && !o.Inicio.HasValue) + " asignados · " +
                mili.Count(o=>o.Inicio.HasValue && !o.Fin.HasValue) + " en proceso · " + miliHoy + " terminados hoy · " +
                mili.Count(o=>!o.Fin.HasValue && o.Riesgo==0) + " vencidos · " + mili.Count(o=>!o.Fin.HasValue && o.Riesgo==2) + " por vencer",
                Ordenar(mili),2,3,3,2,"#146751",compacta:true);
            if (pagina % 2 != 0) ProductividadDetallada(colaboradores,2,6,4,3);
            else Barras("▤  Productividad por colaborador",colaboradores.Select(n=>{
                var cerradas=datos.Cerradas.Where(o=>Igual(n,o.Responsable)).ToList();
                var tiempos=datos.TiemposTaller.Where(t=>Igual(n,t.Nombre)).ToList();
                double impresion=tiempos.Where(t=>t.Area=="IMPRESION").Sum(t=>t.Minutos);
                double minutosMili=tiempos.Where(t=>t.Area=="MILI").Sum(t=>t.Minutos);
                int carga=CountActivas(activas,n);
                return (n,(decimal)carga,(decimal)activas.Count,n+": "+cerradas.Count(o=>o.Origen!="Mili")+" impresión ("+
                    impresion.ToString("0.#")+" min) · "+cerradas.Count(o=>o.Origen=="Mili")+" Mili ("+
                    minutosMili.ToString("0.#")+" min) · "+carga+" activos");
            }),2,6,4,3);
            Alertas("!  Prioridades del taller",alertas,3,0,10);
        }


        private static int CountActivas(IEnumerable<Trabajo> lista,string persona)=>lista.Count(x=>Igual(x.Responsable,persona));
        private static string Iniciales(string nombre)=>string.Concat(nombre.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Take(2).Select(s=>char.ToUpperInvariant(s[0])));
        private static string ResumenDiseno(List<ClasificacionDiseno.Evento> medicion)
        {
            var act=medicion.Where(x=>x.Activo>=0).Select(x=>x.Activo.Value).ToArray();
            var espera=medicion.Where(x=>x.Espera>=0).Select(x=>x.Espera.Value).ToArray();
            var conFecha=medicion.Where(x=>x.Entrega.HasValue).ToList();
            int plazo=conFecha.Count(x=>DateTime.SpecifyKind(x.Fin.Value,DateTimeKind.Utc).ToLocalTime().Date<=x.Entrega.Value.Date);
            string Media(int[] s)=>s.Length==0?"—":(s.Average()/60).ToString("0.#",ConsultaCobranza.Cultura)+" min ("+s.Length+")";
            return "Trabajo efectivo "+Media(act)+"   ·   Espera registrada "+Media(espera)+"   ·   En plazo "+
                (conFecha.Count==0?"—":plazo+"/"+conFecha.Count);
        }

        private static string ResumenTiempo(List<Trabajo> cerradas)
        {
            var tiempos=cerradas.Where(o=>o.Inicio.HasValue&&o.Fin.HasValue&&o.Fin>=o.Inicio)
                .Select(o=>(o.Fin.Value-o.Inicio.Value).TotalHours).ToList();
            var plazos=cerradas.Where(o=>o.Fin.HasValue&&o.Fecha.HasValue).ToList();
            string promedio=tiempos.Count==0?"sin tiempos medibles":tiempos.Average().ToString("0.0",ConsultaCobranza.Cultura)+" h prom.";
            return promedio+" · "+(plazos.Count==0?"sin fechas para medir":plazos.Count(o=>o.Fin.Value.Date<=o.Fecha.Value.Date)+"/"+plazos.Count+" en plazo");
        }

        private void Terminado(List<Trabajo> activas,List<Trabajo> listas)
        {
            Indicador("Pendientes",activas.Count(o=>!o.Inicio.HasValue),"#C7E5FA","☷");
            Indicador("En proceso",activas.Count(o=>o.Inicio.HasValue),"#C7DDF9","↻");
            Plazos(activas);
            Indicador("Terminados hoy",datos.Cerradas.Count,"#CCF3DB","✓");
            Indicador("Listos para enviar",listas.Count,"#E4D8FF","➜");
            Cuadricula(5,2.15,2.15,2.15,1.8,1.55);
            Tabla("☷  Trabajos pendientes",activas.Where(o=>!o.Inicio.HasValue),0,0,2,2,Azul,compacta:true);
            Tabla("↻  Trabajos en proceso",activas.Where(o=>o.Inicio.HasValue),0,2,2,2,"#145B91",compacta:true);
            Tabla("!  Trabajos vencidos",activas.Where(o=>o.Riesgo==0),1,0,2,2,"#A93446",compacta:true);
            Tabla("◷  Próximos a vencer",activas.Where(o=>o.Riesgo==2),1,2,2,2,"#815405",compacta:true);
            Tabla("□  Entregas de hoy",activas.Where(o=>o.Riesgo==1),2,0,2,2,"#146751",compacta:true);
            Tabla("✓  Terminados hoy",datos.Cerradas,2,2,2,2,"#146751",compacta:true);
            Tabla("➜  Listos para enviar a Recepción",listas,3,0,4,1,"#143F70",compacta:true);
            var personal=datos.Personal.Concat(datos.Productividad.Select(x=>x.Nombre)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var total=datos.Productividad.Sum(x=>x.Equivalente);
            if (pagina % 2 != 0) ProductividadDetallada(personal,0,4,1,7,4);
            else Barras("▤  Productividad · "+datos.Periodo,personal.Select(n=>{
                var d=datos.Productividad.FirstOrDefault(x=>Igual(n,x.Nombre));
                return (n,(decimal)(d?.Equivalente??0),(decimal)total,n+" · "+(d?.Equivalente??0).ToString("0.##")+
                    " eq.   "+(d?.Individuales??0)+" ind. / "+(d?.Compartidas??0)+" comp.");
            }),0,4,1,7,4);
            Alertas("!  Alertas · bloqueos, datos faltantes y traslados",Ordenar(activas.Where(Alerta).Concat(listas)).ToList(),4,0,5);
        }

        private void Recepcion()
        {
            var hoy=datos.Recepcion.Where(f=>f.Captura==DateTime.Today&&f.Estado!="CANCELADA").ToList();
            var activas=Ordenar(datos.Activas).ToList();
            var porEntregar=activas.Where(o=>o.Estado=="POR ENTREGAR").ToList();
            var comprometidas=activas.Where(o=>o.Riesgo==1).ToList();
            int produccion=activas.Count(o=>o.Estado!="RECEPCION"&&o.Estado!="POR ENTREGAR");
            int riesgos=activas.Count(o=>o.Riesgo==0||o.RiesgoOperativo||o.Riesgo==1&&o.Estado!="POR ENTREGAR");
            var fisicas=datos.ConfirmacionFisica;
            Indicador("Pedidos de hoy",hoy.Count,"#C7E5FA","☷");
            if(verFinanzas)Indicador("Notas hoy",datos.Notas,"#CCF3DB","▤");
            Indicador("Activas en producción",produccion,"#E4D8FF","↻");
            Indicador("Compromisos de hoy",comprometidas.Count,"#FFE8AE","◷");
            Indicador("Atrasadas o en riesgo",riesgos,"#FFD5DD","!");
            if(datos.HayConfirmacion)Indicador("Disponibilidad física",fisicas.Count,"#D6F3E8","✓");
            else Indicador("Recepción física sin registro",null,"#DCE4ED","—");
            Cuadricula(6,3.7,3.2,1.48);
            Tabla("☷  Pedidos recientes",hoy.OrderByDescending(o=>o.Id).Select(o=>o.Trabajo),0,0,3,3,Azul);
            var compromisos=activas.Where(o=>o.Estado=="POR ENTREGAR"||o.Riesgo<=2||o.RiesgoOperativo).Select(o=>{
                if(o.Estado=="POR ENTREGAR")o.Disponibilidad=fisicas.Contains(o.Id)?"Recibido físicamente":"Por entregar · recepción física sin constancia";
                else o.Disponibilidad=o.Riesgo<=1?"Aún en producción o captura":"Pendiente de traslado";
                return o;
            });
            Tabla("□  Trabajos por entregar y compromisos",compromisos,0,3,3,3,"#146751");
            if (pagina % 2 != 0) ProductividadDetallada(datos.Personal,1,0,4,4);
            else
            {
            if(verFinanzas)PintarCobros(1,0,2);
            var personal=Seccion("●  Equipo de Recepción",1,2,2,Azul);
            var equipo=new StackPanel{Margin=new Thickness(10,4,8,5)};
            equipo.Children.Add(Texto("Capturadas · Entregadas",17,Tinta,true));
            foreach(var nombre in Pagina(datos.Personal.ToList(),4,false))
            {
                var clave=ClavePersona(nombre);
                int pedidos=hoy.Count(x=>ClavePersona(x.Capturo)==clave);
                int entregadas=datos.EntregasPorPersona.Where(x=>ClavePersona(x.Nombre)==clave).Sum(x=>x.Total);
                equipo.Children.Add(Texto(Iniciales(nombre)+"   "+nombre+"   ·   "+pedidos+"  /  "+entregadas,18,Tinta,true));
            }
            if(verFinanzas)equipo.Children.Add(Texto("Notas: "+datos.Notas+" · sin autor verificable",15,"#46627C"));
            personal.Children.Add(equipo);
            }
            ResumenRecepcion(hoy,activas,riesgos,comprometidas.Count,porEntregar.Count);
            Alertas("!  Compromisos, retrasos y órdenes sin fecha",activas.Where(o=>Alerta(o)||o.Riesgo==1).ToList(),2,0,6);
        }

        private void ProductividadDetallada(IEnumerable<string> personal, int fila, int columna, int ancho, int capacidad, int alto=1)
        {
            var panel = Seccion("▤  Trabajos realizados hoy", fila, columna, ancho, Azul);
            if (alto > 1) Grid.SetRowSpan(panel,alto);
            var contenidoDetalle = new StackPanel { Margin = new Thickness(9, 4, 9, 0) };
            panel.Children.Add(contenidoDetalle);
            var nombres = personal.Concat(detalleDiario.Select(d => d.Nombre)).Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(n => n).ToList();
            var registros = nombres.SelectMany(nombre =>
            {
                var trabajos = detalleDiario.Where(d => Igual(d.Nombre,nombre)).OrderByDescending(d => d.Fecha).ToList();
                int acreditados = trabajos.Where(d => d.Acredita).Select(d => d.Orden).Distinct().Count();
                var encabezado = nombre + " · " + acreditados + " trabajos";
                return trabajos.Count == 0 ? new[] { encabezado + " · sin actividad registrada" } :
                    trabajos.Select(t => DatosVisibles(new[]{encabezado, "#"+t.Folio,
                        area=="RECEPCION" && privado ? "Pedido reservado" : t.Descripcion,
                        t.Cantidad.HasValue ? t.Cantidad+" pzas." : null, t.Area, t.Actividad, t.Medida,
                        t.Minutos.HasValue ? t.Minutos+" min" : null}));
            }).ToList();
            if (registros.Count == 0) contenidoDetalle.Children.Add(Texto("Sin actividad registrada",18,Tinta,true));
            foreach (var linea in registros.Skip((pagina/2 % Math.Max(1,(registros.Count+capacidad-1)/capacidad))*capacidad).Take(capacidad))
            {
                var texto = Texto(linea, 17, Tinta, true);
                texto.TextWrapping=TextWrapping.Wrap;
                texto.ToolTip=linea;
                contenidoDetalle.Children.Add(texto);
            }
        }

        private void ResumenRecepcion(List<RecepcionFila> hoy,List<Trabajo> activas,int riesgos,int comprometidas,int porEntregar)
        {
            var panel=Seccion("▤  Resumen del día",1,4,2,Azul);
            var contenidoDia=new StackPanel{Margin=new Thickness(12,5,12,0)};
            contenidoDia.Children.Add(Texto("Pedidos por hora · bloques de 4 h",17,Tinta,true));
            var horas=hoy.Where(o=>o.HoraDelDia.HasValue).GroupBy(o=>o.HoraDelDia.Value/4)
                .ToDictionary(g=>g.Key,g=>g.Count());
            var grafica=new UniformGridHost{Height=96};
            for(int i=0;i<6;i++)
            {
                horas.TryGetValue(i,out int cifra);
                var columna=new StackPanel{VerticalAlignment=VerticalAlignment.Bottom};
                var cantidad=Texto(cifra.ToString(),17,Tinta,true);cantidad.TextAlignment=TextAlignment.Center;
                var hora=Texto((i*4).ToString("00")+":00",13,Tinta);hora.TextAlignment=TextAlignment.Center;
                columna.Children.Add(cantidad);
                var barra=FondoPanel("#0876C3",4);
                barra.Height=cifra==0?2:Math.Max(3,48.0*cifra/horas.Values.Max());
                barra.Margin=new Thickness(7,0,7,0);columna.Children.Add(barra);
                columna.Children.Add(hora);grafica.Children.Add(columna);
            }
            contenidoDia.Children.Add(grafica);
            contenidoDia.Children.Add(Texto(hoy.Count+" ingresados   ·   "+datos.EntregasPorPersona.Sum(x=>x.Total)+" entregados",18,Tinta,true));
            contenidoDia.Children.Add(Texto(comprometidas+" pendientes de hoy   ·   "+riesgos+" en riesgo",17,"#A93446",true));
            contenidoDia.Children.Add(Texto("Recepción "+activas.Count(o=>o.Estado=="RECEPCION")+"  ·  Producción "+
                activas.Count(o=>o.Estado!="POR ENTREGAR"&&o.Estado!="RECEPCION")+"  ·  Por entregar "+porEntregar,16,"#46627C"));
            panel.Children.Add(contenidoDia);
        }

        private void PintarCobros(int fila,int columna,int ancho)
        {
            var panel=Seccion("¤  Cobranza · pendientes de cobro",fila,columna,ancho,Azul);
            var cuerpo=new StackPanel{Margin=new Thickness(11,4,10,4)};
            panel.Children.Add(cuerpo);
            if(cobros==null){cuerpo.Children.Add(Texto("Consultando cobranza…",17,Tinta));return;}
            cuerpo.Children.Add(Texto("Notas "+cobros.TotalNotas,17,Tinta,true));
            if(cobros.Error)cuerpo.Children.Add(Texto("Consulta de cobranza desactualizada",16,"#A93446",true));
            if(privado){cuerpo.Children.Add(Texto("Privacidad TV activa",18,"#46627C"));return;}
            foreach(var doc in Pagina(cobros.Documentos,2,false))
            {
                string plazo=doc.Vencimiento.HasValue?
                    "Vence "+doc.Vencimiento.Value.ToString("dd/MM")+" · "+Math.Max(0,(DateTime.Today-doc.Vencimiento.Value.Date).Days)+" d de atraso":
                    "Sin venc. registrado";
                var texto=Texto("Nota "+doc.Folio+"  ·  "+doc.Cliente,16,Tinta,true);
                texto.TextTrimming=TextTrimming.CharacterEllipsis;cuerpo.Children.Add(texto);
                if(cobros.ConceptosNota.TryGetValue(doc.NotaId,out string concepto)&&!string.IsNullOrWhiteSpace(concepto))
                    cuerpo.Children.Add(Linea(concepto,15));
                var saldo=Texto(plazo,15,"#46627C");
                saldo.TextTrimming=TextTrimming.CharacterEllipsis;cuerpo.Children.Add(saldo);
            }
        }

        private static bool Alerta(Trabajo o)=>o.Riesgo<=2||o.Riesgo==4||o.RiesgoOperativo;
        private void Plazos(List<Trabajo> a)
        {
            Indicador("Vencidos",a.Count(o=>o.Riesgo==0),"#FFD5DD");
            Indicador("Entregas de hoy",a.Count(o=>o.Riesgo==1),"#FFE0CA");
            Indicador("Próximos a vencer",a.Count(o=>o.Riesgo==2),"#FFE8AE");
        }
        private void Indicador(string nombre,int? total,string color,string icono=null)
        {
            var borde=FondoPanel(color);borde.Margin=new Thickness(3);
            var tarjetas=new DockPanel{Margin=new Thickness(10,4,8,5)};
            var marca=Texto(icono??(nombre=="Vencidos"?"!":nombre=="Entregas de hoy"?"□":"◷"),39,"#103F71",true);
            marca.VerticalAlignment=VerticalAlignment.Center;marca.Margin=new Thickness(0,0,10,0);
            DockPanel.SetDock(marca,Dock.Left);tarjetas.Children.Add(marca);
            var panel=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            panel.Children.Add(Texto(total?.ToString()??"—",37,Tinta,true));
            var etiqueta=Texto(nombre,17,Tinta,true);etiqueta.TextWrapping=TextWrapping.Wrap;
            panel.Children.Add(etiqueta);tarjetas.Children.Add(panel);borde.Child=tarjetas;metricas.Children.Add(borde);
        }
        private void Cuadricula(int columnas,params double[] filas)
        {
            for(int i=0;i<columnas;i++)contenido.ColumnDefinitions.Add(new ColumnDefinition());
            foreach(double peso in filas)contenido.RowDefinitions.Add(new RowDefinition{Height=new GridLength(peso,GridUnitType.Star)});
        }
        private DockPanel Seccion(string titulo,int fila,int columna,int ancho,string color,int alto=1)
        {
            var caja=FondoPanel(Blanco);caja.BorderBrush=Color("#B4C8DE");caja.BorderThickness=new Thickness(1);
            caja.Margin=new Thickness(3,3,3,4);
            Grid.SetRow(caja,fila);Grid.SetColumn(caja,columna);Grid.SetColumnSpan(caja,ancho);Grid.SetRowSpan(caja,alto);contenido.Children.Add(caja);
            var panel=new DockPanel();caja.Child=panel;
            var barra=new Border{Background=Color(color),Padding=new Thickness(10,7,10,7)};
            barra.Child=Texto(titulo,20,Blanco,true);
            DockPanel.SetDock(barra,Dock.Top);panel.Children.Add(barra);return panel;
        }
        private void Resumen(string titulo,IEnumerable<string> valores,int fila,int columna,int ancho,int alto=1)
        {
            var panel=Seccion(titulo,fila,columna,ancho,Azul,alto);
            var lineas=valores.ToList();
            var lista=new WrapPanel{Margin=new Thickness(7,4,4,4)};
            int capacidad=alto>1?10:6;
            foreach(string texto in Pagina(lineas,capacidad,false))
            {
                var t=Texto(texto,20,Tinta,true);
                t.Margin=new Thickness(7,3,16,3);lista.Children.Add(t);
            }
            if(lineas.Count==0)lista.Children.Add(Texto("Sin registros en el periodo",20));
            panel.Children.Add(lista);
        }
        private void Barras(string titulo,IEnumerable<(string Nombre,decimal Valor,decimal Total,string Texto)> filas,
            int fila,int columna,int ancho,int max,int alto=1)
        {
            var renglones=filas.ToList();
            var panel=Seccion(titulo,fila,columna,ancho,Azul,alto);
            var lista=new StackPanel{Margin=new Thickness(10,6,10,2)};
            foreach(var item in Pagina(renglones,max,false))
            {
                var etiqueta=Texto(item.Texto,17,Tinta,true);
                etiqueta.TextTrimming=TextTrimming.CharacterEllipsis;etiqueta.ToolTip=item.Texto;
                lista.Children.Add(etiqueta);
                var barra=new ProgressBar{Height=6,Maximum=(double)Math.Max(1,item.Total),
                    Value=(double)item.Valor,Margin=new Thickness(0,1,0,5),Foreground=Color("#15835B"),
                    ToolTip=item.Valor.ToString("0.##")+" / "+item.Total.ToString("0.##")+" registrados"};
                lista.Children.Add(barra);
            }
            if(renglones.Count==0)lista.Children.Add(Texto("Sin registros en el periodo",18));
            panel.Children.Add(lista);
        }

        private string NombreVisible(Trabajo o)=>area=="RECEPCION"&&privado?"Pedido reservado":o.Nombre;
        private string ClienteVisible(Trabajo o)=>area=="RECEPCION"&&privado?null:o.Cliente;
        private static string Fecha(Trabajo o)=>o.Fecha?.ToString("dd/MM")??"Sin fecha";
        private static string Antiguedad(Trabajo o)=>o.Ingreso.HasValue?
            Math.Max(0,(DateTime.Today-o.Ingreso.Value.Date).Days)+" d en área":"Ingreso sin fecha";
        private static string EtiquetaEstado(Trabajo o)=>o.Bloqueo!=null?"Bloqueada":
            o.Fin.HasValue?"Lista para transferir":o.Estado??"";
        private static string DatosVisibles(IEnumerable<string> partes)=>string.Join(" · ",partes.Where(x=>!string.IsNullOrWhiteSpace(x)));
        private static TextBlock Linea(string valor,int tam,bool fuerte=false)
        {
            var texto=Texto(valor,tam,Tinta,fuerte);
            texto.TextTrimming=TextTrimming.CharacterEllipsis;
            return texto;
        }
        private UIElement EtiquetaPlazo(Trabajo orden)
        {
            var indicador=Plazo(orden.Fecha,orden.Fin.HasValue&&!(area=="RECEPCION"));
            var borde=FondoPanel(indicador.Color,7);
            borde.Margin=new Thickness(5,2,0,2);
            borde.Padding=new Thickness(6,2,6,2);
            borde.VerticalAlignment=VerticalAlignment.Center;
            borde.Child=Texto(indicador.Texto,15,Blanco,true);
            return borde;
        }
        private static string CantidadVisible(Trabajo o) => o.Cantidad.HasValue ? o.Cantidad + " pzas." : "Cantidad sin registrar";
        private string FolioVisible(Trabajo o)=>(o.Origen=="Plotter"?"PLOTTER ":"")+"#"+o.Folio;
        private UIElement FilaCompacta(Trabajo o,int ancho)
        {
            var fila=new DockPanel{Margin=new Thickness(7,1,7,0),LastChildFill=true,Height=29};
            var plazo=EtiquetaPlazo(o);DockPanel.SetDock(plazo,Dock.Right);fila.Children.Add(plazo);
            var entrega=Linea(Fecha(o),16,true);
            entrega.Margin=new Thickness(5,4,2,0);DockPanel.SetDock(entrega,Dock.Right);fila.Children.Add(entrega);
            var titulo=Linea(DatosVisibles(new[]{FolioVisible(o),NombreVisible(o),CantidadVisible(o),ancho>=2?ClienteVisible(o):null,
                ancho>=2?o.Origen:null,ancho>=2?o.Responsable:null,ancho>=2?o.Maquina:null,ancho>=2?Antiguedad(o):null,
                ancho>=2?EtiquetaEstado(o):null}),16,true);
            titulo.Margin=new Thickness(0,4,0,0);fila.Children.Add(titulo);
            fila.ToolTip=DatosVisibles(new[]{FolioVisible(o),NombreVisible(o),ClienteVisible(o),o.Origen,o.Responsable,
                Fecha(o),Antiguedad(o),o.Maquina,o.Prioridad,o.Bloqueo,EtiquetaEstado(o)});
            return fila;
        }

        private UIElement FilaCompleta(Trabajo o,int ancho)
        {
            var fila=new DockPanel{Margin=new Thickness(8,1,8,1),LastChildFill=true,Height=57};
            var plazo=EtiquetaPlazo(o);DockPanel.SetDock(plazo,Dock.Right);fila.Children.Add(plazo);
            var texto=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            texto.Children.Add(Linea(FolioVisible(o)+"  "+NombreVisible(o)+" · "+CantidadVisible(o),18,true));
            texto.Children.Add(Linea(DatosVisibles(new[]{o.Tipo,ClienteVisible(o),area=="RECEPCION"?o.Origen:o.Responsable,o.Maquina}),15));
            texto.Children.Add(Linea(DatosVisibles(new[]{"Entrega "+Fecha(o),Antiguedad(o),o.Disponibilidad??EtiquetaEstado(o),
                area=="RECEPCION"?o.Responsable:o.Origen,o.Prioridad}),15));
            fila.Children.Add(texto);
            fila.ToolTip=DatosVisibles(new[]{FolioVisible(o),NombreVisible(o),ClienteVisible(o),o.Tipo,o.Origen,o.Responsable,
                Fecha(o),Antiguedad(o),o.Maquina,o.Prioridad,o.Bloqueo,o.Disponibilidad,EtiquetaEstado(o)});
            return fila;
        }
        private void Tabla(string titulo,IEnumerable<Trabajo> filas,int fila,int columna,int ancho,int max,string color,bool compacta=false)
        {
            var regs=filas.ToList();
            int paginas=Math.Max(1,(regs.Count+max-1)/max);
            var panel=Seccion(titulo+"  ·  "+regs.Count+(paginas>1?"  ·  "+(pagina%paginas+1)+"/"+paginas:""),fila,columna,ancho,color);
            var lista=new StackPanel();panel.Children.Add(lista);
            if(regs.Count==0){var t=Texto("Sin trabajos",19,"#46627C");t.Margin=new Thickness(10);lista.Children.Add(t);return;}
            var columnaTitulo=Linea(compacta?"Folio · Trabajo / Procedencia                                      Entrega":
                "Folio / trabajo                                          Plazo",14,true);
            columnaTitulo.Background=Color("#E6EFF9");columnaTitulo.Padding=new Thickness(8,2,2,2);
            lista.Children.Add(columnaTitulo);
            int n=0;
            foreach(var orden in Pagina(regs,max,false))
            {
                var renglon=compacta?FilaCompacta(orden,ancho):FilaCompleta(orden,ancho);
                lista.Children.Add(new Border{Child=renglon,BorderThickness=new Thickness(0,0,0,1),
                    BorderBrush=Color("#DAE4F2"),Background=Color(n++%2==0?Blanco:"#F2F7FD")});
            }
        }
        private void Alertas(string titulo,List<Trabajo> ordenes,int fila,int columna,int ancho)
        {
            var panel=Seccion(titulo+"  ·  "+ordenes.Count,fila,columna,ancho,"#A93446");
            var lista=new StackPanel();panel.Children.Add(lista);
            if(ordenes.Count==0){var vacio=Texto("Sin alertas con los datos disponibles",19);vacio.Margin=new Thickness(9,4,0,0);lista.Children.Add(vacio);return;}
            lista.Children.Add(FilaAlerta(ordenes[0]));
            var siguientes=ordenes.Skip(1).ToList();
            foreach(var orden in Pagina(siguientes,1,false))lista.Children.Add(FilaAlerta(orden));
        }
        private UIElement FilaAlerta(Trabajo o)
        {
            var fila=new DockPanel{Margin=new Thickness(9,1,9,0),Height=26};
            var plazo=EtiquetaPlazo(o);DockPanel.SetDock(plazo,Dock.Right);fila.Children.Add(plazo);
            var texto=Linea(DatosVisibles(new[]{FolioVisible(o),NombreVisible(o),o.Origen,o.Responsable,Fecha(o),
                o.Bloqueo!=null?"Bloqueo: "+o.Bloqueo:null,o.Demorada?"Sin movimiento":null,
                o.Urgente&&o.SinAsignar?"Urgente sin asignar":null,o.Riesgo==4?"Recepción: registrar fecha":null,
                o.Fin.HasValue?"En espera de traslado":null,o.Disponibilidad}),17,true);
            fila.ToolTip=texto.Text;fila.Children.Add(texto);return fila;
        }

        private IEnumerable<T> Pagina<T>(List<T> datos,int capacidad,bool fija)
        {
            int paginas=Math.Max(1,(datos.Count+capacidad-1)/capacidad);
            return datos.Skip(fija?0:pagina%paginas*capacidad).Take(capacidad);
        }
        private static IOrderedEnumerable<Trabajo> Ordenar(IEnumerable<Trabajo> datos)=>
                        datos.OrderBy(o=>o.Riesgo)
                .ThenBy(o=>o.Fecha??DateTime.MaxValue).ThenByDescending(o=>o.Urgente)
                .ThenBy(o=>o.Ingreso??DateTime.MaxValue).ThenBy(o=>o.Id);

        private sealed class UniformGridHost:System.Windows.Controls.Primitives.UniformGrid
        {
            internal UniformGridHost(){Rows=1;}
        }
        private sealed class Datos
        {
            internal List<ProduccionDesarrollo.TiempoResponsable> TiemposTaller = new List<ProduccionDesarrollo.TiempoResponsable>();
            internal readonly List<Trabajo> Activas=new List<Trabajo>(), Cerradas=new List<Trabajo>();
            internal List<RecepcionFila> Recepcion;
            internal List<ConteoPersona> EntregasPorPersona;
            internal HashSet<int> ConfirmacionFisica;
            internal string[] Personal=new string[0];
            internal string Supervisor;
            internal bool HayConfirmacion;
            internal List<ProduccionDesarrollo.ProductividadTerminado> Productividad;
            internal List<ClasificacionDiseno.Evento> Medicion;
            internal int Notas;
            internal string Periodo;
            internal string[] Disenadores=new string[0];
        }
        internal sealed class Trabajo
        {
            internal int? Cantidad;
            internal int Id;
            internal string Folio,Nombre,Cliente,Estado,Responsable,Prioridad,Origen,Tipo,Maquina,Bloqueo,Disponibilidad;
            internal DateTime? Movimiento;
            internal bool Demorada;
            internal bool Urgente=>Igual(Prioridad,"URGENTE");
            internal bool SinAsignar=>string.IsNullOrWhiteSpace(Responsable);
            internal bool RiesgoOperativo=>Bloqueo!=null||Demorada||Urgente&&SinAsignar;
            internal DateTime? Fecha,Inicio,Fin,Ingreso;
            internal int Riesgo=>Plazo(Fecha).Orden;
        }
        public sealed class EtapaAnterior
        {
            public int Id{get;set;}
            public string Responsable{get;set;}
            public string Inicio{get;set;}
            public string Fin{get;set;}
        }
        public sealed class AcabadoRegistrado
        {
            public int Id {get;set;}
            public string Actividad {get;set;}
        }
        public sealed class BloqueoFila
        {
            public int Id {get;set;}
            public string Area {get;set;}
            public string Motivo {get;set;}
            public DateTime InicioUtc {get;set;}
        }
        public sealed class ConteoPersona
        {
            public string Nombre {get;set;}
            public int Total {get;set;}
        }
        private sealed class Cobros
        {
            internal int TotalNotas;
            internal bool Error;
            internal Dictionary<int,string> ConceptosNota=new Dictionary<int,string>();
            internal List<ConsultaCobranza.Documento> Documentos=new List<ConsultaCobranza.Documento>();
        }
        public sealed class RecepcionFila
        {
            public int Id {get;set;}
            public string Folio{get;set;} public string Nombre{get;set;} public string Cliente{get;set;}
            public string Estado{get;set;} public string Responsable{get;set;} public string Prioridad{get;set;}
            public string FechaCaptura{get;set;} public string Entrega{get;set;} public string Hora{get;set;}
            public string Capturo{get;set;} public string Departamento{get;set;} public bool Espera{get;set;}
            public DateTime? MovimientoUtc{get;set;}
            internal DateTime? Captura=>FlujoDisenoPruebas.LeerFecha(FechaCaptura?.Split('T',' ')[0]);
            internal int? HoraDelDia=>DateTime.TryParse(Hora,ConsultaCobranza.Cultura,DateTimeStyles.None,out var hora)?hora.Hour:(int?)null;
            public int? Cantidad {get;set;}
            internal Trabajo Trabajo=>new Trabajo{Id=Id,Folio=Folio,Nombre=Nombre,Cliente=Cliente,Estado=Estado, Cantidad=Cantidad,
                Origen=Departamento,Responsable=Responsable,Prioridad=Prioridad,Fecha=FlujoDisenoPruebas.LeerFecha(Entrega),
                Ingreso=Captura,Movimiento=MovimientoUtc.HasValue?DateTime.SpecifyKind(MovimientoUtc.Value,DateTimeKind.Utc).ToLocalTime():(DateTime?)null,
                Bloqueo=Espera?"Autorización del cliente":null};
        }
    }
}
