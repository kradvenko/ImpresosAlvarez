using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace ImpresosAlvarez
{
    internal sealed class BonosOperativos : Window
    {
        private readonly Usuarios usuario;
        private readonly DatePicker desde = new DatePicker { SelectedDate = DateTime.Today, Width = 120 };
        private readonly DatePicker hasta = new DatePicker { SelectedDate = DateTime.Today, Width = 120 };
        private readonly ComboBox area = new ComboBox { Width = 135, SelectedIndex = 0, ItemsSource =
            new[] { "Todas", "RECEPCION", "DISEÑO", "PLOTTER", "IMPRESION", "MILI", "TERMINADO" } };
        private readonly TextBox persona = new TextBox { Width = 150 };
        private readonly TextBox tasa = new TextBox { Width = 55 };
        private readonly TextBlock aviso = new TextBlock { TextWrapping = TextWrapping.Wrap };
        private readonly DataGrid detalle = new DataGrid { IsReadOnly = true, SelectionMode = DataGridSelectionMode.Single,
            AutoGenerateColumns = false, CanUserAddRows = false };
        private readonly DataGrid comparativo = new DataGrid { IsReadOnly = true, AutoGenerateColumns = true, CanUserAddRows = false };
        private bool cargando, cerrada;

        internal BonosOperativos(Usuarios actor)
        {
            usuario = actor;
            Title = "Productividad y bonos" + EntornoAprobado.EtiquetaPruebas;
            Width = 1320;
            Height = 760;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var marco = new DockPanel { Margin = new Thickness(15) };
            var superior = new StackPanel();
            DockPanel.SetDock(superior, Dock.Top);
            marco.Children.Add(superior);
            var barra = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            superior.Children.Add(barra);
            var periodo = new ComboBox { ItemsSource = new[] { "Día", "Semana", "Mes", "Rango" }, SelectedIndex = 0, Width = 95 };
            periodo.SelectionChanged += (s, e) =>
            {
                var hoy = DateTime.Today;
                if (periodo.SelectedIndex == 3) return;
                desde.SelectedDate = periodo.SelectedIndex == 1 ? hoy.AddDays(-((int)hoy.DayOfWeek + 6) % 7)
                    : periodo.SelectedIndex == 2 ? new DateTime(hoy.Year, hoy.Month, 1) : hoy;
                hasta.SelectedDate = hoy;
            };
            foreach (FrameworkElement c in new FrameworkElement[] { periodo, desde, hasta, area,
                new TextBlock { Text = "Colaborador", VerticalAlignment = VerticalAlignment.Center }, persona,
                Boton("Consultar", async () => await Consultar()),
                new TextBlock { Text = "Bono %", VerticalAlignment = VerticalAlignment.Center }, tasa,
                Boton("Guardar %", async () => await Operacion(GuardarTasa)),
                Boton("Autorizar bono", async () => await Operacion(() => Registrar(false))),
                Boton("Registrar pago", async () => await Operacion(() => Registrar(true))) })
            {
                c.Margin = new Thickness(3);
                barra.Children.Add(c);
            }
            superior.Children.Add(aviso);
            var pestañas = new TabControl();
            pestañas.Items.Add(new TabItem { Header = "Detalle individual", Content = detalle });
            pestañas.Items.Add(new TabItem { Header = "Comparativo por colaborador", Content = comparativo });
            marco.Children.Add(pestañas);
            Content = marco;
            foreach (var col in new[] { ("Folio", "Folio"), ("Fecha", "Fecha"), ("Trabajo", "Trabajo"),
                ("Cant.", "Cantidad"), ("Colaborador", "Nombre"), ("Área", "Area"), ("Actividades", "Actividades"),
                ("Medida registrada", "Medida"), ("m² estimados", "MetrosCuadrados"), ("Minutos", "Minutos"), ("Importe orden", "Importe"),
                ("Valor atribuido", "Valor"), ("Bono", "Bono"), ("Estado", "Estado") })
                detalle.Columns.Add(new DataGridTextColumn { Header = col.Item1, Binding = new Binding(col.Item2) });
            Loaded += async (s, e) => await Consultar();
            Closed += (s, e) => cerrada = true;
        }

        private static Button Boton(string texto, Func<Task> trabajo)
        {
            var boton = new Button { Content = texto, Padding = new Thickness(6, 2, 6, 2) };
            boton.Click += async (s, e) =>
            {
                boton.IsEnabled = false;
                try { await trabajo(); }
                finally { boton.IsEnabled = true; }
            };
            return boton;
        }

        private void ExigirAdministracion()
        {
            if (usuario?.tipo != "ADMIN" || !AccesosAreaDesarrollo.Vigente(usuario))
                throw new InvalidOperationException("Se requiere una sesión vigente de Administración.");
        }

        private async Task Operacion(Action accion)
        {
            if (cargando) return;
            try { accion(); await Consultar(); }
            catch (Exception ex) { aviso.Text = ex.GetBaseException().Message; }
        }

        private async Task Consultar()
        {
            if (cargando || cerrada) return;
            if (!desde.SelectedDate.HasValue || !hasta.SelectedDate.HasValue || desde.SelectedDate > hasta.SelectedDate)
            {
                aviso.Text = "Indica un rango válido.";
                return;
            }

            DateTime inicio = desde.SelectedDate.Value, fin = hasta.SelectedDate.Value.AddDays(1);
            string filtroArea = area.SelectedIndex > 0 ? (string)area.SelectedItem : "";
            string filtroPersona = persona.Text.Trim();
            cargando = true;
            aviso.Text = "Consultando órdenes de trabajo…";
            try
            {
                var datos = await Task.Run(() =>
                {
                    ExigirAdministracion();
                    using (var db = new ImpresosBDEntities())
                    {
                        decimal porcentaje = Tasa(db);
                        var calculadas = Materializar(db, EvidenciaProductiva.Leer(db, inicio, fin, "", true), porcentaje);
                        return new { Porcentaje = porcentaje, Filas = calculadas };
                    }
                });
                if (cerrada) return;
                tasa.Text = datos.Porcentaje.ToString("0.####", CultureInfo.CurrentCulture);
                var filas = datos.Filas.Where(f => (filtroArea == "" || f.Area == filtroArea) &&
                    MaterialesDesarrollo.CoincideMaterial(filtroPersona, f.Nombre)).OrderByDescending(f => f.Fecha).ThenBy(f => f.Orden).ToList();
                detalle.ItemsSource = filas;
                comparativo.ItemsSource = filas.GroupBy(f => new { f.Persona, f.Nombre }).Select(g => new
                {
                    Colaborador = g.Key.Nombre,
                    Trabajos = g.Select(f => f.Orden).Distinct().Count(),
                    Areas = string.Join(", ", g.Select(f => f.Area).Distinct()),
                    Valor = g.Sum(f => f.Valor),
                    Bono = g.Sum(f => f.Bono)
                }).OrderByDescending(f => f.Bono).ToList();
                decimal importe = filas.GroupBy(f => f.Orden).Sum(g => g.First().Importe);
                decimal bolsa = filas.Sum(f => f.Bono);
                aviso.Text = "Órdenes consideradas: " + filas.Select(f => f.Orden).Distinct().Count() + " · Importe: " + importe.ToString("C2") +
                    " · Bolsa: " + bolsa.ToString("C2") + " · Utilidad estimada al 20% menos bonos: " + (importe * 0.20m - bolsa).ToString("C2") +
                    "\nImporte tomado de TOTAL de la orden. El registro operativo no confirma si incluye IVA. El bono no genera un pago automático.";
            }
            catch (Exception ex) { if (!cerrada) aviso.Text = ex.GetBaseException().Message; }
            finally { cargando = false; }
        }

        private static decimal Tasa(ImpresosBDEntities db) =>
            db.Database.SqlQuery<decimal>("SELECT porcentaje FROM dbo.ConfigBonoOperativo WHERE id=1;").Single();

        private void GuardarTasa()
        {
            ExigirAdministracion();
            if (!decimal.TryParse(tasa.Text, out decimal porcentaje) || porcentaje < 0 || porcentaje > 100)
                throw new InvalidOperationException("Escribe un porcentaje entre 0 y 100.");
            if (MessageBox.Show(this, "¿Guardar el porcentaje para bonos nuevos?", Title, MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            using (var db = new ImpresosBDEntities())
                db.Database.ExecuteSqlCommand(@"UPDATE dbo.ConfigBonoOperativo SET porcentaje=@p0,id_usuario=@p1,
fecha_utc=SYSUTCDATETIME() WHERE id=1;", porcentaje, usuario.id_usuario);
        }

        private void Registrar(bool pago)
        {
            ExigirAdministracion();
            var fila = detalle.SelectedItem as Fila;
            if (fila == null) throw new InvalidOperationException("Selecciona un folio del detalle.");
            if (pago && fila.Estado != "Autorizado")
                throw new InvalidOperationException("Solo puede registrarse un pago para un bono autorizado.");
            if (!pago && fila.Estado != "Elegible" && fila.Estado != "Pendiente de validar cobro")
                throw new InvalidOperationException("Selecciona un folio entregado sin bono previo.");
            string motivo = Confirmar(pago ? "Referencia del pago realizado" : "Referencia o evidencia de cobro verificada");
            if (motivo == null) return;
            using (var db = new ImpresosBDEntities())
            using (var tx = db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
            {
                if (pago)
                {
                    if (db.Database.ExecuteSqlCommand(@"
UPDATE b SET pagado_utc=SYSUTCDATETIME(),id_registra_pago=@p1,referencia_pago=@p2
FROM dbo.BonoOrdenOperativo b JOIN dbo.Ordenes o ON o.id_orden=b.id_orden
WHERE b.id_orden=@p0 AND b.pagado_utc IS NULL AND o.estado=N'ENTREGADO';", fila.Orden, usuario.id_usuario, motivo) != 1)
                        throw new InvalidOperationException("El folio cambió o ya tiene un pago registrado.");
                }
                else
                {
                    var vigente = db.Database.SqlQuery<int>(@"
SELECT id_orden FROM dbo.Ordenes WITH(UPDLOCK,HOLDLOCK)
WHERE id_orden=@p0 AND estado=N'ENTREGADO' AND total>0 AND NOT EXISTS(
 SELECT 1 FROM dbo.BonoOrdenOperativo WITH(UPDLOCK,HOLDLOCK) WHERE id_orden=@p0);", fila.Orden).SingleOrDefault();
                    if (vigente != fila.Orden) throw new InvalidOperationException("El folio cambió o su bono ya existe.");
                    var porcentaje = Tasa(db);
                    var acreditadas = EvidenciaProductiva.Leer(db, DateTime.Today, DateTime.Today.AddDays(1), "", true, fila.Orden);
                    var repartidas = Repartir(acreditadas, porcentaje);
                    if (repartidas.Count == 0) throw new InvalidOperationException("No hay participantes con evidencia en este folio.");
                    db.Database.ExecuteSqlCommand(@"
INSERT dbo.BonoOrdenOperativo(id_orden,total_orden,porcentaje,total_bono,id_autoriza,evidencia_cobro)
VALUES(@p0,@p1,@p2,@p3,@p4,@p5);", fila.Orden, repartidas[0].Importe, porcentaje, repartidas.Sum(x => x.Bono), usuario.id_usuario, motivo);
                    foreach (var parte in repartidas)
                        db.Database.ExecuteSqlCommand(@"
INSERT dbo.DetalleBonoOrdenOperativo(id_orden,area,id_colaborador,valor_atribuido,bono)
VALUES(@p0,@p1,@p2,@p3,@p4);", fila.Orden, parte.Area, parte.Persona, parte.Valor, parte.Bono);
                }
                tx.Commit();
            }
        }

        private string Confirmar(string etiqueta)
        {
            var w = new Window { Owner = this, Title = "Confirmar acción administrativa", Width = 440,
                SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var contenido = new StackPanel { Margin = new Thickness(16) };
            w.Content = contenido;
            contenido.Children.Add(new TextBlock { Text = etiqueta });
            var valor = new TextBox { MaxLength = 350, Height = 50, TextWrapping = TextWrapping.Wrap };
            var aceptar = new Button { Content = "Confirmar", IsDefault = true, IsEnabled = false };
            valor.TextChanged += (s, e) => aceptar.IsEnabled = !string.IsNullOrWhiteSpace(valor.Text);
            aceptar.Click += (s, e) => w.DialogResult = true;
            contenido.Children.Add(valor);
            contenido.Children.Add(aceptar);
            contenido.Children.Add(new Button { Content = "Volver", IsCancel = true });
            return w.ShowDialog() == true ? valor.Text.Trim() : null;
        }

        private static List<Fila> Materializar(ImpresosBDEntities db, List<EvidenciaProductiva.Trabajo> evidencia, decimal tasa)
        {
            var salida = new List<Fila>();
            foreach (var grupo in evidencia.GroupBy(x => x.Orden))
                salida.AddRange(Repartir(grupo, tasa));

            var ids = salida.Select(f => f.Orden).Distinct().ToArray();
            var autorizadas = LeerEnLotes<Autorizada>(db, ids, @"
SELECT b.id_orden Orden,b.total_orden Importe,b.pagado_utc Pago,k.area Area,k.id_colaborador Persona,
k.valor_atribuido Valor,k.bono Bono,COALESCE(c.nombre COLLATE DATABASE_DEFAULT,u.nombre) Nombre
FROM dbo.BonoOrdenOperativo b JOIN dbo.DetalleBonoOrdenOperativo k ON k.id_orden=b.id_orden
JOIN dbo.Usuarios u ON u.id_usuario=k.id_colaborador
LEFT JOIN dbo.ColaboradorOperativo c ON c.id_usuario=u.id_usuario WHERE b.id_orden IN(").ToList();
            var cobradas = new HashSet<int>(LeerEnLotes<int>(db, ids, @"
SELECT DISTINCT o.id_orden FROM dbo.Ordenes o JOIN dbo.NotaOrden v ON v.id_orden=o.id_orden
JOIN dbo.Notas n ON n.id_nota=v.id_nota AND n.estado=N'ACTIVO' AND n.pagada=N'SI'
WHERE o.estado=N'ENTREGADO' AND EXISTS(SELECT 1 FROM dbo.PagosNotas p WHERE p.id_nota=n.id_nota
 GROUP BY p.id_nota HAVING SUM(p.cantidad)>=o.total)
AND NOT EXISTS(SELECT 1 FROM dbo.NotaOrden otras WHERE otras.id_nota=n.id_nota AND otras.id_orden<>o.id_orden)
AND o.id_orden IN("));
            foreach (var grupo in autorizadas.GroupBy(x => x.Orden))
            {
                var datos = salida.Where(x => x.Orden == grupo.Key).ToList();
                var ejemplo = datos.First();
                salida.RemoveAll(x => x.Orden == grupo.Key);
                foreach (var partida in grupo)
                {
                    var previa = datos.FirstOrDefault(x => x.Area == partida.Area && x.Persona == partida.Persona);
                    salida.Add(new Fila { Orden=partida.Orden, Folio=ejemplo.Folio, Trabajo=ejemplo.Trabajo, Fecha=ejemplo.Fecha,
                        Cantidad=ejemplo.Cantidad, Persona=partida.Persona, Nombre=partida.Nombre, Area=partida.Area,
                        Actividades=previa?.Actividades, Medida=previa?.Medida, MetrosCuadrados=previa?.MetrosCuadrados, Minutos=previa?.Minutos,
                        Importe=partida.Importe, Valor=partida.Valor, Bono=partida.Bono, Estado=partida.Pago.HasValue?"Pagado":"Autorizado" });
                }
            }
            foreach (var fila in salida)
                if (fila.Estado == "Pendiente de validar cobro" && cobradas.Contains(fila.Orden)) fila.Estado = "Elegible";
            return salida;
        }

        private static IEnumerable<T> LeerEnLotes<T>(ImpresosBDEntities db, int[] ids, string consulta)
        {
            for (int i = 0; i < ids.Length; i += 400)
            {
                var bloque = ids.Skip(i).Take(400).ToArray();
                var parametros = string.Join(",", bloque.Select((id, j) => "@p" + j));
                foreach (var fila in db.Database.SqlQuery<T>(consulta + parametros + ");", bloque.Cast<object>().ToArray()).ToList())
                    yield return fila;
            }
        }

        internal static List<Fila> Repartir(IEnumerable<EvidenciaProductiva.Trabajo> trabajos, decimal tasa)
        {
            var validos = trabajos.Where(t => t.Acredita && t.Total.GetValueOrDefault() > 0).ToList();
            var resultado = new List<Fila>();
            if (validos.Count == 0) return resultado;
            var areas = validos.GroupBy(t => t.Area).OrderBy(a => a.Key, StringComparer.Ordinal).ToArray();
            decimal total = validos[0].Total.Value;
            decimal bono = decimal.Round(total * tasa / 100m, 2, MidpointRounding.AwayFromZero);
            for (int i = 0; i < areas.Length; i++)
            {
                var participantes = areas[i].GroupBy(t => t.Persona).OrderBy(p => p.Key).ToArray();
                decimal valorArea = Cuota(total, i, areas.Length);
                decimal bonoArea = Cuota(bono, i, areas.Length);
                for (int j = 0; j < participantes.Length; j++)
                {
                    var persona = participantes[j];
                    var t = persona.OrderByDescending(p => p.Fecha).First();
                    resultado.Add(new Fila { Orden=t.Orden, Folio=t.Folio, Trabajo=t.Descripcion, Persona=t.Persona, Nombre=t.Nombre, Area=t.Area,
                        Fecha=t.Fecha, Cantidad=t.Cantidad, Medida=t.Medida, MetrosCuadrados=t.MetrosCuadrados, Minutos=persona.Max(p=>p.Minutos),
                        Actividades=string.Join(" · ",persona.Select(p=>p.Actividad).Distinct()), Importe=total,
                        Valor=Cuota(valorArea,j,participantes.Length), Bono=Cuota(bonoArea,j,participantes.Length),
                        Estado=t.EstadoOrden=="ENTREGADO"?"Pendiente de validar cobro":"Estimado" });
                }
            }
            return resultado;
        }

        private static decimal Cuota(decimal importe, int indice, int partes)
        {
            decimal centavos = decimal.Round(importe * 100m, 0);
            decimal baseCuota = decimal.Floor(centavos / partes);
            return (baseCuota + (indice < centavos % partes ? 1 : 0)) / 100m;
        }

        public sealed class Fila
        {
            public int Orden { get; set; }
            public int Persona { get; set; }
            public string Folio { get; set; }
            public string Trabajo { get; set; }
            public string Nombre { get; set; }
            public string Area { get; set; }
            public string Actividades { get; set; }
            public string Medida { get; set; }
            public decimal? MetrosCuadrados { get; set; }
            public DateTime Fecha { get; set; }
            public int? Cantidad { get; set; }
            public int? Minutos { get; set; }
            public decimal Importe { get; set; }
            public decimal Valor { get; set; }
            public decimal Bono { get; set; }
            public string Estado { get; set; }
        }

        public sealed class Autorizada
        {
            public int Orden { get; set; }
            public int Persona { get; set; }
            public string Area { get; set; }
            public string Nombre { get; set; }
            public decimal Importe { get; set; }
            public decimal Valor { get; set; }
            public decimal Bono { get; set; }
            public DateTime? Pago { get; set; }
        }
    }
}
