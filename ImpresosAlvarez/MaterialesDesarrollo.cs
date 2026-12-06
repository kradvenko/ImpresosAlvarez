using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ImpresosAlvarez
{
    internal static class MaterialesDesarrollo
    {
        internal static bool AdminInventario(Usuarios u) => u?.tipo=="ADMIN" || u?.tipo=="INVENTARIO";
        internal static bool Entradas(Usuarios u) => AdminInventario(u)||ProduccionDesarrollo.PuedeOperar(u,"IMPRESION")||
            ProduccionDesarrollo.PuedeOperar(u,"TERMINADO");
        internal static bool ConsultarInventario(Usuarios u) => AdminInventario(u) ||
            u?.tipo == "RECEPCION" || Login.ActorDeDiseno(u) != null ||
            ProduccionDesarrollo.PuedeOperar(u,"IMPRESION") || ProduccionDesarrollo.PuedeOperar(u,"TERMINADO");

        internal static bool EntradasCosto(Usuarios u) => AdminInventario(u);

        internal static bool CoincideMaterial(string consulta, params object[] atributos)
        {
            string ficha = string.Join(" ", atributos);
            var comparar = FlujoDisenoPruebas.Cultura.CompareInfo;
            const CompareOptions opciones = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
            return (consulta ?? "").Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                .All(palabra => comparar.IndexOf(ficha, palabra, opciones) >= 0);
        }

        internal static void ConectarTeclado(TextBox buscar, Selector resultado, Action confirmar = null)
        {
            buscar.PreviewKeyDown += (s,e) =>
            {
                if ((e.Key != Key.Down && e.Key != Key.Enter) || resultado.Items.Count == 0) return;
                if (resultado.SelectedIndex < 0) resultado.SelectedIndex = 0;
                if (e.Key == Key.Enter && confirmar != null) confirmar();
                else
                {
                    if (resultado is DataGrid tabla) tabla.ScrollIntoView(resultado.SelectedItem);
                    else if (resultado is ListBox lista) lista.ScrollIntoView(resultado.SelectedItem);
                    resultado.UpdateLayout();
                    (resultado.ItemContainerGenerator.ContainerFromItem(resultado.SelectedItem) as Control)?.Focus();
                }
                e.Handled = true;
            };
            resultado.PreviewKeyDown += (s,e) =>
            {
                if (e.Key != Key.Enter || confirmar == null || resultado.SelectedItem == null) return;
                e.Handled = true;
                confirmar();
            };
        }

        internal static List<Existencia> Consultar()
        {
            using(var db=new ImpresosBDEntities())return db.Database.SqlQuery<Existencia>(@"
SELECT i.id_insumo AS Id,i.descripcion AS Producto,i.stock AS Stock,p.costo AS Costo,p.minimo AS Minimo,p.objetivo AS Objetivo,
 p.proveedor AS Proveedor,COALESCE(NULLIF(p.unidad,N''),c.unidad,N'') AS Unidad,
 COALESCE(c.grupo,g.nombre,N'') AS Categoria,c.gramaje AS Gramaje,c.medidas AS Medidas,c.observacion AS Observacion
FROM dbo.Insumos i LEFT JOIN dbo.ControlStockPruebas p ON p.id_insumo=i.id_insumo
LEFT JOIN dbo.Categorias g ON g.id_categoria=i.id_categoria
LEFT JOIN dbo.CatalogoPapelPruebas c ON c.id_insumo=i.id_insumo WHERE i.estado=N'ACTIVO' ORDER BY i.descripcion;").ToList();
        }

        internal static void Configurar(Usuarios actor,int id,decimal? costo,decimal? minimo,decimal? objetivo,string proveedor,string unidad)
        {
            if(!AdminInventario(actor))throw new InvalidOperationException("Requiere Inventario o Administración.");
            if(costo<0||minimo<0||objetivo<0||objetivo<minimo)throw new InvalidOperationException("Revisa costo y niveles.");
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                db.Database.ExecuteSqlCommand(@"UPDATE dbo.ControlStockPruebas WITH(UPDLOCK,HOLDLOCK)
SET costo=@c,minimo=@m,objetivo=@o,proveedor=@p,unidad=@u WHERE id_insumo=@id;
IF @@ROWCOUNT=0 INSERT dbo.ControlStockPruebas(id_insumo,costo,minimo,objetivo,proveedor,unidad) VALUES(@id,@c,@m,@o,@p,@u);",
                    P("@id",id),P("@c",costo),P("@m",minimo),P("@o",objetivo),P("@p",proveedor),P("@u",unidad));
                tx.Commit();
            }
        }

        internal static void Registrar(Usuarios actor,string area,int? orden,string folio,IList<Renglon> lista,Guid operacion)
        {
            if (!AccesosAreaDesarrollo.Vigente(actor)) throw new InvalidOperationException("Identidad sin permiso vigente. Vuelve a iniciar sesión.");
            if(lista.Count==0)throw new InvalidOperationException("Agrega al menos un renglón.");
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if(db.Database.SqlQuery<int>("SELECT COUNT(*) FROM dbo.MovimientoMaterialPruebas WITH(UPDLOCK,HOLDLOCK) WHERE operacion=@op",P("@op",operacion)).Single()>0)
                {tx.Commit();return;}
                string etapa=area=="PLOTTER"?"DISEÑO":area;
                if(orden.HasValue && !db.Ordenes.Any(o=>o.id_orden==orden && o.estado==etapa))
                    throw new InvalidOperationException("El folio salió del área. Vuelve a consultarlo.");
                for(int n=0;n<lista.Count;n++)
                {
                    var item=lista[n];
                    bool entrada=item.Tipo=="Entrada", ajuste=item.Tipo=="Ajuste de conteo", justifica=item.Tipo=="Sin material nuevo";
                    if (!new[]{"Entrada","Ajuste de conteo","Consumo","Merma","Devolución","Sin material nuevo"}.Contains(item.Tipo))
                        throw new InvalidOperationException("El movimiento seleccionado no es válido.");
                    if ((item.Costo.HasValue && !EntradasCosto(actor)) ||
                        (entrada&&!Entradas(actor))||(ajuste&&!AdminInventario(actor))||
                        (!entrada&&!ajuste&&!AdminInventario(actor)&&(!orden.HasValue||
                             (etapa=="DISEÑO" ? Login.ActorDeDiseno(actor)==null : !ProduccionDesarrollo.PuedeOperar(actor,area)))))
                        throw new InvalidOperationException("Sesión sin permiso para registrar este movimiento.");
                    if((justifica||ajuste||item.Tipo=="Merma")&&string.IsNullOrWhiteSpace(item.Motivo))
                        throw new InvalidOperationException("Indica el motivo del movimiento.");
                    if(!justifica && (!item.Id.HasValue || (ajuste?item.Cantidad<0:item.Cantidad<=0)))
                        throw new InvalidOperationException("Indica material y cantidad válidos.");
                    string producto=null;
                    double? antes=null, despues=null;
                    if(!justifica)
                    {
                        var ficha=db.Database.SqlQuery<StockFila>("SELECT stock,descripcion FROM dbo.Insumos WITH(UPDLOCK,HOLDLOCK) WHERE id_insumo=@id AND estado=N'ACTIVO';",
                            P("@id",item.Id)).Single();
                        producto=ficha.descripcion; antes=ficha.stock;
                        if(!ajuste&&!antes.HasValue)
                            throw new InvalidOperationException("Registra primero el conteo real de "+producto+".");
                        bool suma=entrada||item.Tipo=="Devolución";
                        if(orden.HasValue && item.Tipo=="Consumo" && db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.MovimientoMaterialPruebas WHERE id_orden=@id AND id_insumo=@i AND tipo=N'Consumo';",
                            P("@id",orden),P("@i",item.Id)).Single()>0 && string.IsNullOrWhiteSpace(item.Motivo))
                            throw new InvalidOperationException("Este material ya se descontó en el folio, incluso si lo registró otra área. Agrega un motivo únicamente si consumiste material adicional.");
                        despues=ajuste?(double)item.Cantidad:antes+(suma?1:-1)*(double)item.Cantidad;
                        if(despues<0)throw new InvalidOperationException("Cantidad insuficiente en "+producto+". Registra un ajuste autorizado si el conteo difiere.");
                        db.Database.ExecuteSqlCommand("UPDATE dbo.Insumos SET stock=@stock WHERE id_insumo=@id",P("@stock",despues),P("@id",item.Id));
                        double cambio=despues.Value-(antes??0);
                        if(cambio>0)db.EntradasInventario.Add(new EntradasInventario{fecha=DateTime.Now,id_insumo=item.Id,
                            cantidad=cambio,proveedor=item.Proveedor,factura=item.Referencia,descripcion_insumo=producto});
                        if(cambio<0)db.SalidasInventario.Add(new SalidasInventario{fecha=DateTime.Now,id_insumo=item.Id,
                            cantidad=-cambio,orden_trabajo=folio,factura=item.Referencia,descripcion=producto});
                    }
                    db.Database.ExecuteSqlCommand(@"
INSERT dbo.MovimientoMaterialPruebas(operacion,renglon,id_insumo,id_orden,id_actor,area,tipo,cantidad,antes,despues,costo,proveedor,referencia,motivo)
VALUES(@op,@n,@i,@orden,@actor,@area,@tipo,@q,@a,@d,@c,@p,@r,@m);",
                        P("@op",operacion),P("@n",n),P("@i",item.Id),P("@orden",orden),P("@actor",actor.id_usuario),P("@area",area),
                        P("@tipo",item.Tipo),P("@q",justifica?(decimal?)null:item.Cantidad),P("@a",antes),P("@d",despues),P("@c",item.Costo),
                        P("@p",item.Proveedor),P("@r",item.Referencia),P("@m",item.Motivo));
                    if(entrada && item.Costo.HasValue)
                        db.Database.ExecuteSqlCommand(@"UPDATE dbo.ControlStockPruebas SET costo=@c,proveedor=COALESCE(@p,proveedor) WHERE id_insumo=@id;
IF @@ROWCOUNT=0 INSERT dbo.ControlStockPruebas(id_insumo,costo,proveedor) VALUES(@id,@c,@p);",P("@id",item.Id),P("@c",item.Costo),P("@p",item.Proveedor));
                }
                db.SaveChanges();
                tx.Commit();
            }
        }

        private static SqlParameter P(string nombre,object valor)=>new SqlParameter(nombre,valor??DBNull.Value);
        public sealed class StockFila { public double? stock{get;set;} public string descripcion{get;set;} }
        public sealed class Existencia
        {
            public int Id{get;set;} public string Producto{get;set;} public double? Stock{get;set;}
            public decimal? Costo{get;set;} public decimal? Minimo{get;set;} public decimal? Objetivo{get;set;}
            public string Proveedor{get;set;} public string Unidad{get;set;}
            public string Categoria {get;set;}
            public int? Gramaje {get;set;}
            public string Medidas {get;set;}
            public string Observacion {get;set;}
            public string Ficha => string.Join(" · ", new[] { "#" + Id, Producto, Categoria,
                Gramaje.HasValue ? Gramaje + " g" : null, Medidas, Unidad, Stock.HasValue ? Stock + " disponibles" : "Sin conteo" }
                .Where(texto => !string.IsNullOrWhiteSpace(texto)));
            public string Estado=>!Stock.HasValue?"Sin conteo":Stock<=0?"Agotado":!Minimo.HasValue?"Sin mínimo":
                (decimal)Stock<=Minimo?"Rojo":(decimal)Stock<=Minimo.Value*1.25m?"Amarillo":"Verde";
            public decimal? Sugerido=>Objetivo.HasValue&&Stock.HasValue?Math.Max(0,Objetivo.Value-(decimal)Stock.Value):(decimal?)null;
        }
        public sealed class Renglon
        {
            internal int? Id;
            public string Producto{get;set;} public string Tipo{get;set;} public decimal Cantidad{get;set;}
            public decimal? Costo{get;set;} public string Proveedor{get;set;} public string Referencia{get;set;} public string Motivo{get;set;}
        }

        internal static void Abrir(Window padre,Usuarios actor,string area,int? orden,string folio,string modo)
        {
            if (!ConsultarInventario(actor) || (modo == "Entrada" && !Entradas(actor)) ||
                ((modo == "Conteo" || modo == "Compras") && !AdminInventario(actor)))
                throw new InvalidOperationException("Sesión sin permiso para esta función de Inventario.");
            var w=new Window{Owner=padre,Title=(modo=="Compras"?"Materiales por pedir":"Registro de materiales")+EntornoAprobado.EtiquetaPruebas,
                Width=880,Height=630,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            if(modo=="Compras")
            {
                var datos=Consultar().Where(x=>x.Estado=="Agotado"||x.Estado=="Rojo")
                    .OrderBy(x=>x.Estado!="Agotado").ThenByDescending(x=>x.Sugerido).ToList();
                w.Content=new DataGrid{IsReadOnly=true,ItemsSource=datos,Margin=new Thickness(12)};
                w.ShowDialog();return;
            }
            var panel=new StackPanel{Margin=new Thickness(12)};
            var catalogo=Consultar();
            if (orden.HasValue)
            {
                using (var db = new ImpresosBDEntities())
                {
                    var previo = db.Database.SqlQuery<string>(@"
SELECT m.area+N' · '+m.tipo+N' · '+COALESCE(i.descripcion,N'Justificación')+
 CASE WHEN m.cantidad IS NULL THEN N'' ELSE N' · '+CONVERT(nvarchar(40),m.cantidad) END
FROM dbo.MovimientoMaterialPruebas m LEFT JOIN dbo.Insumos i ON i.id_insumo=m.id_insumo
WHERE m.id_orden=@p0 ORDER BY m.instante_utc,m.id_movimiento;",orden.Value).ToList();
                    if (previo.Count>0)
                        panel.Children.Add(new Expander { Header="Materiales ya registrados en este folio", Content=
                            new ListBox { ItemsSource=previo, MaxHeight=105 }, Margin=new Thickness(0,3,0,4) });
                }
            }
            var buscar = new TextBox { Name = "BuscarMaterial", ToolTip = "Nombre, categoría, gramaje, medida o código" };
            var producto = new ListBox { Name = "ResultadosMaterial", Height = 114, DisplayMemberPath = "Ficha",
                ItemsSource = catalogo };
            var tipo=new ComboBox{ItemsSource=modo=="Entrada"?new[]{"Entrada"}:modo=="Conteo"?new[]{"Ajuste de conteo"}:
                new[]{"Consumo","Merma","Devolución","Sin material nuevo"},SelectedIndex=0};
            var cantidad=new TextBox(); var costo=new TextBox{MaxLength=20};var proveedor=new TextBox{MaxLength=90};
            var referencia=new TextBox{MaxLength=60};var motivo=new TextBox{MaxLength=300};
            Action<string,Control> campo=(nombre,control)=>{panel.Children.Add(new TextBlock{Text=nombre,Margin=new Thickness(0,3,0,1)});panel.Children.Add(control);};
            if(!string.IsNullOrEmpty(folio))panel.Children.Add(new TextBlock{Text="Folio "+folio+" · "+area});
            var ficha = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,4,0,4) };
            ScrollViewer.SetHorizontalScrollBarVisibility(producto, ScrollBarVisibility.Auto);
            buscar.TextChanged += (s,e) =>
            {
                producto.ItemsSource = catalogo.Where(x => CoincideMaterial(buscar.Text, x.Id, x.Producto, x.Categoria, x.Gramaje, x.Medidas, x.Unidad, x.Observacion)).ToList();
                producto.SelectedIndex = producto.Items.Count > 0 ? 0 : -1;
            };
            ConectarTeclado(buscar, producto, () => cantidad.Focus());
            producto.SelectionChanged += (s,e) =>
            {
                var item = producto.SelectedItem as Existencia;
                ficha.Text = item == null ? "Sin resultados." : item.Ficha +
                    (string.IsNullOrWhiteSpace(item.Observacion) ? "" : " · " + item.Observacion);
            };
            campo("Tipo",tipo);
            campo("Buscar material",buscar);
            panel.Children.Add(producto);
            panel.Children.Add(ficha);
            campo("Cantidad en su unidad de inventario",cantidad);
            w.Loaded += (s,e) => buscar.Focus();
            if(modo=="Entrada"){if(EntradasCosto(actor))campo("Costo de adquisición unitario",costo);campo("Proveedor",proveedor);campo("Factura o referencia",referencia);}
            campo("Observación y justificación",motivo);
            var tabla=new DataGrid{Height=124,IsReadOnly=true};var lista=new List<Renglon>();
            var agregar=new Button{Content="Agregar a la lista",Margin=new Thickness(0,4,0,4)};
            var guardar=new Button{Content="Guardar movimientos",Margin=new Thickness(0,4,0,4)};
            var operacion=Guid.NewGuid();
            agregar.Click+=(s,e)=>{
                var seleccionado=producto.SelectedItem as Existencia;
                string movimiento=tipo.SelectedItem as string;
                bool sin=movimiento=="Sin material nuevo";
                decimal.TryParse(cantidad.Text,out decimal q);
                decimal? costoValor=null;
                if(!string.IsNullOrWhiteSpace(costo.Text))
                {
                    if(!decimal.TryParse(costo.Text,out decimal c)||c<0)
                    {MessageBox.Show("Costo inválido.");return;}costoValor=c;
                }
                if(!sin&&(seleccionado==null||!decimal.TryParse(cantidad.Text,out q)||(modo=="Conteo"?q<0:q<=0)))
                {MessageBox.Show("Completa el producto y la cantidad.");return;}
                lista.Add(new Renglon {Id=sin?(int?)null:seleccionado?.Id,Producto=sin?"Justificación":seleccionado.Producto,
                    Tipo=movimiento,Cantidad=q,Costo=costoValor,Proveedor=proveedor.Text,Referencia=referencia.Text,Motivo=motivo.Text});
                tabla.ItemsSource=null;tabla.ItemsSource=lista;cantidad.Clear();
            };
            guardar.Click+=(s,e)=>{try{Registrar(actor,area,orden,folio,lista,operacion);w.DialogResult=true;}
                catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Materiales");}};
            panel.Children.Add(agregar);panel.Children.Add(tabla);panel.Children.Add(guardar);
            w.Content=new ScrollViewer{Content=panel};w.ShowDialog();
        }
    }
}