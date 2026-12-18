using ImpresosAlvarez.Clases;
using ImpresosAlvarez.Entity;
using iText.IO.Font.Constants;
using iText.IO.Image;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using iText.Layout.Properties;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para VerCotizaciones.xaml
    /// </summary>
    public partial class VerCotizaciones : Window
    {
        ObservableCollection<Clientes> _clientes;
        Clientes _clienteElegido;

        ObservableCollection<Obtener_Cotizaciones_Fecha_Result> _ordenesAnteriores;
        List<Ordenes> OrdenesAnteriores;

        ObservableCollection<CotizacionLlenado> _cotizacion;

        float _TotalNota = 0;
        string _NumeroNota = "";
        float _TotalAbonado = 0;

        public VerCotizaciones()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            dpFechaNota.SelectedDate = DateTime.Now;
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                _clientes = new ObservableCollection<Clientes>(dbContext.Clientes);
                tbClientes.AutoCompleteSource = _clientes;
                tbNumero.Text = dbContext.NumeroNota.Where(N => N.id_numeronota == 1).FirstOrDefault().numero;
            }

            _cotizacion = new ObservableCollection<CotizacionLlenado>();
            dgCotizacion.ItemsSource = null;
            dgCotizacion.ItemsSource = _cotizacion;

            dpFechaRecepcion.SelectedDate = DateTime.Now;
        }

        private void tbClientes_SelectedItemChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (tbClientes.SelectedItem != null)
            {
                _clienteElegido = (Clientes)tbClientes.SelectedItem;
                lblNombreCliente.Content = _clienteElegido.nombre;
                lblDireccionCliente.Content = _clienteElegido.domicilio + " " + _clienteElegido.colonia + " CP " + _clienteElegido.codigo_postal;
                lblLugar.Content = _clienteElegido.ciudad + " " + _clienteElegido.estado;
                lblRFC.Content = _clienteElegido.rfc;

                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    /*
                    _ordenesAnteriores = new ObservableCollection<Obtener_Cotizaciones_Fecha_Result>(dbContext.Obtener_Cotizaciones_Fecha(dpFechaRecepcion.SelectedDate.Value.ToShortDateString(), _clienteElegido.id_cliente).ToList());
                    dgNotasPasadas.ItemsSource = null;
                    dgNotasPasadas.ItemsSource = _ordenesAnteriores;
                    */
                    OrdenesAnteriores = dbContext.Ordenes.Where(O => (O.id_cliente == _clienteElegido.id_cliente) && ((O.tipo == "COTIZACION") && (O.estado != "CANCELADA"))).ToList();
                    dgNotasPasadas.ItemsSource = null;
                    dgNotasPasadas.ItemsSource = OrdenesAnteriores;
                }

                if (_clienteElegido.pseudonimo.Contains("VARIOS"))
                {
                    lblClienteGenerico.Content = "HA ELEGIDO A UN CLIENTE GENERICO, EN LA NOTA APARECERÁ EL SOLICITANTE.";
                } 
                else
                {
                    lblClienteGenerico.Content = "";
                }
            }
        }

        private void CalcularTotales()
        {
            double total = 0;
            foreach (CotizacionLlenado item in _cotizacion)
            {
                total = total + item.Importe;
            }
            lblTotal.Content = "$ " + total.ToString();
            _TotalNota = float.Parse(total.ToString());
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            VerCotizacionesArticuloInfo articulo = new VerCotizacionesArticuloInfo(this, null);
            articulo.ShowDialog();
        }

        public void AgregarArticulo(CotizacionLlenado articulo)
        {
            _cotizacion.Add(articulo);
            dgCotizacion.ItemsSource = null;
            dgCotizacion.ItemsSource = _cotizacion;
            CalcularTotales();
        }

        public void ActualizarArticulo(CotizacionLlenado articulo)
        {
            if (dgCotizacion.SelectedItem != null)
            {
                CotizacionLlenado i = (CotizacionLlenado)dgCotizacion.SelectedItem;
                i.Cantidad = articulo.Cantidad;
                i.Descripcion = articulo.Descripcion;
                i.PrecioUnitario = articulo.PrecioUnitario;
                i.Importe = articulo.Importe;
                dgCotizacion.ItemsSource = null;
                dgCotizacion.ItemsSource = _cotizacion;
                CalcularTotales();
            }
        }

        private void Button_Click_1(object sender, RoutedEventArgs e)
        {
            if (dgCotizacion.SelectedItem != null)
            {
                CotizacionLlenado i = (CotizacionLlenado)dgCotizacion.SelectedItem;
                VerCotizacionesArticuloInfo articulo = new VerCotizacionesArticuloInfo(this, i);
                articulo.ShowDialog();
            }
        }

        private readonly Guid solicitudNota=Guid.NewGuid();
        private bool guardandoNota;

        private void Button_Click_2(object sender, RoutedEventArgs e)
        {
            if(guardandoNota)return;
            if(!(MainWindow.MenuDelModulo(this) is MainWindow principal) || !AccesosAreaDesarrollo.Vigente(principal.CurrentUser))return;
            guardandoNota=true;
            var boton=(Button)sender;
            boton.IsEnabled=false;
            try{CrearNotaDesdeFormulario();}
            finally{boton.IsEnabled=true;guardandoNota=false;}
        }

        private void CrearNotaDesdeFormulario()
        {
            double TotalAbonado = 0;
            if (dpFechaNota.SelectedDate == null)
            {
                MessageBox.Show("No ha elegido una fecha para la nota.");
                return;
            }
            if (dgCotizacion.Items.Count == 0)
            {
                MessageBox.Show("No hay conceptos en la cotización.");
                return;
            }
            if (_clienteElegido == null)
            {
                MessageBox.Show("No ha elegido un cliente.");
                return;
            }
            if (tbAbono.Text.Length == 0)
            {
                MessageBox.Show("No ha escrito el abono de la nota");
                return;
            }
            else
            {
                try
                {
                    double abono = double.Parse(tbAbono.Text);
                    TotalAbonado = abono;
                    if (TotalAbonado > _TotalNota)
                    {
                        MessageBox.Show("El abono no puede ser mayor al total de la nota.");
                        tbAbono.Text = "0";
                        return;
                    }
                }
                catch (Exception exc)
                {
                    MessageBox.Show("El abono no es un número válido.");
                    tbAbono.Text = "0";
                    return;
                }
            }
            if (tbSolicita.Text.Length == 0)
            {
                MessageBox.Show("No ha escrito el nombre de quien solicita");
                return;
            }
            else
            {
                if (MessageBox.Show("¿Desea crear la nota?", "Atención", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    try
                    {
                        using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                        using (var transaccionNota = dbContext.Database.BeginTransaction(System.Data.IsolationLevel.Serializable))
                        {
                            ProteccionFolios.Bloquear(dbContext,ProteccionFolios.Nota);
                            var guardada=ProteccionFolios.BuscarGuardado(dbContext,ProteccionFolios.Nota,solicitudNota);
                            if(guardada!=null)
                            {
                                transaccionNota.Commit();
                                MessageBox.Show(this,"La nota "+guardada.Folio+" ya quedó guardada. Puedes reimprimirla desde Corte Diario.","Nota guardada");
                                Close();
                                return;
                            }
                            foreach (CotizacionLlenado item in _cotizacion)
                            {
                                if (item.IdOrden > 0)
                                {
                                    NotaOrden no = dbContext.NotaOrden.Where(N => N.id_orden == item.IdOrden).FirstOrDefault();
                                    if (no != null)
                                    {
                                        MessageBox.Show("La orden " + item.IdOrden + " ya tiene una nota asociada.");
                                        return;
                                    }
                                }
                            }

                            CalcularTotales();
                            int NumerodeNotaActual = 0;
                            int IdPago = 0;

                            NumerodeNotaActual = NotaVentaDesarrollo.ReservarFolio(dbContext);

                            var Nota = new Notas();

                            Nota.id_cliente = _clienteElegido.id_cliente;
                            Nota.total = _TotalNota;
                            Nota.pagada = "NO";
                            Nota.estado = "ACTIVO";
                            Nota.fecha = dpFechaNota.SelectedDate.Value.ToShortDateString();
                            Nota.numero = NumerodeNotaActual.ToString();//tbNumero.Text;
                            tbNumero.Text = NumerodeNotaActual.ToString();
                            _NumeroNota = NumerodeNotaActual.ToString();
                            Nota.solicita = tbSolicita.Text;

                            NotaVentaDesarrollo.CrearNota(dbContext,Nota);

                            dbContext.SaveChanges();

                            DetalleNota Detalle = new DetalleNota();

                            foreach (CotizacionLlenado item in _cotizacion)
                            {
                                Detalle = new DetalleNota();

                                Detalle.cantidad = item.Cantidad;
                                Detalle.descripcion = item.Descripcion;
                                Detalle.id_nota = Nota.id_nota;
                                Detalle.importe = item.Importe;

                                dbContext.DetalleNota.Add(Detalle);

                                if (item.IdOrden > 0)
                                {
                                    //dbContext.Adjuntar_Orden_Nota(Nota.id_nota, item.IdOrden);
                                    dbContext.Modificar_Tipo_Orden(item.IdOrden, "NOTA");

                                    NotaOrden nd = new NotaOrden();

                                    nd.id_nota = Nota.id_nota;
                                    nd.id_orden = item.IdOrden;

                                    dbContext.NotaOrden.Add(nd);
                                }

                                if (item.IdInsumo > 0)
                                {
                                    SalidasInventario nueva = new SalidasInventario();
                                    nueva.fecha = dpFechaNota.SelectedDate.Value;
                                    nueva.presupuesto = 0;
                                    nueva.orden_trabajo = "";
                                    nueva.factura = "";
                                    nueva.cantidad = item.Cantidad;
                                    nueva.id_insumo = item.IdInsumo;
                                    nueva.descripcion = item.DescripcionInsumo;
                                    nueva.nota = Nota.id_nota.ToString();

                                    dbContext.SalidasInventario.Add(nueva);

                                    Insumos insumo = dbContext.Insumos.Where(I => I.id_insumo == item.IdInsumo).First();
                                    insumo.stock = insumo.stock - nueva.cantidad;

                                    Detalle.id_articulo = item.IdInsumo;
                                }                                
                            }
                            PagosNotas pago = new PagosNotas();
                            //WAAAAAA
                            if (TotalAbonado > 0)
                            {                                
                                pago.id_nota = Nota.id_nota;
                                pago.tipo = "";
                                pago.cantidad = TotalAbonado;
                                pago.fecha = dpFechaNota.SelectedDate.Value.ToShortDateString();
                                pago.numero_cheque = "";
                                pago.banco = "";
                                pago.numero_recibo = "";
                                pago.notas = "";

                                _TotalAbonado = (float)TotalAbonado;

                                dbContext.PagosNotas.Add(pago);

                                if (TotalAbonado >= _TotalNota)
                                {
                                    Nota.pagada = "SI";
                                }
                            }
                            else if (TotalAbonado == 0)
                            {                                
                                pago.id_nota = Nota.id_nota;
                                pago.tipo = "";
                                pago.cantidad = 0;
                                pago.fecha = dpFechaNota.SelectedDate.Value.ToShortDateString();
                                pago.numero_cheque = "";
                                pago.banco = "";
                                pago.numero_recibo = "";
                                pago.notas = "";
                                Nota.pagada = "NO";

                                _TotalAbonado = 0;

                                dbContext.PagosNotas.Add(pago);
                            }                           

                            dbContext.SaveChanges();

                            /*CREACION DEL CorteDiario*/

                            Entity.CorteDiario corte = new Entity.CorteDiario();
                            corte.numero = Nota.numero;
                            corte.cliente = _clienteElegido.nombre;
                            corte.contribuyente = "";
                            corte.subtotal = 0;
                            corte.total = (double?)Nota.total;
                            corte.referencia = "";
                            corte.id_entrega = 0;
                            corte.entrega = "";
                            corte.observaciones = "";
                            corte.tipo = "COTIZACION";
                            corte.fecha_pago = Nota.fecha;
                            corte.total_pagado = _TotalAbonado;
                            corte.primer_pago = "SI";
                            corte.total_abonado = _TotalAbonado;
                            corte.aplicado = "NO";
                            corte.id_factura = 0;
                            corte.id_nota = Nota.id_nota;
                            corte.id_pago = pago.id_pagonota;

                            dbContext.CorteDiario.Add(corte);

                            dbContext.SaveChanges();

                            ProteccionFolios.RegistrarGuardado(dbContext,ProteccionFolios.Nota,solicitudNota,Nota.id_nota,Nota.numero);
                            transaccionNota.Commit();
                            try
                            {
                                ImprimirPDF();
                            }
                            catch (Exception ex)
                            {
                                MessageBox.Show("La nota " + _NumeroNota + " ya quedó guardada. "
                                    + "Puedes reimprimirla desde Corte Diario.\n" + ex.Message, "PDF de nota");
                            }

                            this.Close();
                        }
                    }
                    catch (Exception exc)
                    {
                        MessageBox.Show("Error: " + exc.Message);
                    }
                }
            }
        }

        public void ImprimirPDF()
        {
            var clientePdf = PdfDeNota.DesdeCliente(_clienteElegido, tbSolicita.Text);
            string rutaPDF = PdfDeNota.Ruta(_NumeroNota);
            Document document = null;

            //PdfDocument pdf = new PdfDocument(new PdfReader(@"AlvarezCotizacionL.pdf"), new PdfWriter(rutaPDF));
            string temporal = PdfDeNota.RutaTemporal(rutaPDF);
            PdfDocument pdf = new PdfDocument(new PdfWriter(temporal));
            document = new Document(pdf, PageSize.LETTER.Rotate());

            document.SetMargins(10, 10, 10, 10);

            float[] columnWidths = { 1, 5, 1, 1, 1, 1, 5, 1, 1 };
            Table table = new Table(UnitValue.CreatePercentArray(columnWidths));
            PdfFont f = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);

            /*
            Cell cell = new Cell(1, 5)
                .Add(new Paragraph("This is a header"))
                .SetFont(f)
                .SetFontSize(13)
                .SetFontColor(DeviceGray.WHITE)
                .SetBackgroundColor(DeviceGray.BLACK)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.CENTER);
            */
            float fs = 9;

            //1er renglón

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("PRESUPUESTO")));

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("FOLIO: " + _NumeroNota)));

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("PRESUPUESTO")));

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("FOLIO: " + _NumeroNota)));

            //2do Renglón

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("FECHA")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(DateTime.Now.Date.ToShortDateString())));

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("FECHA")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(DateTime.Now.Date.ToShortDateString())));

            //3er Renglón

            table.AddCell(new Cell()                
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("NOMBRE")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Nombre)));
                

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("NOMBRE")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Nombre)));

            //4to Renglón

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("DIRECCIÓN")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Direccion)));

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("DIRECCIÓN")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Direccion)));

            //5to Renglón

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("CIUDAD")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Ciudad)));

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph("CIUDAD")));

            table.AddCell(new Cell(1, 3)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(fs)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .Add(new Paragraph(clientePdf.Ciudad)));

            //to renglón Separador

            table.AddCell(new Cell(1, 9)
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            ImageData imageData = ImageDataFactory.Create(ArchivosDePruebas.Logotipo());

            iText.Layout.Element.Image pdfImg = new iText.Layout.Element.Image(imageData);
            pdfImg.SetHeight(250);
            pdfImg.SetFixedPosition(50, 200);

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                .Add(new Paragraph("CANTIDAD")));

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                
                .Add(new Paragraph("DESCRIPCIÓN")));            

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                
                .Add(new Paragraph("TOTAL")));


            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                .Add(new Paragraph("CANTIDAD")));

            table.AddCell(new Cell(1, 2)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                .Add(new Paragraph("DESCRIPCIÓN")));            

            table.AddCell(new Cell()
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetBackgroundColor(new DeviceGray(0.75f))
                .SetFont(f)
                .SetFontSize(fs)
                .Add(new Paragraph("TOTAL")));

            foreach (CotizacionLlenado item in _cotizacion)
            {                
                table.AddCell(new Cell()
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Cantidad.ToString())));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)                        
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Descripcion)));                

                table.AddCell(new Cell()
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Importe.ToString())));

                table.AddCell(new Cell()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    );

                table.AddCell(new Cell()
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Cantidad.ToString())));

                table.AddCell(new Cell(1, 2)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Descripcion)));                

                table.AddCell(new Cell()
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(fs)
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .Add(new Paragraph(item.Importe.ToString())));
            }

            table.AddCell(new Cell(1, 4)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(13)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .SetFixedPosition(10, 10, 0)
                .Add(new Paragraph("ESTOS PRECIO SON MÁS IVA")));

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            table.AddCell(new Cell(1, 4)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(13)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .SetFixedPosition(420, 10, 0)
                .Add(new Paragraph("ESTOS PRECIO SON MÁS IVA")));

            if (_TotalNota - _TotalAbonado == 0)
            {
                table.AddCell(new Cell(1, 4)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(13)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .SetFixedPosition(250, 60, 0)
                .Add(new Paragraph(
                "TOTAL: " + lblTotal.Content.ToString()
                + "\nPAGADO")));
            }
            else
            {
                table.AddCell(new Cell(1, 4)
                    .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                    .SetFont(f)
                    .SetFontSize(13)
                    .SetBold()
                    .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                    .SetFixedPosition(250, 60, 0)
                    .Add(new Paragraph("ABONADO: " + _TotalAbonado +
                    "\nRESTAN " + (_TotalNota - _TotalAbonado) +
                    "\nTOTAL: " + lblTotal.Content.ToString())));
            }

            table.AddCell(new Cell()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                );

            if (_TotalNota - _TotalAbonado == 0)
            {
                table.AddCell(new Cell(1, 4)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(13)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .SetFixedPosition(650, 60, 0)
                .Add(new Paragraph(
                "TOTAL: " + lblTotal.Content.ToString()
                + "\nPAGADO")));
            }
            else
            {
                table.AddCell(new Cell(1, 4)
                .SetTextAlignment(iText.Layout.Properties.TextAlignment.LEFT)
                .SetFont(f)
                .SetFontSize(13)
                .SetBold()
                .SetBorder(iText.Layout.Borders.Border.NO_BORDER)
                .SetFixedPosition(650, 60, 0)
                .Add(new Paragraph("ABONADO: " + _TotalAbonado +
                "\nRESTAN " + (_TotalNota - _TotalAbonado) +
                "\nTOTAL: " + lblTotal.Content.ToString())));
            }

            document.Add(pdfImg);
            pdfImg.SetFixedPosition(480, 200);
            document.Add(pdfImg);

            document.Add(table);

            document.Close();

            PdfDeNota.Publicar(temporal, rutaPDF);
            PdfDeNota.Abrir(rutaPDF);

            
        }

        private void dgNotasPasadas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            
        }

        private void dpFechaRecepcion_SelectedDateChanged(object sender, SelectionChangedEventArgs e)
        {
            if (tbClientes.SelectedItem != null)
            {
                _clienteElegido = (Clientes)tbClientes.SelectedItem;
                lblNombreCliente.Content = _clienteElegido.nombre;
                lblDireccionCliente.Content = _clienteElegido.domicilio + " " + _clienteElegido.colonia + " CP " + _clienteElegido.codigo_postal;
                lblLugar.Content = _clienteElegido.ciudad + " " + _clienteElegido.estado;
                lblRFC.Content = _clienteElegido.rfc;

                using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
                {
                    _ordenesAnteriores = new ObservableCollection<Obtener_Cotizaciones_Fecha_Result>(dbContext.Obtener_Cotizaciones_Fecha(dpFechaRecepcion.SelectedDate.Value.ToShortDateString(), _clienteElegido.id_cliente).ToList());
                    dgNotasPasadas.ItemsSource = null;
                    dgNotasPasadas.ItemsSource = _ordenesAnteriores;
                }
            }
        }

        private void Button_Click_3(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void Button_Click_4(object sender, RoutedEventArgs e)
        {
            if (dgCotizacion.SelectedItem != null)
            {
                CotizacionLlenado c = (CotizacionLlenado)dgCotizacion.SelectedItem;
                _cotizacion.Remove(c);
                dgCotizacion.ItemsSource = null;
                dgCotizacion.ItemsSource = _cotizacion;
                CalcularTotales();
            }
            else
            {
                MessageBox.Show("No ha elegido un articulo.");
            }
        }

        private void Button_Click_5(object sender, RoutedEventArgs e)
        {
            if (dgNotasPasadas.SelectedItems.Count > 0)
            {
                /*
                foreach (Obtener_Cotizaciones_Fecha_Result item in dgNotasPasadas.SelectedItems)
                {
                    CotizacionLlenado _articulo = new CotizacionLlenado();
                    Obtener_Cotizaciones_Fecha_Result a = new Obtener_Cotizaciones_Fecha_Result();

                    a = (Obtener_Cotizaciones_Fecha_Result)item;

                    _articulo.IdOrden = a.id_orden;
                    _articulo.Cantidad = (int)a.cantidad;
                    _articulo.Descripcion = a.nombre_trabajo + " TAMAÑO: " + a.tamano + " COLOR: " + a.color_tintas + " PAPEL: " + a.tipo_papel;
                    _articulo.PrecioUnitario = (double)a.total / (int)a.cantidad;
                    _articulo.Importe = (double)a.total;

                    _cotizacion.Add(_articulo);
                }
                */

                foreach (Ordenes item in dgNotasPasadas.SelectedItems)
                {
                    CotizacionLlenado _articulo = new CotizacionLlenado();

                    _articulo.IdOrden = item.id_orden;
                    _articulo.Cantidad = (int)item.cantidad;
                    if (FlujoDisenoPruebas.EsLona(item))
                    {
                        using (var db = new ImpresosBDEntities())
                            _articulo.Descripcion = DescripcionLona(item, DetalleLona.Leer(db,item));
                    }
                    else _articulo.Descripcion = item.nombre_trabajo + " TAMAÑO: " + item.tamano + " COLOR: " + item.color_tintas + " PAPEL: " + item.tipo_papel;
                    _articulo.PrecioUnitario = (double)item.total / (int)item.cantidad;
                    _articulo.Importe = (double)item.total;

                    _cotizacion.Add(_articulo);
                }
                CalcularTotales();
            }
        }

        internal static string DescripcionLona(Ordenes orden, DetalleLona detalle)
        {
            var partes = new List<string>();
            var grupos = new List<string>();
            bool varios = new[]{detalle.Lona,detalle.Vinil,detalle.Otro}.Count(x=>x)>1;
            void CerrarGrupo()
            {
                if (!varios || partes.Count == 0) return;
                grupos.Add(string.Join(" — ", partes));
                partes.Clear();
            }
            void Agregar(string dato)
            {
                if (string.IsNullOrWhiteSpace(dato)) return;
                dato = System.Text.RegularExpressions.Regex.Replace(dato.Trim(), @"\s+", " ");
                string token = NormalizarDescripcion(dato);
                if (token.Length == 0 || token == "NO" || token == "OTRO MATERIAL" || token == "N A" || token == "NO APLICA") return;
                if (partes.Any(p=>(" "+NormalizarDescripcion(p)+" ").Contains(" "+token+" "))) return;
                partes.Add(dato);
            }
            void Marca(string seleccion, string etiqueta)
            {
                if (string.Equals(seleccion?.Trim(), "SI", StringComparison.OrdinalIgnoreCase)) Agregar(etiqueta);
            }

            Agregar(orden.nombre_trabajo);
            CerrarGrupo();
            if (detalle.Lona)
            {
                Agregar("LONA");
                Agregar(orden.lona_medida);
                Marca(orden.lona_normal,"NORMAL");
                Marca(orden.lona_traslucida,"TRASLÚCIDA");
                Marca(orden.lona_impresion_uv,"UV");
                Marca(orden.lona_impresion_ecosolvente,"ECOSOLVENTE");
                Marca(orden.lona_acabado_byo,"B Y O");
                Marca(orden.lona_acabado_bastilla,"BASTILLA");
                Marca(orden.lona_acabado_sobrante,"CON SOBRANTE");
                Marca(orden.lona_acabado_bolsa,"CON BOLSA");
                Agregar(orden.lona_acabado_otro);
                CerrarGrupo();
            }
            if (detalle.Vinil)
            {
                Agregar("VINIL");
                Agregar(orden.vinil_medida);
                Marca(orden.vinil_econo,"ECONO");
                Marca(orden.vinil_ecogris,"ECO GRIS");
                Marca(orden.vinil_alta,"ALTA ADHERENCIA");
                Marca(orden.vinil_micro,"MICROPERFORADO");
                Marca(orden.vinil_trans,"TRANSPARENTE");
                Marca(orden.vinil_est_blanco,"EST. BLANCO");
                Marca(orden.vinil_est_trans,"EST. TRANS.");
                Marca(orden.vinil_reflejante,"REFLEJANTE");
                Marca(orden.vinil_tipo_brillante,"BRILLANTE");
                Marca(orden.vinil_tipo_mate,"MATE");
                Marca(orden.vinil_impresion_uv,"UV");
                Marca(orden.vinil_impresion_ecosolvente,"ECOSOLVENTE");
                Agregar(detalle.OtrosVinil);
                CerrarGrupo();
            }
            if (detalle.Otro)
            {
                Agregar(orden.otro_material);
                Agregar(detalle.MedidaOtro);
                CerrarGrupo();
            }
            return varios ? string.Join(" / ", grupos) : string.Join(" — ", partes);
        }

        private static string NormalizarDescripcion(string valor)
        {
            string s = new string(valor.Normalize(NormalizationForm.FormD)
                .Where(c=>System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)!=System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToUpperInvariant();
            s = s.Replace('×','X');
            s = System.Text.RegularExpressions.Regex.Replace(s, @"(?<=\d)(?=\p{L})|(?<=\p{L})(?=\d)", " ");
            return System.Text.RegularExpressions.Regex.Replace(s, @"[^\p{L}\p{Nd}]+", " ").Trim();
        }

        private void Button_Click_6(object sender, RoutedEventArgs e)
        {
            tbAbono.Text = _TotalNota.ToString();
        }
    }

    internal sealed class PdfDeNota
    {
        internal string Nombre { get; private set; }
        internal string Direccion { get; private set; }
        internal string Ciudad { get; private set; }

        internal static PdfDeNota DesdeCliente(Clientes cliente, string solicita)
        {
            string nombre = cliente?.nombre?.Trim();
            string alias = cliente?.pseudonimo?.Trim();
            string solicitante = solicita?.Trim();
            bool esGenerico = alias?.IndexOf("VARIOS", StringComparison.OrdinalIgnoreCase) >= 0;
            if (esGenerico && !string.IsNullOrWhiteSpace(solicitante))
                nombre = solicitante;
            if (string.IsNullOrWhiteSpace(nombre))
                nombre = string.IsNullOrWhiteSpace(alias) ? solicitante : alias;

            string cp = cliente?.codigo_postal?.Trim();
            return new PdfDeNota
            {
                Nombre = nombre ?? "",
                Direccion = Unir(cliente?.domicilio, cliente?.colonia,
                    string.IsNullOrWhiteSpace(cp) ? null : "CP " + cp),
                Ciudad = Unir(cliente?.ciudad, cliente?.estado)
            };
        }

        private static string Unir(params string[] partes)
        {
            return string.Join(" ", partes.Where(parte => !string.IsNullOrWhiteSpace(parte))
                .Select(parte => parte.Trim()));
        }

        internal static string Ruta(string folio)
        {
            string carpeta = ArchivosDePruebas.CarpetaNotas;
            if (string.IsNullOrWhiteSpace(folio) || folio.Any(c => c < '0' || c > '9'))
                throw new System.IO.IOException("El folio de la nota no es válido para generar el PDF.");

            System.IO.Directory.CreateDirectory(carpeta);
            return System.IO.Path.Combine(carpeta, folio + ".pdf");
        }

        internal static bool SePuedeAbrir(string ruta)
        {
            if (!System.IO.File.Exists(ruta))
                return false;
            try
            {
                using (var pdf = new PdfDocument(new PdfReader(ruta)))
                    return pdf.GetNumberOfPages() > 0;
            }
            catch (iText.Kernel.PdfException) { return false; }
            catch (iText.IO.IOException) { return false; }
        }

        internal static string RutaTemporal(string ruta)
        {
            return ruta + "." + Guid.NewGuid().ToString("N") + ".tmp";
        }

        internal static void Publicar(string temporal, string ruta)
        {
            if (SePuedeAbrir(ruta))
            {
                System.IO.File.Delete(temporal);
                return;
            }
            if (System.IO.File.Exists(ruta))
            {
                string resguardo = ruta + ".invalido-" + Guid.NewGuid().ToString("N");
                System.IO.File.Move(ruta, resguardo);
                try { System.IO.File.Move(temporal, ruta); }
                catch
                {
                    if (!System.IO.File.Exists(ruta)) System.IO.File.Move(resguardo, ruta);
                    throw;
                }
            }
            else System.IO.File.Move(temporal, ruta);
        }

        internal static void Abrir(string ruta)
        {
            try
            {
                Process.Start(new ProcessStartInfo(ruta) { UseShellExecute = true, Verb = "open" })?.Dispose();
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                MessageBox.Show("El PDF está guardado en:\n" + ruta
                    + "\nWindows no pudo abrirlo: " + ex.Message, "PDF de nota");
            }
        }
    }
}
