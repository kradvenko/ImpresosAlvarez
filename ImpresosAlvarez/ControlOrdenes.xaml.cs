using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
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
    /// Lógica de interacción para ControlOrdenes.xaml
    /// </summary>
    public partial class ControlOrdenes : Window
    {
        Clientes _clienteElegido;
        String TipoBusqueda = "";
        List<Clientes> _clientes;
        public ControlOrdenes()
        {
            InitializeComponent();
        }

        private void BuscarOrdenes()
        {
            if (TipoBusqueda == "CLIENTE")
            {
                if (tbClientes.SelectedItem != null)
                {
                    _clienteElegido = (Clientes)tbClientes.SelectedItem;

                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    {
                        //_facturas = dbContext.Facturas.Where(F => F.IdCliente == _clienteElegido.IdCliente).ToList();

                        var comps = dbContext.Ordenes
                            .Join(
                                dbContext.Clientes,
                                orden => orden.id_cliente,
                                cli => cli.id_cliente,
                                (orden, cli) => new
                                {
                                    orden.id_cliente,
                                    orden.nombre_trabajo,
                                    orden.id_orden,
                                    orden.numero,
                                    orden.estado,
                                    orden.fecha_solicita,
                                    orden.total,
                                    Cliente = cli.nombre
                                }
                            )
                            .Where(F => F.id_cliente == _clienteElegido.id_cliente)
                            .OrderByDescending(F => F.id_orden)
                            .ToList();

                        dgOrdenes.ItemsSource = comps;
                    }
                }
            }
            else if (TipoBusqueda == "NUMERO")
            {
                int folio = int.Parse(tbNumero.Text);
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    //_facturas = dbContext.Facturas.Where(F => F.IdCliente == _clienteElegido.IdCliente).ToList();

                    var comps = dbContext.Ordenes
                        .Join(
                            dbContext.Clientes,
                            orden => orden.id_cliente,
                            cli => cli.id_cliente,
                            (orden, cli) => new
                            {
                                orden.id_cliente,
                                orden.nombre_trabajo,
                                orden.id_orden,
                                orden.numero,
                                orden.estado,
                                orden.fecha_solicita,
                                orden.total,
                                Cliente = cli.nombre
                            }
                        )
                        .Where(F => F.numero == folio)
                        .OrderByDescending(F => F.id_orden)
                        .ToList();

                    dgOrdenes.ItemsSource = comps;
                }
            }
            else if (TipoBusqueda == "FECHA")
            {
                try
                {
                    using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                    {
                        //_facturas = dbContext.Facturas.Where(F => F.Numero == folio.ToString()).ToList();
                        String fecha = dpFecha.SelectedDate.Value.ToString("dd/MM/yyyy");
                        //MessageBox.Show(dpFecha.SelectedDate.Value.Date.ToString());
                        var comps = dbContext.Ordenes
                            .Join(
                                dbContext.Clientes,
                                orden => orden.id_cliente,
                                cli => cli.id_cliente,
                                (orden, cli) => new
                                {
                                    orden.id_cliente,
                                    orden.nombre_trabajo,
                                    orden.id_orden,
                                    orden.numero,
                                    orden.estado,
                                    orden.fecha_solicita,
                                    orden.total,
                                    Cliente = cli.nombre
                                }
                            )
                            .Where(F => F.fecha_solicita == fecha)
                            .OrderByDescending(F => F.id_orden)
                            .ToList();
                        //MessageBox.Show(dpFecha.SelectedDate.ToString().Substring(0, 10));
                        dgOrdenes.ItemsSource = comps;
                    }
                }
                catch (Exception exc)
                {

                }
            }
        }

        private void tbClientes_SelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (tbClientes.SelectedItem != null)
            {
                TipoBusqueda = "CLIENTE";
                BuscarOrdenes();
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            btnCancelarOrden.Visibility=PuedeCancelar(MainWindow.MenuDelModulo(this)?.CurrentUser)?Visibility.Visible:Visibility.Collapsed;
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                _clientes = dbContext.Clientes.ToList();
                tbClientes.AutoCompleteSource = _clientes;
            }
        }

        private void tbNumero_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (tbNumero.Text.Length > 0)
                {
                    int x;
                    if (int.TryParse(tbNumero.Text, out x))
                    {
                        TipoBusqueda = "NUMERO";
                        BuscarOrdenes();
                    }
                }
            }
        }

        private void dpFecha_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dpFecha.SelectedDate != null)
            {
                TipoBusqueda = "FECHA";
                BuscarOrdenes();
            }
        }

        private void btnVerOrden_Click(object sender, RoutedEventArgs e)
        {
            if (dgOrdenes.SelectedItem != null)
            {
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    String idorden = dgOrdenes.SelectedItem.GetType().GetProperty("id_orden").GetValue(dgOrdenes.SelectedItem, null).ToString();
                    Ordenes f = dbContext.Ordenes.Where(F => F.id_orden.ToString() == idorden).First();

                    var usuario = MainWindow.MenuDelModulo(this)?.CurrentUser;
                    if (usuario?.tipo != "ADMIN" && usuario?.tipo != "RECEPCION") return;
                    var editor = new NuevaOrden(f.id_orden, usuario) { Owner = Owner ?? this };
                    editor.Closed+=(s,args)=>{if(IsLoaded && editor.OrdenGuardada)BuscarOrdenes();};
                    editor.Show();
                }
            }
            else
            {
                MessageBox.Show("Elija una orden.");
            }
        }

        private static bool PuedeCancelar(Usuarios actor) => (actor?.tipo=="ADMIN" || actor?.tipo=="RECEPCION") && AccesosAreaDesarrollo.Vigente(actor);

        public sealed class RiesgosCancelacion
        {
            public int Materiales {get;set;}
            public int Anticipo {get;set;}
            public int Notas {get;set;}
            public int Facturas {get;set;}
            public int Pagos {get;set;}
            public string Advertencia
            {
                get
                {
                    var riesgos=new System.Collections.Generic.List<string>();
                    if(Materiales>0)riesgos.Add("movimientos de materiales");
                    if(Anticipo>0)riesgos.Add("anticipo");
                    if(Notas>0)riesgos.Add("notas");
                    if(Facturas>0)riesgos.Add("facturas");
                    if(Pagos>0)riesgos.Add("pagos o parcialidades");
                    return riesgos.Count==0?"":"Esta orden tiene "+string.Join(", ",riesgos)+
                        ". Se conservarán todos los registros. La cancelación solo afecta la orden.";
                }
            }
        }

        private static RiesgosCancelacion Riesgos(ImpresosBDEntities db,int id) => db.Database.SqlQuery<RiesgosCancelacion>(@"
WITH facturas AS (
 SELECT id_factura FROM dbo.FacturaOrden WHERE id_orden=@p0
 UNION SELECT id_factura FROM dbo.DetalleFactura WHERE id_orden=@p0),
 notas AS (SELECT id_nota FROM dbo.NotaOrden WHERE id_orden=@p0)
SELECT (SELECT COUNT(*) FROM dbo.MovimientoMaterialPruebas WHERE id_orden=@p0) AS Materiales,
 CASE WHEN EXISTS(SELECT 1 FROM dbo.Ordenes WHERE id_orden=@p0 AND anticipo>0) THEN 1 ELSE 0 END AS Anticipo,
 (SELECT COUNT(*) FROM notas) AS Notas,(SELECT COUNT(*) FROM facturas) AS Facturas,
 (SELECT COUNT(*) FROM dbo.Pagos WHERE id_factura IN(SELECT id_factura FROM facturas))+
 (SELECT COUNT(*) FROM dbo.PagosNotas WHERE id_nota IN(SELECT id_nota FROM notas))+
 (SELECT COUNT(*) FROM dbo.Parcialidades WHERE id_factura IN(SELECT id_factura FROM facturas)) AS Pagos;",id).Single();

        private void CancelarOrden_Click(object sender,RoutedEventArgs e)
        {
            var actor=MainWindow.MenuDelModulo(this)?.CurrentUser;
            if(!PuedeCancelar(actor))return;
            object item=dgOrdenes.SelectedItem;
            if(!(item?.GetType().GetProperty("id_orden")?.GetValue(item) is int id))
            {MessageBox.Show(this,"Selecciona un folio de la lista.","Cancelar orden");return;}
            try
            {
                Ordenes orden;
                string advertencia;
                using(var db=new ImpresosBDEntities())
                {
                    orden=db.Ordenes.AsNoTracking().Single(o=>o.id_orden==id);
                    if(orden.estado=="CANCELADA")
                    {
                        var texto=db.Database.SqlQuery<string>(@"
SELECT CONCAT(u.nombre,N' · ',CONVERT(varchar(19),c.fecha_utc,120),N' UTC · ',c.motivo)
FROM dbo.CancelacionOrden c JOIN dbo.Usuarios u ON u.id_usuario=c.id_usuario WHERE c.id_orden=@p0",id).SingleOrDefault();
                        ReactivarOrden(id, orden.numero, actor, texto);
                        return;
                    }
                    if(orden.estado=="ENTREGADO"){MessageBox.Show(this,"La orden ya fue entregada.","Cancelar orden");return;}
                    advertencia=Riesgos(db,id).Advertencia;
                }
                var cuadro=new Window{Owner=this,Title="Cancelar orden #"+orden.numero,Width=515,
                    SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
                var panel=new StackPanel{Margin=new Thickness(16)};
                cuadro.Content=panel;
                panel.Children.Add(new TextBlock{Text=orden.nombre_trabajo,TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.Bold});
                if(advertencia.Length>0)panel.Children.Add(new TextBlock{Text=advertencia,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)});
                panel.Children.Add(new TextBlock{Text="Motivo obligatorio",Margin=new Thickness(0,12,0,4)});
                var motivo=new TextBox{Name="MotivoCancelacion",MaxLength=400,TextWrapping=TextWrapping.Wrap,MinHeight=54};
                panel.Children.Add(motivo);
                var confirmar=new Button{Name="ConfirmarCancelacion",Content="Confirmar cancelación",IsEnabled=false,Margin=new Thickness(0,10,0,0)};
                motivo.TextChanged+=(o,a)=>confirmar.IsEnabled=!string.IsNullOrWhiteSpace(motivo.Text);
                confirmar.Click+=(o,a)=>cuadro.DialogResult=true;
                panel.Children.Add(confirmar);
                panel.Children.Add(new Button{Content="Volver",IsCancel=true,Margin=new Thickness(0,5,0,0)});
                if(cuadro.ShowDialog()!=true || !PuedeCancelar(actor))return;
                using(var db=new ImpresosBDEntities())
                using(var tx=db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                {
                    if(Riesgos(db,id).Advertencia!=advertencia)
                    {MessageBox.Show(this,"Cambiaron los vínculos de la orden. Vuelve a revisar la advertencia.","Cancelar orden");return;}
                    int cambio=db.Database.SqlQuery<int>(@"
UPDATE dbo.Ordenes SET estado=N'CANCELADA'
WHERE id_orden=@p0 AND estado=@p1 AND estado NOT IN(N'CANCELADA',N'ENTREGADO');
DECLARE @cambio int=@@ROWCOUNT;
IF @cambio=1
BEGIN
 UPDATE dbo.CancelacionOrden SET id_usuario=@p2,estado_anterior=@p1,motivo=@p3,
  fecha_utc=SYSUTCDATETIME(),reactivada_utc=NULL WHERE id_orden=@p0;
 IF @@ROWCOUNT=0 INSERT dbo.CancelacionOrden(id_orden,id_usuario,estado_anterior,motivo) VALUES(@p0,@p2,@p1,@p3);
END;
SELECT @cambio;",
                        id,orden.estado,actor.id_usuario,motivo.Text.Trim()).Single();
                    if(cambio!=1)
                    {MessageBox.Show(this,"El estado cambió. Actualiza el folio.","Cancelar orden");return;}
                    tx.Commit();
                }
                BuscarOrdenes();
                FlujoDisenoPruebas.NotificarCambio();
            }
            catch(Exception ex){MessageBox.Show(this,ex.GetBaseException().Message,"Cancelar orden");}
        }

        private void ReactivarOrden(int id, double folio, Usuarios actor, string contexto)
        {
            if (string.IsNullOrWhiteSpace(contexto))
                throw new InvalidOperationException("No consta el departamento anterior del folio. Revisa su historial.");
            var cuadro = new Window { Owner = this, Title = "Reactivar orden #" + folio, Width = 500,
                SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var panel = new StackPanel { Margin = new Thickness(16) };
            cuadro.Content = panel;
            panel.Children.Add(new TextBlock { Text = contexto, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(new TextBlock { Text = "Motivo de reactivación (obligatorio)" });
            var motivo = new TextBox { MaxLength = 400, MinHeight = 45, TextWrapping = TextWrapping.Wrap };
            panel.Children.Add(motivo);
            var boton = new Button { Content = "Confirmar reactivación", IsDefault = true, IsEnabled = false };
            motivo.TextChanged += (s,e) => boton.IsEnabled = !string.IsNullOrWhiteSpace(motivo.Text);
            boton.Click += (s,e) => cuadro.DialogResult = true;
            panel.Children.Add(boton);
            panel.Children.Add(new Button { Content = "Volver", IsCancel = true });
            if (cuadro.ShowDialog() != true || !PuedeCancelar(actor)) return;
            using (var db = new ImpresosBDEntities())
            using (var tx = db.Database.BeginTransaction())
            {
                int cambios = db.Database.SqlQuery<int>(@"
DECLARE @estado nvarchar(50);
SELECT @estado=estado_anterior FROM dbo.CancelacionOrden WITH(UPDLOCK,HOLDLOCK)
 WHERE id_orden=@p0 AND reactivada_utc IS NULL;
IF @estado IS NULL BEGIN SELECT 0; RETURN; END;
UPDATE dbo.Ordenes SET estado=@estado WHERE id_orden=@p0 AND estado=N'CANCELADA';
IF @@ROWCOUNT<>1 BEGIN SELECT 0; RETURN; END;
INSERT dbo.ReactivacionOrden(id_orden,id_usuario,cancelada_utc,id_cancelador,motivo_cancelacion,motivo_reactivacion,estado_restaurado)
SELECT id_orden,@p1,fecha_utc,id_usuario,motivo,@p2,@estado FROM dbo.CancelacionOrden WHERE id_orden=@p0;
UPDATE dbo.CancelacionOrden SET reactivada_utc=SYSUTCDATETIME() WHERE id_orden=@p0;
SELECT 1;", id, actor.id_usuario, motivo.Text.Trim()).Single();
                if (cambios != 1) throw new InvalidOperationException("El folio cambió en otra estación.");
                tx.Commit();
            }
            BuscarOrdenes();
            FlujoDisenoPruebas.NotificarCambio();
        }

        private void btnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
