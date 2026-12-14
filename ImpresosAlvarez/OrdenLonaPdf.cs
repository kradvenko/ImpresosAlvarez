using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using ImpresosAlvarez.Entity;
using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Xobject;

namespace ImpresosAlvarez
{
    internal sealed class OrdenLonaPdf
    {
        // Coordenadas de las franjas del diseño original de Nueva Orden LONA/VINIL.
        private const float AnchoPlantilla = 853, AltoPlantilla = 495;
        private const float Izquierda = 12, Superior = 765, Inferior = 25;
        private const float Escala = (612 - 2 * Izquierda) / AnchoPlantilla;
        private readonly PdfCanvas lienzo;
        private readonly PdfFormXObject plantilla;
        private readonly Rectangle original;
        private readonly PdfFont letra = PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
        private readonly PdfFont negrita = PdfFontFactory.CreateFont(StandardFonts.HELVETICA_BOLD);
        private readonly List<string> adicionales = new List<string>();
        private readonly float puntos;
        private float y = Superior;

        private OrdenLonaPdf(PdfPage pagina, PdfPage fuente, PdfDocument pdf, float puntos)
        {
            lienzo = new PdfCanvas(pagina);
            plantilla = fuente.CopyAsFormXObject(pdf);
            original = fuente.GetPageSize();
            this.puntos = puntos;
        }

        internal static string Generar(Ordenes orden, Clientes cliente, string folio, string tipoDiseno, string entrega, DetalleLona detalle)
        {
            var recurso = Application.GetResourceStream(new Uri(
                "/ImpresosAlvarez;component/Imagenes/FormatoOrdenLonaVinil.pdf", UriKind.Relative));
            byte[] contenido = null;
            using (var origen = new PdfDocument(new PdfReader(recurso.Stream)))
            {
                foreach (float puntos in new[] { 9.5f, 8.5f, 7.5f })
                {
                    using (var memoria = new MemoryStream())
                    {
                        bool cabe;
                        using (var pdf = new PdfDocument(new PdfWriter(memoria)))
                        {
                            var formato = new OrdenLonaPdf(pdf.AddNewPage(PageSize.LETTER), origen.GetFirstPage(), pdf, puntos);
                            formato.Llenar(orden, cliente, folio, tipoDiseno, entrega, detalle);
                            cabe = formato.y >= Inferior;
                        }
                        if (!cabe) continue;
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

        private void Llenar(Ordenes o, Clientes c, string folio, string tipoDiseno, string entrega, DetalleLona detalle)
        {
            Franja(28, 171);
            Texto("Orden", folio, 190, 51, 112, 13, true);
            Texto("Orden anterior", o.orden_anterior, 449, 51, 121);
            string urgencia = NuevaOrden.EtiquetaUrgenciaPdf(o.prioridad);
            bool urgente = urgencia.Length != 0;
            Texto("Recibe", o.quien_recibio, 642, 51, urgente ? 89 : 174);
            if (urgente)
            {
                float x = Izquierda + 738 * Escala;
                float baseTexto = TopeFranja - (51 - InicioFranja) * Escala;
                lienzo.SaveState().SetFillColor(ColorConstants.BLACK)
                    .Rectangle(x, baseTexto - 2, 80 * Escala, 13).Fill()
                    .SetFillColor(ColorConstants.WHITE);
                Escribir(urgencia, negrita, 10, x + 5, baseTexto);
                lienzo.RestoreState();
            }
            Texto("Empresa", c.nombre, 180, 75, 254);
            Texto("Solicitante", o.solicitante, 540, 75, 275);
            Texto("Whats", o.telefono, 90, 103, 163);
            Texto("E-mail", detalle.Correo, 318, 103, 194);
            Marca(o.envio_a == "WHATS", 640, 99);
            Marca(o.envio_a == "CORREO", 725, 99);
            Marca(o.envio_a == "LO TRAJO", 812, 99);
            Texto("Fecha solicita", Unir(o.fecha_solicita, o.hora_solicita), 142, 132, 181);
            Texto("Entrega", entrega, 442, 132, 191, 10, true);
            Marca(urgente, 809, 127);
            Marca(!urgente && string.Equals(o.prioridad?.Trim(), "NORMAL", StringComparison.OrdinalIgnoreCase), 714, 127);
            Texto("Nombre de trabajo", o.nombre_trabajo, 244, 159, 562, 10, true);
            y -= 6;
            Fila("CANTIDAD", o.cantidad?.ToString(), 15);
            Fila("TIPO DE DISEÑO", tipoDiseno);
            if (!string.IsNullOrWhiteSpace(o.prioridad) && !urgente && !string.Equals(o.prioridad.Trim(), "NORMAL", StringComparison.OrdinalIgnoreCase))
                Fila("PRIORIDAD", o.prioridad);
            Fila("ESPECIFICACIONES", o.especificaciones);

            if (detalle.Lona)
            {
                y -= 5;
                Franja(175, 307);
                Texto("Medida de lona", o.lona_medida, 140, 192, 179);
                Marca(o.lona_normal == "SI", 484, 188);
                Marca(o.lona_traslucida == "SI", 580, 188);
                Marca(o.lona_impresion_uv == "SI", 711, 188);
                Marca(o.lona_impresion_ecosolvente == "SI", 812, 188);
                Marca(o.lona_acabado_byo == "SI", 191, 217);
                Marca(o.lona_acabado_bastilla == "SI", 290, 217);
                Marca(o.lona_acabado_sobrante == "SI", 416, 217);
                Marca(o.lona_acabado_bolsa == "SI", 517, 217);
                Texto("Otros acabados de lona", o.lona_acabado_otro, 543, 233, 269, lineas: 2);
                Texto("Observaciones de lona", o.lona_acabado_observaciones, 41, 263, 482, lineas: 2);
                y -= 1;
            }
            if (detalle.Vinil)
            {
                y -= 4;
                Franja(309, 434);
                Texto("Medida de vinil", o.vinil_medida, 133, 327, 181);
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
                Texto("Observaciones de vinil", o.vinil_observaciones, 41, 390, 773, lineas: 3);
                Fila("OTROS (ESPECIFICAR)", detalle.OtrosVinil);
            }
            if (detalle.Otro)
            {
                y -= 4;
                Franja(436, 463);
                Texto("Tipo de otro material", "TIPO: " + o.otro_material, 151, 454, 649);
                Fila("MEDIDA", detalle.MedidaOtro);
                Fila("OBSERVACIONES", detalle.ObservacionesOtro);
            }

            Fila("NOTAS", Unir(o.otros_4, o.notas_recepcion));
            Fila("RUTA", o.ruta);
            foreach (var dato in adicionales) Fila("DETALLE", dato);
            if (EntornoAprobado.EsAislado)
            {
                y -= 7;
                Fila("ENTORNO DE PRUEBAS", "", 8, mostrarVacia: true);
            }
        }

        private float TopeFranja;
        private float InicioFranja;

        private void Franja(float desde, float hasta)
        {
            TopeFranja = y;
            InicioFranja = desde;
            float altura = (hasta - desde) * Escala;
            lienzo.SaveState().Rectangle(Izquierda, y - altura, 612 - 2 * Izquierda, altura)
                .Clip().EndPath()
                .AddXObject(plantilla, AnchoPlantilla * Escala / original.GetWidth(), 0, 0,
                    AltoPlantilla * Escala / original.GetHeight(), Izquierda, y - (AltoPlantilla - desde) * Escala);
            lienzo.RestoreState();
            y -= altura;
        }

        private void Texto(string etiqueta, string valor, float x, float fila, float ancho, float tamano = 0, bool fuerte = false, int lineas = 1)
        {
            if (string.IsNullOrWhiteSpace(valor)) return;
            var fuente = fuerte ? negrita : letra;
            tamano = tamano == 0 ? puntos : tamano;
            var texto = Lineas(valor, fuente, tamano, ancho * Escala);
            if (texto.Count > lineas)
            {
                adicionales.Add(etiqueta + ": " + valor.Trim());
                texto = new List<string> { "Ver detalle" };
                tamano = puntos;
            }
            for (int i = 0; i < texto.Count; i++)
                Escribir(texto[i], fuente, tamano, Izquierda + x * Escala,
                    TopeFranja - (fila - InicioFranja) * Escala - i * (tamano + 1));
        }

        private void Marca(bool elegida, float x, float fila)
        {
            if (!elegida) return;
            float a = Izquierda + x * Escala, b = TopeFranja - (fila - InicioFranja) * Escala;
            lienzo.SetLineWidth(.9f).MoveTo(a - 2.6f, b - 2.6f).LineTo(a + 2.6f, b + 2.6f)
                .MoveTo(a - 2.6f, b + 2.6f).LineTo(a + 2.6f, b - 2.6f).Stroke();
        }

        private void Fila(string etiqueta, string valor, float tamano = 0, bool mostrarVacia = false)
        {
            if (string.IsNullOrWhiteSpace(valor) && !mostrarVacia) return;
            tamano = tamano == 0 ? puntos : tamano;
            var fuente = tamano > 11 ? negrita : letra;
            float x = Izquierda + 33 * Escala;
            float ancho = (820 - 33) * Escala;
            float sangria = negrita.GetWidth(etiqueta, puntos) + 8;
            var lineas = Lineas(valor, fuente, tamano, ancho - sangria - 9);
            float paso = tamano + 3;
            float alto = Math.Max(1, lineas.Count) * paso + 6;
            if (y - alto >= Inferior)
            {
                lienzo.SaveState().SetFillColor(new DeviceGray(.91f)).Rectangle(x, y - alto, ancho, alto).Fill().RestoreState();
                Escribir(etiqueta, negrita, puntos, x + 4, y - tamano - 2);
                for (int i = 0; i < lineas.Count; i++)
                    Escribir(lineas[i], fuente, tamano, x + sangria, y - tamano - 2 - i * paso);
            }
            y -= alto + 2;
        }

        private static List<string> Lineas(string valor, PdfFont fuente, float tamano, float ancho)
        {
            var lineas = new List<string>();
            string restante = Regex.Replace(valor?.Trim() ?? "", @"\s+", " ");
            while (restante.Length > 0)
            {
                int n = restante.Length;
                while (n > 1 && fuente.GetWidth(restante.Substring(0, n), tamano) > ancho) n--;
                if (n < restante.Length)
                {
                    int espacio = restante.LastIndexOf(' ', n - 1, n);
                    if (espacio > 0) n = espacio;
                }
                lineas.Add(restante.Substring(0, n));
                restante = restante.Substring(n).TrimStart();
            }
            return lineas;
        }

        private void Escribir(string texto, PdfFont fuente, float tamano, float x, float posicion) =>
            lienzo.BeginText().SetFontAndSize(fuente, tamano).MoveText(x, posicion).ShowText(texto).EndText();

        private static string Unir(params string[] valores) =>
            string.Join(" · ", valores.Where(v => !string.IsNullOrWhiteSpace(v)));
    }
}
