using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ImpresosAlvarez
{
    internal static class ConsultaCobranza
    {
        internal static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-MX");

        internal sealed class Consulta
        {
            internal List<Documento> Filas = new List<Documento>();
            internal int Cruces;
        }

        public sealed class Documento
        {
            public int NotaId { get; set; }
            public string Folio { get; set; }
            public string Cliente { get; set; }
            public DateTime? Fecha { get; set; }
            public DateTime? Vencimiento { get; set; }
            public decimal Original { get; set; }
            public decimal Pagos { get; set; }
            public decimal Saldo => Math.Max(0, Original - Pagos);
            public int? Antiguedad => Fecha.HasValue ? Math.Max(0, (DateTime.Today - Fecha.Value.Date).Days) : (int?)null;
            public string Estado { get; set; }
        }

        internal static Consulta CargarNotas()
        {
            using (var db = new ImpresosBDEntities())
            {
                db.Database.CommandTimeout=120;
                var clientes = db.Clientes.AsNoTracking().Select(c => new { c.id_cliente, c.nombre, c.pseudonimo })
                    .ToDictionary(c => c.id_cliente, c => c.nombre ?? c.pseudonimo ?? "");
                return Notas(db, clientes);
            }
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
                var fila = Crear(nota.numero, nombre, FechaDe(nota.fecha), nota.total, abonos);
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

        private static Documento Crear(string folio, string cliente, DateTime? fecha, double? original, decimal pagos)
        {
            decimal importe = Importe(original);
            if (importe <= pagos) return null;
            return new Documento { Folio = folio ?? "", Cliente = cliente, Fecha = fecha,
                Original = importe, Pagos = pagos, Estado = pagos > 0 ? "Parcial" : "Pendiente" };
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
    }
}