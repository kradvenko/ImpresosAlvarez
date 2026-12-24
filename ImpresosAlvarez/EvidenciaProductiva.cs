using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ImpresosAlvarez
{
    internal static class EvidenciaProductiva
    {
        public sealed class Trabajo
        {
            public int Orden { get; set; }
            public int Persona { get; set; }
            public string Nombre { get; set; }
            public string Area { get; set; }
            public string Folio { get; set; }
            public string Descripcion { get; set; }
            public string Actividad { get; set; }
            public string Medida { get; set; }
            public bool MedidaUnitaria { get; set; }
            public decimal? MetrosCuadrados => MedidaUnitaria ? EstimarSuperficie(Medida, Cantidad) : null;
            public int? Cantidad { get; set; }
            public DateTime Fecha { get; set; }
            public int? Minutos { get; set; }
            public decimal? Total { get; set; }
            public string EstadoOrden { get; set; }
            public bool Acredita { get; set; }
        }

        internal static decimal? EstimarSuperficie(string medida, int? cantidad)
        {
            if (cantidad.GetValueOrDefault() <= 0 || string.IsNullOrWhiteSpace(medida)) return null;
            var partes = Regex.Match(medida, @"^\s*(?<a>[0-9]+(?:[.,][0-9]+)?)\s*(?<u1>mm|cm|m)?\s*[x×]\s*(?<b>[0-9]+(?:[.,][0-9]+)?)\s*(?<u2>mm|cm|m)\s*$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (!partes.Success ||
                !decimal.TryParse(partes.Groups["a"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var a) ||
                !decimal.TryParse(partes.Groups["b"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var b) ||
                a <= 0 || b <= 0 || a > 100000 || b > 100000) return null;
            string u2 = partes.Groups["u2"].Value.ToLowerInvariant();
            string u1 = partes.Groups["u1"].Success ? partes.Groups["u1"].Value.ToLowerInvariant() : u2;
            return decimal.Round(Metros(a, u1) * Metros(b, u2) * cantidad.Value, 4, MidpointRounding.AwayFromZero);
        }

        private static decimal Metros(decimal valor, string unidad) =>
            unidad == "mm" ? valor / 1000m : unidad == "cm" ? valor / 100m : valor;

        // Las bases legadas usan compatibilidad 100. Valida los valores antes de convertirlos.
        private static string FechaSql(string columna) =>
            "CASE WHEN LEFT(" + columna + ",10) LIKE '[12][0-9][0-9][0-9]-[0-9][0-9]-[0-9][0-9]' " +
            "AND ISDATE(REPLACE(LEFT(" + columna + ",10),'-',''))=1 THEN CONVERT(datetime,REPLACE(LEFT(" + columna + ",10),'-',''),112) " +
            "WHEN ISDATE(" + columna + ")=1 THEN CONVERT(datetime," + columna + ") END";

        internal static List<Trabajo> Leer(ImpresosBDEntities db, DateTime desde, DateTime hasta, string area, bool paraBonos = false, int orden = 0)
        {
            return db.Database.SqlQuery<Trabajo>($@"
SET DATEFORMAT dmy;
WITH evidencia AS (
 SELECT o.id_orden,o.id_receptor_operativo persona,N'RECEPCION' area,N'Capturada' actividad,
        {FechaSql("o.fecha_solicita")} momento,CAST(NULL AS int) minutos,CAST(1 AS bit) acredita,CAST(0 AS bit) utc
 FROM dbo.Ordenes o WHERE o.id_receptor_operativo IS NOT NULL AND (@p4=N'' OR @p4=N'RECEPCION')
 UNION ALL
 SELECT e.id_orden,e.id_usuario,N'RECEPCION',N'Entregada',{FechaSql("e.fecha")},NULL,1,0
 FROM dbo.Entrega e WHERE e.id_usuario IS NOT NULL AND (@p4=N'' OR @p4=N'RECEPCION')
 UNION ALL
 SELECT m.id_orden,COALESCE(m.id_responsable_operativo,CASE WHEN m.accion=N'Terminar' THEN m.id_usuario END),
       CASE WHEN COALESCE(entrada.destino,salida.origen,CASE WHEN f.area=N'Plotter' THEN N'PLOTTER' ELSE N'DISEÑO' END)=N'PLOTTER'
            THEN N'PLOTTER' ELSE N'DISEÑO' END,
       CONCAT(N'Finalizada · ',COALESCE(m.tipo_diseno,N'Sin clasificar')),
       m.momento_utc,CASE WHEN f.iniciada_utc<=m.momento_utc AND f.terminada_utc=m.momento_utc
          THEN DATEDIFF(minute,f.iniciada_utc,m.momento_utc) END,1,1
 FROM dbo.MovimientosDisenoPruebas m JOIN dbo.FlujoDisenoPruebas f ON f.id_orden=m.id_orden
 OUTER APPLY(SELECT TOP(1) a.destino FROM dbo.MovimientoAdministrativoOrden a WHERE a.id_orden=m.id_orden
    AND a.destino IN(N'DISEÑO',N'PLOTTER') AND a.fecha_utc<=m.momento_utc ORDER BY a.id_movimiento DESC) entrada
 OUTER APPLY(SELECT TOP(1) a.origen FROM dbo.MovimientoAdministrativoOrden a WHERE a.id_orden=m.id_orden
    AND a.origen IN(N'DISEÑO',N'PLOTTER') AND a.fecha_utc>=m.momento_utc ORDER BY a.id_movimiento) salida
 WHERE m.accion IN(N'Terminar',N'Cerrar al enviar') AND (@p4=N'' OR @p4=N'DISEÑO')
 UNION ALL
 SELECT e.id_orden,e.id_nuevo,e.area,
        CONCAT(e.accion,CASE WHEN e.area=N'MILI' AND p.tipo_proceso IS NOT NULL THEN N' · '+p.tipo_proceso ELSE N'' END),
        e.instante_utc,CASE WHEN e.accion=N'Terminar' AND p.fin_utc=e.instante_utc THEN DATEDIFF(minute,p.inicio_utc,p.fin_utc) END,
        CASE WHEN e.accion=N'Terminar' THEN 1 ELSE 0 END,1
 FROM dbo.EventosProduccionPruebas e LEFT JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=e.id_orden AND p.area=e.area
 WHERE e.area IN(N'IMPRESION',N'MILI') AND e.accion IN(N'Asignar',N'Reasignar',N'Tomar',N'Iniciar',N'Terminar')
 AND (@p4=N'' OR @p4=N'IMPRESION') AND (@p5=0 OR e.accion=N'Terminar')
 UNION ALL
 SELECT a.id_orden,a.id_colaborador,N'TERMINADO',a.actividad,a.fin_utc,
        CASE WHEN p.inicio_utc<=a.fin_utc AND p.fin_utc=a.fin_utc THEN DATEDIFF(minute,p.inicio_utc,a.fin_utc) END,1,1
 FROM dbo.ActividadTerminadoPruebas a LEFT JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=a.id_orden AND p.area=N'TERMINADO'
 WHERE a.fin_utc IS NOT NULL AND (@p4=N'' OR @p4=N'TERMINADO')
)
SELECT DISTINCT o.id_orden Orden,e.persona Persona,COALESCE(a.nombre COLLATE DATABASE_DEFAULT,u.nombre) Nombre,e.area Area,
       CONVERT(nvarchar(30),o.numero) Folio,o.nombre_trabajo Descripcion,e.actividad Actividad,
       CASE WHEN e.area=N'PLOTTER' THEN
            CASE WHEN material.lona=1 AND material.vinil=0 THEN o.lona_medida
                 WHEN material.vinil=1 AND material.lona=0 THEN o.vinil_medida
                 WHEN material.otro=1 AND material.lona=0 AND material.vinil=0 THEN material.medida_otro
                 ELSE NULLIF(CONCAT(o.lona_medida,CASE WHEN NULLIF(o.lona_medida,N'') IS NOT NULL AND NULLIF(o.vinil_medida,N'') IS NOT NULL THEN N' / ' END,o.vinil_medida),N'') END
       END Medida,
       CONVERT(bit,CASE WHEN e.area=N'PLOTTER' AND material.id_orden IS NOT NULL
            AND CONVERT(int,material.lona)+CONVERT(int,material.vinil)+CONVERT(int,material.otro)=1 THEN 1 ELSE 0 END) MedidaUnitaria,
       o.cantidad Cantidad,e.momento Fecha,e.minutos Minutos,
       CASE WHEN @p5=1 AND ABS(o.total)<10000000000000000.0 THEN CONVERT(decimal(18,2),o.total) END Total,
       o.estado EstadoOrden,CONVERT(bit,e.acredita) Acredita
FROM evidencia e JOIN dbo.Ordenes o ON o.id_orden=e.id_orden
JOIN dbo.Usuarios u ON u.id_usuario=e.persona AND u.tipo<>N'SESION AREA'
LEFT JOIN dbo.ColaboradorOperativo a ON a.id_usuario=e.persona
LEFT JOIN dbo.OrdenLonaDetalle material ON material.id_orden=o.id_orden
WHERE NOT EXISTS(SELECT 1 FROM dbo.IA_Comercial_Maquila ext WHERE ext.id_orden=e.id_orden
 AND e.area IN(N'DISEÑO',N'PLOTTER',N'IMPRESION',N'MILI',N'TERMINADO')
 AND (ext.modalidad=N'Total' OR (ext.area=e.area AND ext.proceso IN (N'Toda el área',e.actividad,(SELECT tipo_proceso FROM dbo.TrabajoProduccionPruebas WHERE id_orden=e.id_orden AND area=e.area AND e.area=N'MILI')))))
 AND e.momento IS NOT NULL AND (@p5=0 OR o.estado<>N'CANCELADA') AND (@p6=0 OR o.id_orden=@p6)
  AND ((@p5=0 AND ((e.utc=1 AND e.momento>=@p2 AND e.momento<@p3)
                OR (e.utc=0 AND e.momento>=@p0 AND e.momento<@p1)))
    OR (@p5=1 AND (@p6<>0 OR
          ({FechaSql("o.fecha_solicita")}>=@p0 AND {FechaSql("o.fecha_solicita")}<@p1)
       OR EXISTS(SELECT 1 FROM dbo.Entrega d WHERE d.id_orden=o.id_orden
                    AND {FechaSql("d.fecha")}>=@p0 AND {FechaSql("d.fecha")}<@p1))));",
                desde, hasta, desde.ToUniversalTime(), hasta.ToUniversalTime(), area ?? "", paraBonos, orden).ToList();
        }
    }
}
