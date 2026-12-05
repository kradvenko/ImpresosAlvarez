using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ImpresosAlvarez.Clases
{
    public class VentaDirectaItem
    {
        public int id_insumo { get; set; }
        public string descripcion { get; set; }
        public double precio { get; set; }
        public int cantidad { get; set; }
        public double total { get; set; }
        public string Corte { get; set; }
        public int Rendimiento { get; set; } = 1;
        public bool EsCorte => !string.IsNullOrWhiteSpace(Corte);
        public int PiezasResultantes => checked(cantidad * Rendimiento);
        public double TarifaAplicada { get; set; }
        public string DetalleCorte => EsCorte ? Corte + " · " + PiezasResultantes + " pzas" : "";
        internal decimal? PrecioPareja {get;set;}

        internal void Calcular()
        {
            decimal unitario = (decimal)precio;
            decimal piezas = PrecioPareja.HasValue
                ? cantidad / 2 * PrecioPareja.Value + cantidad % 2 * unitario
                : cantidad * unitario;
            total = (double)Math.Round(piezas+(decimal)TarifaAplicada,2,MidpointRounding.AwayFromZero);
        }

        public VentaDirectaItem(int id_insumo, string descripcion, double precio, int cantidad)
        {
            this.id_insumo = id_insumo;
            this.descripcion = descripcion;
            this.precio = precio;
            this.cantidad = cantidad;
            this.total = precio * cantidad;
        }
    }
}
