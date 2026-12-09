using System;
using System.Linq;
using ImpresosAlvarez.Entity;

namespace ImpresosAlvarez
{
    internal sealed class DetalleLona
    {
        public bool Lona { get; set; }
        public bool Vinil { get; set; }
        public bool Otro { get; set; }
        public string MedidaOtro { get; set; }
        public string ObservacionesOtro { get; set; }
        public string OtrosVinil { get; set; }
        public string Correo { get; set; }

        private static bool TieneDatos(params string[] valores) =>
            valores.Any(s => !string.IsNullOrWhiteSpace(s) && !s.Trim().Equals("NO", StringComparison.OrdinalIgnoreCase));

        internal static DetalleLona Leer(ImpresosBDEntities db, Ordenes o)
        {
            var detalle = db.Database.SqlQuery<DetalleLona>(@"
SELECT lona Lona, vinil Vinil, otro Otro, medida_otro MedidaOtro, observaciones_otro ObservacionesOtro,
       otros_vinil OtrosVinil, correo Correo
FROM dbo.OrdenLonaDetalle WHERE id_orden=@p0;", o.id_orden).SingleOrDefault();
            if (detalle != null) return detalle;

            return new DetalleLona
            {
                Lona = TieneDatos(o.lona_medida, o.lona_normal, o.lona_traslucida, o.lona_impresion_uv,
                    o.lona_impresion_ecosolvente, o.lona_acabado_byo, o.lona_acabado_bastilla,
                    o.lona_acabado_sobrante, o.lona_acabado_bolsa, o.lona_acabado_otro, o.lona_acabado_observaciones),
                Vinil = TieneDatos(o.vinil_medida, o.vinil_tipo_brillante, o.vinil_tipo_mate, o.vinil_impresion_uv,
                    o.vinil_impresion_ecosolvente, o.vinil_econo, o.vinil_ecogris, o.vinil_alta, o.vinil_micro,
                    o.vinil_trans, o.vinil_est_blanco, o.vinil_est_trans, o.vinil_reflejante, o.vinil_observaciones),
                Otro = TieneDatos(o.otro_material),
                Correo = db.Database.SqlQuery<string>(
                    "SELECT contacto_correo FROM dbo.FlujoDisenoPruebas WHERE id_orden=@p0;", o.id_orden).SingleOrDefault()
            };
        }

        internal void Guardar(ImpresosBDEntities db, int id)
        {
            if (!Lona && !Vinil && !Otro)
                throw new InvalidOperationException("Selecciona al menos un material de la orden.");
            db.Database.ExecuteSqlCommand(@"
UPDATE dbo.OrdenLonaDetalle WITH(UPDLOCK,HOLDLOCK) SET lona=@p1,vinil=@p2,otro=@p3,
 medida_otro=@p4,observaciones_otro=@p5,otros_vinil=@p6,correo=@p7 WHERE id_orden=@p0;
IF @@ROWCOUNT=0 INSERT dbo.OrdenLonaDetalle(id_orden,lona,vinil,otro,medida_otro,observaciones_otro,otros_vinil,correo)
 VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7);
UPDATE dbo.FlujoDisenoPruebas SET contacto_correo=NULLIF(@p7,N'') WHERE id_orden=@p0;",
                id, Lona, Vinil, Otro, MedidaOtro ?? "", ObservacionesOtro ?? "", OtrosVinil ?? "", Correo ?? "");
        }
    }
}
