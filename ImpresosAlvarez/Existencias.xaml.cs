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
    /// Lógica de interacción para Existencias.xaml
    /// </summary>
    public partial class Existencias : Window
    {
        List<Categorias> categorias;
        internal Usuarios Usuario {get;set;}
        List<Insumos> insumos;
        public Existencias()
        {
            InitializeComponent();
            MaterialesDesarrollo.ConectarTeclado(Buscar, dgInsumos);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.ConsultarInventario(Usuario)) { Close(); return; }
            if (!MaterialesDesarrollo.AdminInventario(Usuario))
                foreach (var boton in new[] { btnControlCategorias, btnNuevoInsumo, btnModificarInsumo, btnEliminarInsumo,
                    btnImportarPapel, btnTarifaCorte, btnNivelesCosto })
                    boton.Visibility = Visibility.Collapsed;
            try
            {
                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    categorias = dbContext.Categorias.OrderBy(c=>c.nombre).ToList();
                    categorias.Insert(0,new Categorias{id_categoria=0,nombre="Todas"});
                    cbCategorias.ItemsSource = categorias;
                    cbCategorias.SelectedValuePath = "id_categoria";
                    cbCategorias.DisplayMemberPath = "nombre";
                    cbCategorias.SelectedIndex=0;
                }
            }
            catch (Exception exc)
            {
                MessageBox.Show(exc.Message);
            }
        }

        private void btnCerrar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void cbCategorias_SelectionChanged(object sender,SelectionChangedEventArgs e) { if(IsLoaded)ActualizarListaInsumos(); }
        private void Buscar_TextChanged(object sender,TextChangedEventArgs e) { if(IsLoaded)Mostrar(); }

        public void ActualizarListaInsumos()
        {
            int categoria=(cbCategorias.SelectedItem as Categorias)?.id_categoria??0;
            using(var db=new ImpresosBDEntities())
                insumos=db.Insumos.Where(i=>categoria==0||i.id_categoria==categoria).OrderBy(i=>i.descripcion).ToList();
            CatalogoPapel.Enriquecer(insumos);
            var control=MaterialesDesarrollo.Consultar().ToDictionary(x=>x.Id);
            foreach(var fila in insumos)if(control.TryGetValue(fila.id_insumo,out var ficha))fila.ControlStock=ficha;
            Mostrar();
        }

        private void Mostrar()
        {
            if(insumos==null)return;
            string texto=Buscar.Text.Trim();
            dgInsumos.ItemsSource=insumos.Where(i=>MaterialesDesarrollo.CoincideMaterial(texto,
               i.id_insumo, i.descripcion, i.Papel?.Grupo, i.MedidasCatalogo, i.GramajeCatalogo, i.UnidadCatalogo,
               categorias.FirstOrDefault(c => c.id_categoria == i.id_categoria)?.nombre)).ToList();
        }

        private void ImportarExcel(object sender,RoutedEventArgs e)
        {
            if(!MaterialesDesarrollo.AdminInventario(Usuario))return;
            var elegir=new Microsoft.Win32.OpenFileDialog{Filter="Excel (*.xlsx)|*.xlsx",CheckFileExists=true};
            if(elegir.ShowDialog(this)!=true)return;
            try
            {
                var vista=CatalogoPapel.ImportarArchivo(elegir.FileName,false,false);
                var dialogo=new Window{Owner=this,Title="Revisar importación · Papel",Width=920,Height=570,
                    WindowStartupLocation=WindowStartupLocation.CenterOwner};
                var panel=new DockPanel{Margin=new Thickness(10)};
                var opciones=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,7,0,0)};
                var precios=new CheckBox{Content="Actualizar precios existentes cuando el Excel sea claro",Margin=new Thickness(0,0,12,0)};
                var aplicar=new Button{Content="Aplicar importación",Margin=new Thickness(4),Padding=new Thickness(14,3,14,3)};
                opciones.Children.Add(precios);opciones.Children.Add(aplicar);
                DockPanel.SetDock(opciones,Dock.Bottom);panel.Children.Add(opciones);
                panel.Children.Add(new ListBox{ItemsSource=vista});dialogo.Content=panel;
                aplicar.Click+=(s,args)=>{
                    try{
                        var informe=CatalogoPapel.ImportarArchivo(elegir.FileName,true,precios.IsChecked==true);
                        ActualizarListaInsumos();
                        panel.Children.OfType<ListBox>().Single().ItemsSource=informe;
                        aplicar.IsEnabled=precios.IsEnabled=false;
                        aplicar.Content="Importación aplicada";
                    }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Inventario");}
                };
                dialogo.ShowDialog();
            }
            catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Inventario");}
        }

        private void ConfigurarFicha(object sender,RoutedEventArgs e)
        {
            if(!MaterialesDesarrollo.AdminInventario(Usuario)||!(dgInsumos.SelectedItem is Insumos producto))return;
            var ficha=MaterialesDesarrollo.Consultar().Single(x=>x.Id==producto.id_insumo);
            var w=new Window{Owner=this,Title="Inventario · "+producto.descripcion,Width=410,Height=390,
                WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new StackPanel{Margin=new Thickness(16)};
            var campos=new Dictionary<string,TextBox>{
                {"Costo de adquisición",new TextBox{Text=ficha.Costo?.ToString()??""}},
                {"Stock mínimo",new TextBox{Text=ficha.Minimo?.ToString()??""}},
                {"Stock objetivo",new TextBox{Text=ficha.Objetivo?.ToString()??""}},
                {"Proveedor",new TextBox{Text=ficha.Proveedor??"",MaxLength=90}},
                {"Unidad",new TextBox{Text=ficha.Unidad??"",MaxLength=24}}
            };
            foreach(var campo in campos){panel.Children.Add(new TextBlock{Text=campo.Key,Margin=new Thickness(0,6,0,1)});panel.Children.Add(campo.Value);}
            var guardar=new Button{Content="Guardar",Margin=new Thickness(0,10,0,0),IsDefault=true};
            guardar.Click+=(origen,args)=>{
                try{
                    decimal? Numero(string etiqueta)=>string.IsNullOrWhiteSpace(campos[etiqueta].Text)?(decimal?)null:decimal.Parse(campos[etiqueta].Text);
                    MaterialesDesarrollo.Configurar(Usuario,producto.id_insumo,Numero("Costo de adquisición"),Numero("Stock mínimo"),
                        Numero("Stock objetivo"),campos["Proveedor"].Text,campos["Unidad"].Text);
                    w.DialogResult=true;
                }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Inventario");}
            };
            panel.Children.Add(guardar);w.Content=panel;w.ShowDialog();
        }

        private void ConfigurarTarifa(object sender,RoutedEventArgs e)
        {
            if(Usuario?.tipo!="ADMIN"&&Usuario?.tipo!="INVENTARIO")return;
            var visor=new Window{Owner=this,Title="Tarifa de corte de papel",Width=340,Height=165,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new StackPanel{Margin=new Thickness(15)};
            var entrada=new TextBox{Text=CatalogoPapel.Tarifa().ToString("0.00"),Margin=new Thickness(0,4,0,8)};
            panel.Children.Add(new TextBlock{Text="Cargo por servicio de corte"});panel.Children.Add(entrada);
            var guardar=new Button{Content="Guardar",IsDefault=true};
            guardar.Click+=(o,a)=>{
                if(decimal.TryParse(entrada.Text,out decimal tarifa)&&tarifa>=0&&tarifa<=100000)
                {CatalogoPapel.Tarifa(tarifa);visor.DialogResult=true;}
            };
            panel.Children.Add(guardar);visor.Content=panel;visor.ShowDialog();
        }

        private void btnNuevoInsumo_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.AdminInventario(Usuario)) return;
            ControlInsumo nuevo = new ControlInsumo(this, "NUEVO", null);
            nuevo.ShowDialog();
        }

        private void btnModificarInsumo_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.AdminInventario(Usuario)) return;
            if (dgInsumos.SelectedItem != null)
            {
                Insumos i = (Insumos)dgInsumos.SelectedItem;
                ControlInsumo mod = new ControlInsumo(this, "MODIFICAR", i);
                mod.ShowDialog();
            } 
            else
            {
                MessageBox.Show("No ha elegido un insumo.");
            }
        }

        private void btnVerMovimientos_Click(object sender, RoutedEventArgs e)
        {
            if (dgInsumos.SelectedItem != null)
            {
                Insumos Insumo = (Insumos)dgInsumos.SelectedItem;
                MovimientosInventario movimientos = new MovimientosInventario(Insumo);
                movimientos.ShowDialog();
            }
        }
        private void btnControlCategorias_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.AdminInventario(Usuario)) return;
            AdministrarCategorias admin = new AdministrarCategorias();
            admin.ShowDialog();
        }

        private void btnEliminarInsumo_Click(object sender, RoutedEventArgs e)
        {
            if (!MaterialesDesarrollo.AdminInventario(Usuario)) return;
            if (dgInsumos.SelectedItem != null)
            {
                Insumos i = (Insumos)dgInsumos.SelectedItem;
                MessageBoxResult result = MessageBox.Show($"¿Está seguro de eliminar el insumo '{i.descripcion}'?", "Confirmar eliminación", MessageBoxButton.YesNo, MessageBoxImage.Warning);
                if (result == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                        {
                            // Verificar si el insumo tiene movimientos asociados
                            var movimientosAsociados = dbContext.DetalleFactura.Count(m => m.id_articulo == i.id_insumo);
                            if (movimientosAsociados > 0)
                            {
                                MessageBox.Show($"No se puede eliminar el insumo porque tiene {movimientosAsociados} movimiento(s) asociado(s).", 
                                    "Advertencia", MessageBoxButton.OK, MessageBoxImage.Warning);
                                return;
                            }
                            dbContext.Insumos.Attach(i);
                            i.estado = "INACTIVO";
                            dbContext.SaveChanges();
                        }
                        ActualizarListaInsumos();
                    }
                    catch (Exception exc)
                    {
                        MessageBox.Show(exc.Message);
                    }
                }
            }
        }
    }
}
