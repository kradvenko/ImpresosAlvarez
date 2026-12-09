using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImpresosAlvarez.Entity;
using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;

namespace ImpresosAlvarez
{
    internal static class OrdenLonaPdf
    {
        internal static string Generar(Ordenes o, Clientes c, string folio, string tipo, string entrega, DetalleLona detalle)
        {
            byte[] contenido = null;
            foreach (int puntos in new[] { 10, 9, 8 })
            {
                using (var memoria = new MemoryStream())
                {
                    int paginas;
                    using (var pdf = new PdfDocument(new PdfWriter(memoria)))
                    {
                        var doc = new Document(pdf, PageSize.LETTER);
                        doc.SetMargins(28, 32, 28, 32);
                        doc.SetFont(PdfFontFactory.CreateFont(StandardFonts.HELVETICA));
                        doc.SetFontSize(puntos);
                        doc.Add(new Paragraph("IMPRESOS ÁLVAREZ  ·  ORDEN LONA/VINIL  #" + folio)
                            .SetFontSize(16).SetBold().SetFontColor(new DeviceRgb(18, 46, 76)));
                        if (EntornoAprobado.EsAislado) Campo(doc, "Entorno", "ENTORNO DE PRUEBAS");
                        Campo(doc, "Cliente", c.nombre);
                        Campo(doc, "Solicitante / Recibe", Unir(o.solicitante, o.quien_recibio));
                        Campo(doc, "WhatsApp / correo", Unir(o.telefono, detalle.Correo));
                        Campo(doc, "Medio de recepción", o.envio_a);
                        Campo(doc, "Solicitud / entrega", Unir(Unir(o.fecha_solicita, o.hora_solicita), entrega));
                        Campo(doc, "Tipo de diseño / prioridad", Unir(tipo, o.prioridad));
                        Campo(doc, "Orden anterior / fecha", Unir(o.orden_anterior, o.fecha_negativo));
                        Campo(doc, "Trabajo", o.nombre_trabajo);
                        doc.Add(new Paragraph("Cantidad  " + o.cantidad).SetBold().SetFontSize(22).SetMarginTop(4).SetMarginBottom(5));
                        if (detalle.Lona)
                        {
                            Seccion(doc, "Lona", new DeviceRgb(255, 195, 170));
                            Campo(doc, "Medida", o.lona_medida);
                            Campo(doc, "Tipo e impresión", Marcas(("Normal", o.lona_normal), ("Traslúcida", o.lona_traslucida),
                                ("UV", o.lona_impresion_uv), ("Ecosolvente", o.lona_impresion_ecosolvente)));
                            Campo(doc, "Acabados", Unir(Marcas(("B y O", o.lona_acabado_byo), ("Bastilla", o.lona_acabado_bastilla),
                                ("Sobrante", o.lona_acabado_sobrante), ("Bolsa", o.lona_acabado_bolsa)), o.lona_acabado_otro));
                            Campo(doc, "Observaciones", o.lona_acabado_observaciones);
                        }
                        if (detalle.Vinil)
                        {
                            Seccion(doc, "Vinil", new DeviceRgb(184, 227, 191));
                            Campo(doc, "Medida", o.vinil_medida);
                            Campo(doc, "Tipo e impresión", Marcas(("Brillante", o.vinil_tipo_brillante), ("Mate", o.vinil_tipo_mate),
                                ("UV", o.vinil_impresion_uv), ("Ecosolvente", o.vinil_impresion_ecosolvente),
                                ("Econo", o.vinil_econo), ("Eco gris", o.vinil_ecogris), ("Alta adherencia", o.vinil_alta),
                                ("Microperforado", o.vinil_micro), ("Transparente", o.vinil_trans), ("Est. blanco", o.vinil_est_blanco),
                                ("Est. transparente", o.vinil_est_trans), ("Reflejante", o.vinil_reflejante)));
                            Campo(doc, "Otros", detalle.OtrosVinil);
                            Campo(doc, "Observaciones", o.vinil_observaciones);
                        }
                        if (detalle.Otro)
                        {
                            Seccion(doc, "Otro material", new DeviceRgb(215, 226, 243));
                            Campo(doc, "Material / medida", Unir(o.otro_material, detalle.MedidaOtro));
                            Campo(doc, "Observaciones", detalle.ObservacionesOtro);
                        }
                        Campo(doc, "Especificaciones", o.especificaciones);
                        Campo(doc, "Notas", Unir(o.otros_4, o.notas_recepcion));
                        Campo(doc, "Cotización / anticipo / costo anterior",
                            Unir(o.total?.ToString("0.##"), o.anticipo?.ToString("0.##"), o.costo_anterior?.ToString("0.##")));
                        paginas = pdf.GetNumberOfPages();
                        doc.Close();
                    }
                    if (paginas == 1)
                    {
                        contenido = memoria.ToArray();
                        break;
                    }
                }
            }
            if (contenido == null)
                throw new InvalidOperationException("La información completa no cabe en una hoja carta legible. Reduce el texto antes de volver a generar el PDF.");
            string ruta = ArchivosDePruebas.NuevoPdf("OrdenLV_", folio);
            using (var salida = ArchivosDePruebas.CrearPdf(ruta))
                salida.Write(contenido, 0, contenido.Length);
            return ruta;
        }

        private static void Campo(Document doc, string etiqueta, string valor)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;
            doc.Add(new Paragraph().Add(new Text(etiqueta + "  ").SetBold()).Add(valor)
                .SetMarginTop(1).SetMarginBottom(2));
        }

        private static void Seccion(Document doc, string titulo, Color fondo) =>
            doc.Add(new Paragraph(titulo).SetBold().SetBackgroundColor(fondo).SetPadding(4)
                .SetMarginTop(5).SetMarginBottom(2));

        private static string Unir(params string[] valores) =>
            string.Join(" · ", valores.Where(v => !string.IsNullOrWhiteSpace(v)));

        private static string Marcas(params (string Texto, string Valor)[] opciones) =>
            string.Join(", ", opciones.Where(x => string.Equals(x.Valor, "SI", StringComparison.OrdinalIgnoreCase)).Select(x => x.Texto));
    }
}
