using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using ImpresosAlvarez.Entity;
using iText.IO.Font.Constants;
using iText.Kernel.Font;
using iText.Kernel.Colors;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Layout;
using iText.Layout.Element;

namespace ImpresosAlvarez
{
    internal sealed class OrdenLonaPdf
    {
        private readonly PdfCanvas lienzo;
        private readonly PdfFont letra;
        private readonly PdfFont negrita;
        private readonly float escalaX, escalaY, alto;
        private readonly List<string> adicional = new List<string>();

        private OrdenLonaPdf(PdfPage pagina)
        {
            lienzo = new PdfCanvas(pagina);
            letra = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
            negrita = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
            var medida = pagina.GetPageSize();
            alto = medida.GetHeight();
            escalaX = medida.GetWidth() / 853;
            escalaY = alto / 495;
        }

        internal static string Generar(Ordenes orden, Clientes cliente, string folio, string tipoDiseno, string entrega, string correo)
        {
            var recurso = Application.GetResourceStream(new Uri(
                "/ImpresosAlvarez;component/Imagenes/FormatoOrdenLonaVinil.pdf", UriKind.Relative));
            string ruta = ArchivosDePruebas.NuevoPdf("OrdenLV_", folio);
            using (var entrada = recurso.Stream)
            using (var origen = new PdfDocument(new PdfReader(entrada)))
            using (var pdf = new PdfDocument(new PdfWriter(ArchivosDePruebas.CrearPdf(ruta))))
            {
                var original = origen.GetFirstPage();
                var tamano = new PageSize(original.GetPageSize());
                var pagina = pdf.AddNewPage(tamano);
                new PdfCanvas(pagina).AddXObject(original.CopyAsFormXObject(pdf), 0, 0);
                var formato = new OrdenLonaPdf(pagina);
                formato.Llenar(orden, cliente, folio, tipoDiseno, entrega, correo);
                if (formato.adicional.Count > 0)
                {
                    var doc = new Document(pdf, tamano);
                    doc.Add(new AreaBreak(iText.Layout.Properties.AreaBreakType.NEXT_PAGE));
                    doc.Add(new Paragraph("Orden " + folio + " · Detalles adicionales" + EntornoAprobado.EtiquetaPruebas).SetBold());
                    foreach (var dato in formato.adicional) doc.Add(new Paragraph(dato).SetFontSize(10));
                    doc.Close();
                }
            }
            return ruta;
        }

        private void Llenar(Ordenes o, Clientes c, string folio, string tipoDiseno, string entrega, string correo)
        {
            Texto("Orden", folio, 190, 51, 110, 14, true);
            Texto("Orden anterior", o.orden_anterior, 448, 51, 120, 10);
            Texto("Recibe", o.quien_recibio, 640, 51, 176, 9);
            Texto("Empresa", c.nombre, 180, 75, 254, 9);
            Texto("Solicitante", o.solicitante, 530, 75, 285, 9);
            Texto("WhatsApp", o.telefono, 90, 103, 163, 9);
            Texto("Correo", correo, 316, 103, 194, 9);
            Marca(o.envio_a == "WHATS", 640, 99);
            Marca(o.envio_a == "CORREO", 725, 99);
            Marca(o.envio_a == "LO TRAJO", 812, 99);
            Texto("Fecha de solicitud", o.fecha_solicita, 139, 132, 178, 9);
            // La banda existente conserva Fecha de solicitud a la izquierda.
            lienzo.SaveState().SetFillColor(ColorConstants.WHITE)
                .Rectangle(321*escalaX, alto-141*escalaY, 515*escalaX, 28*escalaY).Fill().RestoreState();
            lienzo.SaveState().SetFillColor(ColorConstants.BLACK)
                .Rectangle(327*escalaX, alto-138*escalaY, 202*escalaX, 22*escalaY).Fill()
                .SetFillColor(ColorConstants.WHITE);
            Texto("Tipo de diseño", tipoDiseno, 337, 132, 184, 14, true);
            lienzo.RestoreState();
            Texto("Entrega", "ENTREGA: " + entrega, 545, 132, 273, 14, true);
            Texto("Trabajo y descripción", o.nombre_trabajo + " · Cantidad " + o.cantidad + (string.IsNullOrWhiteSpace(o.especificaciones) ? "" : " · " + o.especificaciones), 241, 160, 565, 9, lineas: 1);
            Texto("Medida de lona", o.lona_medida, 138, 192, 175, 9);
            Marca(o.lona_normal == "SI", 484, 188);
            Marca(o.lona_traslucida == "SI", 580, 188);
            Marca(o.lona_impresion_uv == "SI", 711, 188);
            Marca(o.lona_impresion_ecosolvente == "SI", 812, 188);
            Marca(o.lona_acabado_byo == "SI", 191, 217);
            Marca(o.lona_acabado_bastilla == "SI", 290, 217);
            Marca(o.lona_acabado_sobrante == "SI", 416, 217);
            Marca(o.lona_acabado_bolsa == "SI", 517, 217);
            Texto("Otros acabados", o.lona_acabado_otro, 545, 237, 265, 9, lineas: 3);
            Texto("Observaciones de lona", o.lona_acabado_observaciones, 40, 267, 480, 9, lineas: 4);
            Texto("Medida de vinil", o.vinil_medida, 132, 327, 181, 9);
            Marca(o.vinil_tipo_brillante == "SI", 473, 323);
            Marca(o.vinil_tipo_mate == "SI", 547, 323);
            Marca(o.vinil_impresion_uv == "SI", 699, 323);
            Marca(o.vinil_impresion_ecosolvente == "SI", 812, 323);
            Marca(o.vinil_econo == "SI", 88, 347);
            Marca(o.vinil_ecogris == "SI", 170, 347);
            Marca(o.vinil_alta == "SI", 300, 347);
            Marca(o.vinil_micro == "SI", 434, 347);
            Marca(o.vinil_trans == "SI", 506, 347);
            Marca(o.vinil_est_blanco == "SI", 607, 347);
            Marca(o.vinil_est_trans == "SI", 703, 347);
            Marca(o.vinil_reflejante == "SI", 811, 347);
            Texto("Observaciones de vinil", o.vinil_observaciones, 40, 391, 765, 9, lineas: 4);
            Texto("Otro material", o.otro_material, 145, 454, 665, 9);
            if (EntornoAprobado.EsAislado) Texto("Entorno", "ENTORNO DE PRUEBAS", 645, 482, 166, 8, true);
        }

        private void Texto(string etiqueta, string valor, float x, float y, float ancho, float puntos, bool fuerte = false, int lineas = 1)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;
            var fuente = fuerte ? negrita : letra;
            string restante = System.Text.RegularExpressions.Regex.Replace(valor.Trim(), @"\s+", " ");
            for (int i = 0; i < lineas && restante.Length > 0; i++)
            {
                int n = restante.Length;
                while (n > 1 && fuente.GetWidth(restante.Substring(0, n), puntos) > ancho * escalaX) n--;
                if (n < restante.Length)
                {
                    int espacio = restante.LastIndexOf(' ', n - 1, n);
                    if (espacio > 0) n = espacio;
                }
                lienzo.BeginText().SetFontAndSize(fuente, puntos)
                    .MoveText(x * escalaX, alto - (y + i * (puntos + 3)) * escalaY)
                    .ShowText(restante.Substring(0, n)).EndText();
                restante = restante.Substring(n).TrimStart();
            }
            if (restante.Length > 0) adicional.Add(etiqueta + ": " + restante);
        }

        private void Marca(bool elegida, float x, float y)
        {
            if (!elegida) return;
            float a = x * escalaX, b = alto - y * escalaY;
            lienzo.SetLineWidth(1).MoveTo(a - 3, b - 3).LineTo(a + 3, b + 3)
                .MoveTo(a - 3, b + 3).LineTo(a + 3, b - 3).Stroke();
        }
    }
}