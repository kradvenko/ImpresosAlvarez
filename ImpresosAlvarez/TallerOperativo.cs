using System;
using System.Linq;
using System.Data.SqlClient;
using System.Collections.Generic;
using ImpresosAlvarez.Entity;

namespace ImpresosAlvarez
{
    internal static class TallerOperativo
    {
        internal static readonly string[] Areas = { "IMPRESION", "MILI", "DISEÑO", "PLOTTER", "TERMINADO" };
        internal static bool Gestion(Usuarios u) => u?.tipo=="ADMIN" || u?.tipo=="RECEPCION";

        internal static List<string> Catalogo(string area)
        {
            using (var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<string>("SELECT nombre FROM dbo.MaquinaOperativa WHERE activa=1 AND area=@p0 ORDER BY nombre",area).ToList();
        }

        // La versión del folio ya se comprobó. Este registro comparte su transacción.
        internal static void Registrar(SqlCommand cmd)
        {
            cmd.CommandText=@"
DECLARE @ahora datetime2=SYSUTCDATETIME();
UPDATE dbo.TramoOperativo SET fin_utc=ISNULL(p.fin_utc,@ahora),cierre=@accion
FROM dbo.TramoOperativo t JOIN dbo.TrabajoProduccionPruebas p ON p.id_orden=t.id_orden AND p.area=t.area
WHERE t.id_orden=@id AND t.area=@area AND t.fin_utc IS NULL;

INSERT dbo.TramoOperativo(id_orden,area,actividad,id_responsable,id_asigna,id_registra,id_maquina,maquina,inicio_utc,cantidad)
SELECT p.id_orden,p.area,ISNULL(p.tipo_proceso,p.area),p.id_responsable,
 CASE WHEN @accion=N'Iniciar' AND @anterior IS NULL THEN @actor WHEN @accion=N'Cambiar máquina' THEN previo.id_asigna ELSE a.id_actor END,
 @actor,m.id_maquina,p.maquina,CASE WHEN @accion=N'Iniciar' THEN p.inicio_utc ELSE @ahora END,o.cantidad
FROM dbo.TrabajoProduccionPruebas p JOIN dbo.Ordenes o ON o.id_orden=p.id_orden
LEFT JOIN dbo.MaquinaOperativa m ON m.area=p.area AND m.nombre=p.maquina
OUTER APPLY(SELECT TOP(1) e.id_actor FROM dbo.EventosProduccionPruebas e
 WHERE e.id_orden=@id AND e.area=@area AND e.id_nuevo=p.id_responsable
 AND e.accion IN ('Asignar','Reasignar','Tomar') AND e.instante_utc>=p.ingreso_utc ORDER BY e.id_evento DESC)a
OUTER APPLY(SELECT TOP(1) t.id_asigna FROM dbo.TramoOperativo t
 WHERE t.id_orden=@id AND t.area=@area AND t.id_responsable=p.id_responsable ORDER BY t.id_tramo DESC) previo
WHERE p.id_orden=@id AND p.area=@area AND p.inicio_utc IS NOT NULL AND p.fin_utc IS NULL AND p.id_responsable IS NOT NULL;";
            cmd.ExecuteNonQuery();
        }
    }
}