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
        private const string Fiscal = "CFDI";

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

        internal static int ReservarFactura(Guid solicitud,int contribuyente,string serie)
        {
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction())
            {
                Bloquear(db,Fiscal);
                if(db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.ReservaFactura WHERE id_contribuyente=@p0 AND estado IN('PREPARADA','ENVIADA');",contribuyente).Single()!=0)
                    throw new InvalidOperationException("Este emisor tiene una factura en curso o pendiente de comprobar. Consulta su reserva antes de emitir otra.");

                var contador=db.Database.SqlQuery<string>(
                    "SELECT numero_factura FROM dbo.Contribuyentes WITH(UPDLOCK,HOLDLOCK) WHERE id_contribuyente=@p0;",contribuyente).Single();
                int folio=SiguienteNumero(contador);
                while(db.Database.SqlQuery<int>(@"
SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.ReservaFactura WHERE id_contribuyente=@p0 AND folio=@p1)
 OR EXISTS(SELECT 1 FROM dbo.Facturas WHERE id_contribuyente=@p0
    AND (numero=CONVERT(nvarchar(20),@p1) OR
         CASE WHEN LEN(LTRIM(RTRIM(numero))) BETWEEN 1 AND 10
            AND LTRIM(RTRIM(numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%'
         THEN CONVERT(bigint,LTRIM(RTRIM(numero))) END=@p1))
 THEN 1 ELSE 0 END;",contribuyente,folio).Single()!=0)
                    folio=checked(folio+1);

                db.Database.ExecuteSqlCommand(@"
INSERT dbo.ReservaFactura(solicitud,id_contribuyente,serie,folio,estado) VALUES(@p0,@p1,@p2,@p3,'PREPARADA');
UPDATE dbo.Contribuyentes SET numero_factura=@p4 WHERE id_contribuyente=@p1;",
                    solicitud,contribuyente,serie,folio,checked(folio+1).ToString(CultureInfo.InvariantCulture));
                tx.Commit();
                return folio;
            }
        }

        internal static void MarcarEnvioFactura(Guid solicitud)
        {
            using(var db=new ImpresosBDEntities())
                if(db.Database.ExecuteSqlCommand(@"
UPDATE dbo.ReservaFactura SET estado='ENVIADA',cambiada_utc=SYSUTCDATETIME()
WHERE solicitud=@p0 AND estado='PREPARADA';",solicitud)!=1)
                    throw new InvalidOperationException("La reserva ya fue utilizada o no está disponible para enviar.");
        }

        internal static void ConfirmarFactura(ImpresosBDEntities db,Guid solicitud,int factura)
        {
            if(db.Database.ExecuteSqlCommand(@"
UPDATE r SET estado='GUARDADA',id_factura=f.id_factura,cambiada_utc=SYSUTCDATETIME()
FROM dbo.ReservaFactura r JOIN dbo.Facturas f ON f.id_factura=@p1
 AND f.id_contribuyente=r.id_contribuyente AND f.numero=CONVERT(nvarchar(20),r.folio)
WHERE r.solicitud=@p0 AND r.estado='ENVIADA';",solicitud,factura)!=1)
                throw new InvalidOperationException("La factura no corresponde a la reserva de su emisor y folio.");
        }

        internal static string CerrarIntentoFactura(Guid solicitud)
        {
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<string>(@"
UPDATE dbo.ReservaFactura SET estado='ABANDONADA',cambiada_utc=SYSUTCDATETIME()
WHERE solicitud=@p0 AND estado='PREPARADA';
SELECT estado FROM dbo.ReservaFactura WHERE solicitud=@p0;",solicitud).SingleOrDefault();
        }
    }
}
