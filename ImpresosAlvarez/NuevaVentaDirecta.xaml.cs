using ImpresosAlvarez.Clases;
using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ImpresosAlvarez
{
    public partial class NuevaVentaDirecta : Window
    {
        private readonly MainWindow padre;
        private readonly List<VentaDirectaItem> partidas = new List<VentaDirectaItem>();
        private readonly Guid operacion = Guid.NewGuid();
        private List<Insumos> insumos;
        private Dictionary<int,string> nombresCategoria;
        private string folioGuardado;
        internal bool PuedeEditarPrecio => padre.CurrentUser?.tipo=="ADMIN";

        public NuevaVentaDirecta(MainWindow parentWindow)
        {
            InitializeComponent();
            MaterialesDesarrollo.ConectarTeclado(BuscarInsumo, dgInsumos, AgregarInsumoSeleccionado);
            padre=parentWindow;
        }

        private void Window_Loaded(object sender,RoutedEventArgs e)
        {
            try
            {
                Dictionary<int,CatalogoPapel.Informacion> catalogo=CatalogoPapel.Consultar().ToDictionary(m=>m.Id);
                using(var db=new ImpresosBDEntities())
                {
                    var categorias=db.Categorias.AsNoTracking().OrderBy(c=>c.nombre).ToList();
                    nombresCategoria=categorias.ToDictionary(c=>c.id_categoria,c=>c.nombre);
                    insumos=db.Insumos.AsNoTracking().Where(i=>i.estado=="ACTIVO").OrderBy(i=>i.descripcion).ToList();
                    foreach(var insumo in insumos) if(catalogo.TryGetValue(insumo.id_insumo,out var papel))insumo.Papel=papel;
                    categorias.Insert(0,new Categorias{id_categoria=0,nombre="Todas"});
                    cbCategorias.DisplayMemberPath="nombre";
                    cbCategorias.ItemsSource=categorias;
                    cbCategorias.SelectedIndex=0;
                    ClienteVenta.ItemsSource=db.Clientes.AsNoTracking().OrderBy(c=>c.pseudonimo).ToList();
                }
            }
            catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Venta Directa");}
        }

        private void cbCategorias_SelectionChanged(object sender,SelectionChangedEventArgs e) => MostrarInsumos();
        private void BuscarInsumo_TextChanged(object sender,TextChangedEventArgs e) => MostrarInsumos();

        private void MostrarInsumos()
        {
            if(insumos==null||BuscarInsumo==null||dgInsumos==null)return;
            int categoria=(cbCategorias.SelectedItem as Categorias)?.id_categoria??0;
            var criterio=BuscarInsumo.Text.Trim();
            dgInsumos.ItemsSource=insumos.Where(i=>(categoria==0||i.id_categoria==categoria)&&
                MaterialesDesarrollo.CoincideMaterial(criterio, i.id_insumo, i.descripcion, i.Papel?.Grupo,
                    i.MedidasCatalogo, i.GramajeCatalogo, i.UnidadCatalogo,
                    i.id_categoria.HasValue&&nombresCategoria.TryGetValue(i.id_categoria.Value,out string c)?c:"")).ToList();
        }

        private void btnModificar_Click(object sender,RoutedEventArgs e)
        {
            if(folioGuardado==null && dgVenta.SelectedItem is VentaDirectaItem item)
                Editar(item,insumos.Single(i=>i.id_insumo==item.id_insumo));
        }

        private void dgInsumos_MouseDoubleClick(object sender,MouseButtonEventArgs e) => AgregarInsumoSeleccionado();

        private void AgregarInsumoSeleccionado()
        {
            if(folioGuardado!=null || !(dgInsumos.SelectedItem is Insumos i))return;
            var revision=i.RevisionCatalogo??"";
            if(i.precio.GetValueOrDefault()<=0||revision.StartsWith("Precios contradictorios",StringComparison.Ordinal))
            { MessageBox.Show("Este insumo requiere confirmar el precio en Inventario.", "Venta Directa"); return; }
            var item=new VentaDirectaItem(i.id_insumo,i.descripcion,i.precio.Value,1) {PrecioPareja=i.Papel?.PrecioPareja};
            if(Editar(item,i)) {partidas.Add(item);ActualizarItems();}
        }

        private bool Editar(VentaDirectaItem partida,Insumos insumo)
        {
            var w=new Window{Title=insumo.descripcion,Owner=this,Width=500,Height=480,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};
            var panel=new StackPanel{Margin=new Thickness(16)};
            var papel=insumo.Papel;
            string unidad=papel?.Unidad??"UNIDAD";
            panel.Children.Add(new TextBlock{Text="Existencia física: "+(insumo.stock?.ToString()??"sin conteo")+
                " · "+unidad+(papel==null?"":" · "+papel.Disponibilidad),TextWrapping=TextWrapping.Wrap});
            if(!string.IsNullOrWhiteSpace(papel?.Observacion))
                panel.Children.Add(new TextBlock{Text=papel.Observacion,TextWrapping=TextWrapping.Wrap,MaxHeight=52});
            var cantidad=new TextBox{Text=partida.cantidad.ToString(),Margin=new Thickness(0,3,0,6)};
            panel.Children.Add(new TextBlock{Text="Cantidad de "+unidad.ToLowerInvariant()+" utilizada"});
            panel.Children.Add(cantidad);
            var forma=new ComboBox{Margin=new Thickness(0,3,0,6)};
            var cortes=new Dictionary<string,int>{{"Completo",1}};
            if(unidad=="PLIEGO")
            {
                foreach(var entrada in (papel?.Cortes??"").Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries))
                {
                    var valor=entrada.Split('=');
                    if(valor.Length==2&&int.TryParse(valor[1],out int rendimiento)&&rendimiento>0)
                        cortes[valor[0]+" · "+rendimiento+" pzas/pliego"]=rendimiento;
                }
                cortes["Medida especial"]=0;
            }
            forma.ItemsSource=cortes.Keys.ToList();
            forma.SelectedItem=cortes.Keys.FirstOrDefault(k=>k==partida.Corte || k.StartsWith(partida.Corte+" · "))??
                (partida.EsCorte&&cortes.ContainsKey("Medida especial")?"Medida especial":"Completo");
            panel.Children.Add(new TextBlock{Text="Presentación / corte"}); panel.Children.Add(forma);
            var medida=new TextBox{MaxLength=50,Text=partida.Corte??"",ToolTip="Medida especial (incluye unidad)"};
            var rendimientoEspecial=new TextBox{Text=partida.Rendimiento.ToString(),ToolTip="Rendimiento confirmado por pliego"};
            var especial=new StackPanel{Margin=new Thickness(0,0,0,7)};
            especial.Children.Add(new TextBlock{Text="Medida especial y piezas confirmadas por pliego"}); especial.Children.Add(medida);especial.Children.Add(rendimientoEspecial);panel.Children.Add(especial);
            var editable=new TextBox{Text=partida.precio.ToString(),IsReadOnly=!PuedeEditarPrecio};
            panel.Children.Add(new TextBlock{Text="Precio de venta por "+unidad.ToLowerInvariant()});panel.Children.Add(editable);
            decimal tarifa=unidad=="PLIEGO"?CatalogoPapel.Tarifa():0;
            var resumen=new TextBlock{Margin=new Thickness(0,9,0,9),FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap};
            panel.Children.Add(resumen);
            var aceptar=new Button{Content="Aplicar",Padding=new Thickness(10,4,10,4),HorizontalAlignment=HorizontalAlignment.Right,IsDefault=true};
            panel.Children.Add(aceptar);
            string tipo=null;
            int pliegos=0,r=1; decimal precio=0,servicio=0;
            Action refrescar=()=>{
                string opt=forma.SelectedItem as string;
                bool personalizada=opt=="Medida especial";
                especial.Visibility=personalizada?Visibility.Visible:Visibility.Collapsed;
                tipo=opt=="Completo"?null:personalizada?medida.Text.Trim():opt?.Split('·')[0].Trim();
                r=personalizada?(int.TryParse(rendimientoEspecial.Text,out int confirmado)?confirmado:0):opt!=null?cortes[opt]:0;
                servicio=opt=="Completo"?0:tarifa;
                aceptar.IsEnabled=int.TryParse(cantidad.Text,out pliegos)&&pliegos>0&&r>0&&
                    (long)pliegos*r<=int.MaxValue&&decimal.TryParse(editable.Text,out precio)&&precio>0&&(!personalizada||tipo.Length>0);
                if(!aceptar.IsEnabled){resumen.Text="Verifica la cantidad, el precio y el rendimiento.";return;}
                decimal total=(partida.PrecioPareja.HasValue&&precio==(decimal)partida.precio
                    ? pliegos/2*partida.PrecioPareja.Value+pliegos%2*precio : pliegos*precio)+servicio;
                resumen.Text=(pliegos*r)+" unidades resultantes · Corte "+servicio.ToString("C2")+" · Importe "+total.ToString("C2");
            };
            forma.SelectionChanged+=(s,e)=>refrescar();
            foreach(var campo in new[]{cantidad,medida,rendimientoEspecial,editable})campo.TextChanged+=(s,e)=>refrescar();
            aceptar.Click+=(s,e)=>{if(aceptar.IsEnabled)w.DialogResult=true;};
            w.Content=new ScrollViewer{Content=panel};
            refrescar();
            if(w.ShowDialog()!=true)return false;
            partida.cantidad=pliegos;
            if(precio!=(decimal)partida.precio)partida.PrecioPareja=null;
            partida.precio=(double)precio;partida.Corte=tipo;partida.Rendimiento=r;partida.TarifaAplicada=(double)servicio;
            partida.Calcular(); ActualizarItems();
            return true;
        }

        private void btnVender_Click(object sender,RoutedEventArgs e)
        {
            if(folioGuardado!=null)return;
            if(!(ClienteVenta.SelectedItem is Clientes cliente)||partidas.Count==0)
            {MessageBox.Show("Selecciona un cliente y agrega productos.","Venta Directa");return;}
            if(MessageBox.Show("¿Guardar la venta y generar su nota?","Venta Directa",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            btnVender.IsEnabled=false;
            try
            {
                folioGuardado=NotaVentaDesarrollo.Guardar(padre.CurrentUser,cliente.id_cliente,partidas,operacion);
                NumeroReimpresion.Text=folioGuardado;
                lblTotal.Content="Nota "+folioGuardado+" guardada";
                AbrirNota(folioGuardado);
            }
            catch(Exception ex)
            {
                MessageBox.Show((folioGuardado==null?"":"La nota "+folioGuardado+" quedó guardada. ")+ex.GetBaseException().Message,"Venta Directa");
            }
            finally{btnVender.IsEnabled=folioGuardado==null;}
        }

        private void btnReimprimirVenta_Click(object sender,RoutedEventArgs e)
        {
            try { if(!string.IsNullOrWhiteSpace(NumeroReimpresion.Text))AbrirNota(NumeroReimpresion.Text.Trim()); }
            catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Venta Directa");}
        }

        private static void AbrirNota(string folio) => ArchivosDePruebas.AbrirOrdenPdf(NotaVentaDesarrollo.Pdf(folio));
        private void btnCerrar_Click(object sender,RoutedEventArgs e) => Close();
        private void btnEliminar_Click(object sender,RoutedEventArgs e)
        {
            if(folioGuardado==null && dgVenta.SelectedItem is VentaDirectaItem item){partidas.Remove(item);ActualizarItems();}
        }
        public void ActualizarItems(){dgVenta.ItemsSource=null;dgVenta.ItemsSource=partidas;ActualizarTotal();}
        public void ActualizarTotal(){lblTotal.Content="Total: "+partidas.Sum(p=>p.total).ToString("C2");}
    }
}