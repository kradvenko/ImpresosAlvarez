using ImpresosAlvarez.Entity;
using System;
using System.Globalization;
using System.Linq;

namespace ImpresosAlvarez
{
    internal static class ProteccionFolios
    {
        internal const string Orden = "Orden";
        internal const string Nota = "Nota";

        internal sealed class Documento
        {
            public int Id { get; set; }
            public string Folio { get; set; }
        }

        internal static void Bloquear(ImpresosBDEntities db,string familia)
        {
            db.Database.ExecuteSqlCommand(@"
DECLARE @resultado int,@recurso nvarchar(255)=N'ImpresosAlvarez.Folio.'+@p0;
EXEC @resultado=sys.sp_getapplock @Resource=@recurso,@LockMode=N'Exclusive',@LockOwner=N'Transaction',@LockTimeout=30000;
IF @resultado<0 THROW 51055,N'El consecutivo está ocupado. Reintenta en esta misma ventana.',1;",familia);
        }

        internal static Documento BuscarGuardado(ImpresosBDEntities db,string familia,Guid solicitud) =>
            db.Database.SqlQuery<Documento>(@"
SELECT id_documento Id,folio Folio FROM dbo.OperacionGuardado WHERE familia=@p0 AND solicitud=@p1;",familia,solicitud).SingleOrDefault();

        internal static void RegistrarGuardado(ImpresosBDEntities db,string familia,Guid solicitud,int id,string folio) =>
            db.Database.ExecuteSqlCommand(@"
INSERT dbo.OperacionGuardado(familia,solicitud,id_documento,folio) VALUES(@p0,@p1,@p2,@p3);",familia,solicitud,id,folio);

        internal static int SiguienteNumero(string valor)
        {
            if(!int.TryParse(valor,NumberStyles.Integer,CultureInfo.InvariantCulture,out int folio) || folio<1)
                throw new InvalidOperationException("El consecutivo actual es inválido. Verifica su valor antes de emitir.");
            return folio;
        }

    }
}
