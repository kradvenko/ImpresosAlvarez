using ImpresosAlvarez.Clases;
using ImpresosAlvarez.Entity;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Layout;
using iText.Layout.Element;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.Linq;

namespace ImpresosAlvarez
{
    internal static class NotaVentaDesarrollo
    {
        internal static int ReservarFolio(ImpresosBDEntities db)
        {
            var folio=ProteccionFolios.SiguienteNumero(db.Database.SqlQuery<string>(@"SELECT numero FROM dbo.NumeroNota WITH(UPDLOCK,HOLDLOCK)
WHERE id_numeronota=1;").Single());
            while(db.Database.SqlQuery<int>(@"
SELECT CASE WHEN EXISTS(SELECT 1 FROM dbo.Notas WHERE
 numero=CONVERT(nvarchar(20),@p0) OR
 CASE WHEN LEN(LTRIM(RTRIM(numero))) BETWEEN 1 AND 10
  AND LTRIM(RTRIM(numero)) COLLATE Latin1_General_100_BIN2 NOT LIKE N'%[^0-9]%'
 THEN CONVERT(bigint,LTRIM(RTRIM(numero))) END=@p0)
 THEN 1 ELSE 0 END;",folio).Single()!=0)
                folio=checked(folio+1);
            db.Database.ExecuteSqlCommand("UPDATE dbo.NumeroNota SET numero=@n WHERE id_numeronota=1",
                new SqlParameter("@n",checked(folio+1).ToString(CultureInfo.InvariantCulture)));
            return folio;
        }

        internal static void CrearNota(ImpresosBDEntities db,Notas nota)
        {
            nota.id_nota=db.Database.SqlQuery<int>(@"
DECLARE @id int;
SELECT @id=ISNULL(MAX(id),0)+1 FROM (
 SELECT MAX(id_nota) AS id FROM dbo.Notas WITH(UPDLOCK,HOLDLOCK)
 UNION ALL SELECT MAX(id_nota) FROM dbo.NotaOrden WITH(UPDLOCK,HOLDLOCK)
 UNION ALL SELECT MAX(id_nota) FROM dbo.DetalleNota WITH(UPDLOCK,HOLDLOCK)
 UNION ALL SELECT MAX(id_nota) FROM dbo.PagosNotas WITH(UPDLOCK,HOLDLOCK)
 UNION ALL SELECT MAX(id_nota) FROM dbo.CorteDiario WITH(UPDLOCK,HOLDLOCK)
 UNION ALL SELECT CONVERT(int,IDENT_CURRENT(N'dbo.Notas'))
) usados;
SET IDENTITY_INSERT dbo.Notas ON;
BEGIN TRY
 INSERT dbo.Notas(id_nota,id_cliente,total,pagada,estado,fecha,numero,solicita)
 VALUES(@id,@cliente,@total,@pagada,@estado,@fecha,@numero,@solicita);
 SET IDENTITY_INSERT dbo.Notas OFF;
END TRY
BEGIN CATCH
 SET IDENTITY_INSERT dbo.Notas OFF;
 THROW;
END CATCH;
SELECT @id;",Parametro("@cliente",nota.id_cliente),Parametro("@total",nota.total),Parametro("@pagada",nota.pagada),
                Parametro("@estado",nota.estado),Parametro("@fecha",nota.fecha),Parametro("@numero",nota.numero),Parametro("@solicita",nota.solicita)).Single();
            db.Notas.Attach(nota);
        }

        private static SqlParameter Parametro(string nombre,object valor)=>new SqlParameter(nombre,valor??DBNull.Value);
        internal static string Guardar(Usuarios actor,int clienteId,IList<VentaDirectaItem> partidas,Guid operacion)
        {
            if(actor==null || (actor.tipo!="ADMIN" && actor.tipo!="RECEPCION"))throw new InvalidOperationException("Sesión sin permiso de venta.");
            if(partidas.Count==0 || partidas.Any(p=>p.cantidad<=0||p.precio<=0))throw new InvalidOperationException("Verifica las partidas de la venta.");
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                ProteccionFolios.Bloquear(db,ProteccionFolios.Nota);
                var repetida=db.Database.SqlQuery<string>(@"SELECT n.numero FROM dbo.VentaNotaPruebas v WITH(UPDLOCK,HOLDLOCK)
JOIN dbo.Notas n ON n.id_nota=v.id_nota WHERE v.operacion=@op",new SqlParameter("@op",operacion)).SingleOrDefault();
                if(repetida!=null){tx.Commit();return repetida;}
                var catalogo=db.Insumos.AsNoTracking().Where(i=>i.estado=="ACTIVO").ToDictionary(i=>i.id_insumo);
                decimal tarifa=db.Database.SqlQuery<decimal>("SELECT tarifa_corte FROM dbo.ConfigInventarioPruebas WHERE id=1").Single();
                foreach(var p in partidas)
                {
                    if(!catalogo.TryGetValue(p.id_insumo,out var insumo)||insumo.precio.GetValueOrDefault()<=0)
                        throw new InvalidOperationException("Actualiza el catálogo. Algún material carece de precio.");
                    if(actor.tipo!="ADMIN" && Math.Abs(insumo.precio.Value-p.precio)>0.001)
                        throw new InvalidOperationException("El precio vigente cambió. Actualiza la partida.");
                    if(p.EsCorte && (p.Rendimiento<=0 || (decimal)p.TarifaAplicada!=tarifa))
                        throw new InvalidOperationException("La tarifa de corte cambió. Vuelve a seleccionar el corte.");
                    p.Calcular();
                }
                var cliente=db.Clientes.AsNoTracking().Single(c=>c.id_cliente==clienteId);
                var folio=ReservarFolio(db).ToString(CultureInfo.InvariantCulture);
                foreach(var grupo in partidas.GroupBy(p=>p.id_insumo).OrderBy(g=>g.Key))
                {
                    int cantidad=grupo.Sum(p=>p.cantidad);
                    int cambiado=db.Database.ExecuteSqlCommand(@"UPDATE dbo.Insumos SET stock=stock-@cantidad
WHERE id_insumo=@id AND estado=N'ACTIVO' AND stock IS NOT NULL AND stock>=@cantidad;",
                        new SqlParameter("@id",grupo.Key),new SqlParameter("@cantidad",cantidad));
                    if(cambiado!=1)throw new InvalidOperationException("Existencia física insuficiente o sin registrar para "+grupo.First().descripcion+".");
                    db.SalidasInventario.Add(new SalidasInventario{fecha=DateTime.Now,id_insumo=grupo.Key,cantidad=cantidad,
                        nota=folio,descripcion=Limitar(grupo.First().descripcion,100)});
                }
                var ahora=DateTime.Now;
                decimal total=partidas.Sum(p=>(decimal)p.total);
                int idVenta=db.Database.SqlQuery<int>(@"
IF COLUMNPROPERTY(OBJECT_ID(N'dbo.VentaDirecta'),N'id_venta_directa','IsIdentity')=1
 INSERT dbo.VentaDirecta(id_usuario,fecha,fecha_ingreso,notas,estado,total)
 OUTPUT INSERTED.id_venta_directa VALUES(@actor,@fecha,@momento,@nota,N'ACTIVO',@total);
ELSE
BEGIN
 DECLARE @id int=(SELECT ISNULL(MAX(id_venta_directa),0)+1 FROM dbo.VentaDirecta WITH(UPDLOCK,HOLDLOCK));
 INSERT dbo.VentaDirecta(id_venta_directa,id_usuario,fecha,fecha_ingreso,notas,estado,total)
 OUTPUT INSERTED.id_venta_directa VALUES(@id,@actor,@fecha,@momento,@nota,N'ACTIVO',@total);
END;",
                    new SqlParameter("@actor",actor.id_usuario),new SqlParameter("@fecha",ahora.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)),
                    new SqlParameter("@momento",ahora),new SqlParameter("@nota","Nota "+folio),new SqlParameter("@total",(double)total)).Single();
                var nota=new Notas{id_cliente=clienteId,total=(double)total,numero=folio,fecha=ahora.ToShortDateString(),estado="ACTIVO",
                    pagada="NO",solicita=Limitar(cliente.contacto,50)};
                CrearNota(db,nota);
                foreach(var p in partidas)
                {
                    db.Database.ExecuteSqlCommand(@"
IF COLUMNPROPERTY(OBJECT_ID(N'dbo.DetalleVentaDirecta'),N'id_detalle_venta_directa','IsIdentity')=1
 INSERT dbo.DetalleVentaDirecta(id_venta_directa,id_insumo,cantidad,precio,costo) VALUES(@v,@id,@q,@p,@t);
ELSE
BEGIN
 DECLARE @d int=(SELECT ISNULL(MAX(id_detalle_venta_directa),0)+1 FROM dbo.DetalleVentaDirecta WITH(UPDLOCK,HOLDLOCK));
 INSERT dbo.DetalleVentaDirecta(id_detalle_venta_directa,id_venta_directa,id_insumo,cantidad,precio,costo)
 VALUES(@d,@v,@id,@q,@p,@t);
END;",new SqlParameter("@v",idVenta),new SqlParameter("@id",p.id_insumo),new SqlParameter("@q",p.cantidad),
                        new SqlParameter("@p",p.precio),new SqlParameter("@t",p.total));
                    string desc=p.descripcion+(p.EsCorte?" · "+p.Corte+" · "+p.PiezasResultantes+" piezas":"");
                    db.DetalleNota.Add(new DetalleNota{id_nota=nota.id_nota,id_articulo=p.id_insumo,cantidad=p.cantidad,
                        descripcion=desc,importe=p.total-p.TarifaAplicada});
                    if(p.TarifaAplicada>0)
                        db.DetalleNota.Add(new DetalleNota{id_nota=nota.id_nota,cantidad=1,
                            descripcion="Servicio de corte · "+p.descripcion,importe=p.TarifaAplicada});
                }
                db.CorteDiario.Add(new ImpresosAlvarez.Entity.CorteDiario{numero=folio,cliente=Limitar(cliente.nombre,150),tipo="COTIZACION",
                    total=(double)total,subtotal=(double)total,fecha_pago=nota.fecha,total_pagado=0,total_abonado=0,
                    aplicado="NO",primer_pago="SI",id_nota=nota.id_nota,id_factura=0,referencia="",observaciones="VENTA DIRECTA"});
                GuardarCambios(db);
                db.Database.ExecuteSqlCommand("INSERT dbo.VentaNotaPruebas(id_venta,id_nota,operacion) VALUES(@v,@n,@op)",
                    new SqlParameter("@v",idVenta),new SqlParameter("@n",nota.id_nota),new SqlParameter("@op",operacion));
                tx.Commit();
                return folio;
            }
        }

        private static string Limitar(string valor,int max)
        {
            valor=valor??"";
            return valor.Length<=max?valor:valor.Substring(0,max);
        }

        private static void GuardarCambios(ImpresosBDEntities db)
        {
            try{db.SaveChanges();}
            catch(System.Data.Entity.Validation.DbEntityValidationException ex)
            {
                throw new InvalidOperationException(string.Join(" · ",ex.EntityValidationErrors.SelectMany(e=>
                    e.ValidationErrors.Select(v=>e.Entry.Entity.GetType().Name+"."+v.PropertyName+" "+v.ErrorMessage))),ex);
            }
        }

        internal static string Pdf(string folio)
        {
            using(var db=new ImpresosBDEntities())
            {
                var nota=db.Notas.AsNoTracking().Single(n=>n.numero==folio);
                if(!db.Database.SqlQuery<int>("SELECT COUNT(*) FROM dbo.VentaNotaPruebas WHERE id_nota=@id",
                    new SqlParameter("@id",nota.id_nota)).Any(c=>c==1))
                    throw new InvalidOperationException("Este folio no corresponde a una venta directa.");
                var cliente=db.Clientes.AsNoTracking().Single(c=>c.id_cliente==nota.id_cliente);
                var partidas=db.DetalleNota.AsNoTracking().Where(p=>p.id_nota==nota.id_nota).ToList();
                string ruta = PdfDeNota.Ruta(folio);
                if (PdfDeNota.SePuedeAbrir(ruta)) return ruta;
                var datos = PdfDeNota.DesdeCliente(cliente, nota.solicita);
                string temporal = PdfDeNota.RutaTemporal(ruta);
                using(var pdf=new PdfDocument(new PdfWriter(temporal)))
                using(var doc=new Document(pdf,PageSize.LETTER))
                {
                    doc.Add(new Paragraph("IMPRESOS ÁLVAREZ · NOTA DE VENTA DIRECTA").SetBold().SetFontSize(16));
                    string prefijo = EntornoAprobado.EsAislado ? "ENTORNO DE PRUEBAS · " : "";
                    doc.Add(new Paragraph(prefijo + "Folio " + folio + " · " + nota.fecha));
                    doc.Add(new Paragraph(datos.Nombre));
                    doc.Add(new Paragraph(datos.Direccion));
                    doc.Add(new Paragraph(datos.Ciudad));
                    var tabla=new Table(iText.Layout.Properties.UnitValue.CreatePercentArray(new[]{10f,68f,22f})).UseAllAvailableWidth();
                    tabla.AddHeaderCell("Cant."); tabla.AddHeaderCell("Concepto"); tabla.AddHeaderCell("Importe");
                    foreach(var p in partidas)
                    {
                        tabla.AddCell(p.cantidad?.ToString()??"");
                        tabla.AddCell(p.descripcion??"");
                        tabla.AddCell((p.importe??0).ToString("C2",FlujoDisenoPruebas.Cultura));
                    }
                    doc.Add(tabla);
                    doc.Add(new Paragraph("Total "+(nota.total??0).ToString("C2",FlujoDisenoPruebas.Cultura)).SetBold());
                }
                PdfDeNota.Publicar(temporal, ruta);
                return ruta;
            }
        }
    }
}