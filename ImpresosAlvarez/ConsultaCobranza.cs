using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

namespace ImpresosAlvarez
{
    internal static class ConsultaCobranza
    {
        internal static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-MX");

        internal sealed class Consulta
        {
            internal List<Documento> Filas = new List<Documento>();
            internal int SinMetodo, Cruces;
        }

        public sealed class Documento
        {
            public int FacturaId { get; set; }
            public int NotaId { get; set; }
            public int? ClienteId { get; set; }
            public int ContribuyenteId { get; set; }
            public string Folio { get; set; }
            public string Cliente { get; set; }
            public string Metodo { get; set; }
            public DateTime? Fecha { get; set; }
            public DateTime? Vencimiento { get; set; }
            public decimal Original { get; set; }
            public decimal Pagos { get; set; }
            internal bool SinSaldo { get; set; }
            public decimal Saldo => SinSaldo ? 0 : Math.Max(0, Original - Pagos);
            public int? Antiguedad => Fecha.HasValue ? Math.Max(0, (DateTime.Today - Fecha.Value.Date).Days) : (int?)null;
            public string Estado { get; set; }
        }

        internal static Consulta Cargar(bool facturas, bool control = false)
        {
            using (var db = new ImpresosBDEntities())
            {
                db.Database.CommandTimeout=120;
                var clientes = db.Clientes.AsNoTracking().Select(c => new { c.id_cliente, c.nombre, c.pseudonimo })
                    .ToDictionary(c => c.id_cliente, c => c.nombre ?? c.pseudonimo ?? "");
                if (facturas) return Facturas(db, clientes, control);
                return Notas(db, clientes);
            }
        }

        private static Consulta Facturas(ImpresosBDEntities db, Dictionary<int,string> clientes, bool control)
        {
            var consulta = new Consulta();
            var vigentes = db.Facturas.AsNoTracking().Where(f => f.estado == null ||
                (!f.estado.ToUpper().Contains("CANCEL") && !f.estado.ToUpper().Contains("ANUL")));
            var pendientes=control?db.Facturas.AsNoTracking():vigentes.Where(f=>f.total>0 &&
                (f.pagada==null || (f.pagada.Trim().ToUpper()!="SI" && f.pagada.Trim().ToUpper()!="SÍ" &&
                 f.pagada.Trim().ToUpper()!="PAGADA")));
            var documentos = pendientes.ToList();
            var pagos = db.Pagos.Where(p => pendientes.Any(f => f.id_factura == p.id_factura))
                .GroupBy(p => p.id_factura).Select(g => new { Id = g.Key, Total = g.Sum(p => p.cantidad) })
                .ToDictionary(p => p.Id, p => Importe(p.Total));
            var digitales = db.FacturaDigital.AsNoTracking().Where(d => pendientes.Any(f => f.id_factura == d.id_factura))
                .OrderByDescending(d => d.id_factura_digital).ToList().GroupBy(d => d.id_factura).ToDictionary(g => g.Key, g => g.First());
            var reemplazados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var xml in db.Database.SqlQuery<string>(@"
SELECT CONVERT(nvarchar(max),d.xml) FROM dbo.FacturaDigital d JOIN dbo.Facturas f ON f.id_factura=d.id_factura
WHERE d.fecha_cancelado IS NULL AND CONVERT(nvarchar(max),d.xml) LIKE N'%TipoRelacion%'
 AND (f.estado IS NULL OR (UPPER(f.estado) NOT LIKE N'%CANCEL%' AND UPPER(f.estado) NOT LIKE N'%ANUL%'));"))
            {
                var raiz = LeerXml(xml);
                if (Timbre(raiz) == null) continue;
                foreach (var relacion in raiz.Descendants().Where(x => x.Name.LocalName == "CfdiRelacionados" && Atributo(x,"TipoRelacion") == "04"))
                    foreach (var elemento in relacion.Elements()) reemplazados.Add(Atributo(elemento,"UUID") ?? "");
            }

            var complementos = db.Parcialidades.AsNoTracking().Where(p => p.id_factura.HasValue && p.estado == "ACTIVO" &&
                    p.fecha_cancelado == null && p.pagado > 0 && pendientes.Any(f => f.id_factura == p.id_factura.Value))
                .OrderByDescending(p => p.id_parcialidad).ToList().GroupBy(p => p.id_factura.Value).ToDictionary(g => g.Key, g => g.ToList());

            foreach (var factura in documentos)
            {
                digitales.TryGetValue(factura.id_factura, out var digital);
                string estado = factura.estado?.Trim().ToUpperInvariant() ?? "";
                bool cancelada = digital?.fecha_cancelado != null || estado.Contains("CANCEL") || estado.Contains("ANUL");
                if (!control && cancelada) continue;
                var raiz = LeerXml(digital?.xml);
                string uuid = Atributo(Timbre(raiz), "UUID");
                bool sustituida=!string.IsNullOrWhiteSpace(uuid) && reemplazados.Contains(uuid);
                if (!control && sustituida) continue;
                string tipo = Atributo(raiz, "TipoDeComprobante");
                if (!control && tipo!=null && !tipo.Equals("I",StringComparison.OrdinalIgnoreCase) && !tipo.Equals("ingreso",StringComparison.OrdinalIgnoreCase)) continue;
                string metodo = Atributo(raiz, "MetodoPago")?.Trim().ToUpperInvariant();
                if(metodo=="PAGO EN UNA SOLA EXHIBICIÓN" || metodo=="PAGO EN UNA SOLA EXHIBICION")metodo="PUE";
                if(metodo=="PAGO EN PARCIALIDADES" || metodo=="PAGO EN PARCIALIDADES O DIFERIDO")metodo="PPD";
                if (metodo != "PUE" && metodo != "PPD")
                {
                    metodo = "Sin confirmar";
                }

                pagos.TryGetValue(factura.id_factura, out decimal abonos);
                decimal complementado = 0;
                if (complementos.TryGetValue(factura.id_factura, out var parciales))
                {
                    var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var parcial in parciales)
                    {
                        string timbre = Atributo(Timbre(LeerXml(parcial.xml)), "UUID");
                        if (!string.IsNullOrWhiteSpace(timbre) && vistos.Add(timbre)) complementado += Importe(parcial.pagado);
                    }
                }

                // The legacy ledger and CFDI can represent the same collection. The schema has no shared payment ID.
                decimal reconocido = Math.Max(abonos, complementado);
                var fecha = FechaDe(Atributo(raiz, "Fecha")) ?? FechaDe(factura.fecha);
                decimal total=Importe(factura.total);
                string pagada=factura.pagada?.Trim().ToUpperInvariant();
                bool liquidada=(total>0 && reconocido>=total) || pagada=="SI" || pagada=="SÍ" || pagada=="PAGADA" || estado=="LIQUIDADA" || estado=="PAGADA";
                if(!control && (liquidada || total<=0))continue;
                var fila=new Documento{FacturaId=factura.id_factura,ClienteId=factura.id_cliente,ContribuyenteId=factura.id_contribuyente,Folio=factura.numero??"",Cliente=Nombre(clientes,factura.id_cliente),Metodo=metodo,
                    Fecha=fecha,Original=total,Pagos=reconocido,SinSaldo=cancelada||sustituida||liquidada,
                    Estado=cancelada?"Cancelada":sustituida?"Sustituida":liquidada?"Liquidada":reconocido>0?"Parcial":"Pendiente"};
                if(metodo=="Sin confirmar")consulta.SinMetodo++;
                if (abonos > 0 && complementado > 0 && abonos != complementado)
                    fila.Estado += " · Conciliar pagos y CFDI";
                if (metodo == "PUE" && fila.Saldo>0) fila.Estado += AlertaMes(fecha, DateTime.Today);
                consulta.Filas.Add(fila);
            }
            return consulta;
        }

        private static Consulta Notas(ImpresosBDEntities db, Dictionary<int,string> clientes)
        {
            var consulta = new Consulta();
            var pendientes = db.Notas.AsNoTracking().Where(n => n.estado == "ACTIVO" && n.pagada == "NO" && n.total > 0);
            var notas = pendientes.ToList();
            var pagos = db.PagosNotas.Where(p => pendientes.Any(n => n.id_nota == p.id_nota))
                .GroupBy(p => p.id_nota).Select(g => new { Id = g.Key, Total = g.Sum(p => p.cantidad) })
                .ToDictionary(p => p.Id, p => Importe(p.Total));
            var relaciones = db.NotaOrden.Where(n => pendientes.Any(p => p.id_nota == n.id_nota))
                .Select(n => new { n.id_nota, n.id_orden }).Distinct().ToList()
                .GroupBy(n => n.id_nota).ToDictionary(g => g.Key, g => g.Select(n => n.id_orden).ToList());
            var facturasCanceladas=new HashSet<int>(db.FacturaDigital.AsNoTracking()
                .Where(d=>d.fecha_cancelado!=null).Select(d=>d.id_factura).Distinct().ToList());
            var ordenesPendientes=new HashSet<int>(relaciones.Values.SelectMany(ids=>ids));
            var crucesFacturas=(from fo in db.FacturaOrden.AsNoTracking()
                join f in db.Facturas.AsNoTracking() on fo.id_factura equals f.id_factura
                where f.estado=="ACTIVO"
                select new{fo.id_factura,fo.id_orden}).Distinct().ToList();
            var facturadas=new HashSet<int>(crucesFacturas.Where(x=>ordenesPendientes.Contains(x.id_orden)&&
                !facturasCanceladas.Contains(x.id_factura)).Select(x=>x.id_orden));

            foreach (var nota in notas)
            {
                pagos.TryGetValue(nota.id_nota, out decimal abonos);
                string nombre = Nombre(clientes, nota.id_cliente);
                if (nombre.IndexOf("VARIOS", StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrWhiteSpace(nota.solicita))
                    nombre += " / " + nota.solicita;
                var fila = Crear(nota.numero, nombre, null, FechaDe(nota.fecha), nota.total, abonos);
                if (fila == null) continue;
                fila.NotaId=nota.id_nota;
                if (relaciones.TryGetValue(nota.id_nota, out var ordenes) && ordenes.Any(facturadas.Contains))
                {
                    if (!ordenes.All(facturadas.Contains)) consulta.Cruces++;
                    continue;
                }
                consulta.Filas.Add(fila);
            }
            return consulta;
        }

        private static Documento Crear(string folio, string cliente, string metodo, DateTime? fecha, double? original, decimal pagos)
        {
            decimal importe = Importe(original);
            if (importe <= pagos) return null;
            return new Documento { Folio = folio ?? "", Cliente = cliente, Metodo = metodo, Fecha = fecha,
                Original = importe, Pagos = pagos, Estado = pagos > 0 ? "Parcial" : "Pendiente" };
        }

        private static string AlertaMes(DateTime? fecha, DateTime hoy)
        {
            if (!fecha.HasValue) return " · Emisión sin fecha";
            var comienzo = new DateTime(hoy.Year, hoy.Month, 1);
            if (fecha < comienzo) return " · Mes anterior";
            if (fecha >= comienzo.AddMonths(1)) return " · Emisión futura";
            int dias = (comienzo.AddMonths(1).AddDays(-1) - hoy.Date).Days;
            return dias == 0 ? " · Cierre hoy" : dias <= 5 ? " · Cierre en " + dias + " d" : "";
        }

        private static DateTime? FechaDe(string valor)
        {
            DateTime fecha;
            var formatos = new[] { "d/M/yyyy", "d-M-yyyy", "d/M/yy", "yyyy-MM-dd", "yyyy/M/d", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ss.FFFFFFFK" };
            if (DateTime.TryParseExact((valor ?? "").Trim(), formatos, Cultura, DateTimeStyles.AllowWhiteSpaces, out fecha))
                return fecha.Date;
            return null;
        }

        private static decimal Importe(double? valor)
        {
            return valor.HasValue && !double.IsNaN(valor.Value) && !double.IsInfinity(valor.Value)
                ? Math.Round((decimal)valor.Value, 2, MidpointRounding.AwayFromZero) : 0;
        }

        private static string Nombre(Dictionary<int,string> clientes, int? id)
            => id.HasValue && clientes.TryGetValue(id.Value, out string nombre) ? nombre : "";

        private static XElement LeerXml(string xml)
        {
            if (string.IsNullOrWhiteSpace(xml)) return null;
            try
            {
                using (var entrada = new StringReader(xml))
                using (var lector = XmlReader.Create(entrada, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                    return XElement.Load(lector);
            }
            catch (XmlException) { return null; }
        }

        private static XElement Timbre(XElement raiz) => raiz?.Descendants().FirstOrDefault(x => x.Name.LocalName == "TimbreFiscalDigital");

        private static string Atributo(XElement elemento, string nombre) => elemento?.Attributes()
            .FirstOrDefault(x => x.Name.LocalName.Equals(nombre, StringComparison.OrdinalIgnoreCase))?.Value;
    }
}