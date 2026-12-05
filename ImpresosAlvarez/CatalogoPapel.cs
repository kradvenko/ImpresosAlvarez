using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ImpresosAlvarez
{
    internal static class CatalogoPapel
    {
        internal sealed class Referencia
        {
            internal string Clave,Grupo,Descripcion,Disponibilidad,Medida,Unidad,Original,Observacion,Cortes,Revision;
            internal int Fila;
            internal int? Gramaje;
            internal decimal? Precio,Pareja;
            internal int? Id;
        }

        internal static List<Referencia> Leer(string ruta)
        {
            return (Path.GetExtension(ruta).Equals(".xlsx",StringComparison.OrdinalIgnoreCase)?LeerHojaPapel.Leer(ruta):File.ReadLines(ruta,Encoding.UTF8)).Where(l=>!string.IsNullOrWhiteSpace(l)).Select(l=>
            {
                var f=l.Split('\t');
                if(f.Length!=13)throw new InvalidDataException("El catálogo de Papel no tiene las columnas esperadas.");
                var papel=new Referencia
                {
                    Fila=int.Parse(f[0]),Grupo=f[1],Descripcion=f[2],Disponibilidad=f[3],Precio=Numero(f[4]),
                    Medida=f[5],Gramaje=int.TryParse(f[6],out int g)?(int?)g:null,Unidad=f[7],
                    Original=f[8],Observacion=f[9],Cortes=f[10],Pareja=Numero(f[11]),Revision=f[12]
                };
                papel.Clave=Normaliza(papel.Grupo)+"|"+Normaliza(papel.Descripcion);
                if(papel.Clave.Length>250 || !new[]{"SI","A VECES","SOBRE PEDIDO"}.Contains(papel.Disponibilidad) ||
                    papel.Precio<0 || papel.Pareja<0)throw new InvalidDataException("Datos inválidos en fila "+papel.Fila);
                return papel;
            }).ToList();
        }

        internal static List<string> Importar(string archivo,bool aplicar) => ImportarArchivo(archivo,aplicar,false);

        internal static List<string> ImportarArchivo(string archivo,bool aplicar,bool actualizarPrecios)
        {
            var lista=Leer(archivo);
            var reporte=new List<string>();
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                var existentes=db.Insumos.ToList();
                var categorias=db.Categorias.AsNoTracking().ToList();
                var equivalencias = new Dictionary<string,int>{
                    { Normaliza("OPALINA")+"|"+Normaliza("PAPEL 57X87 120gr"),113 },
                    { Normaliza("OPALINA")+"|"+Normaliza("CARTULINA 57X87 220gr"),112 },
                    { Normaliza("OPALINA")+"|"+Normaliza("CARTULINA 70X95 220gr"),114 },
                    { Normaliza("OPALINA")+"|"+Normaliza("CARTULINA BEIGE 57X72 220gr"),116 },
                    { Normaliza("COUCHE")+"|"+Normaliza("130gr 61x90"),86 },
                    { Normaliza("COUCHE")+"|"+Normaliza("130gr 70x95"),93 },
                    { Normaliza("COUCHE")+"|"+Normaliza("150gr 61x90"),87 },
                    { Normaliza("COUCHE")+"|"+Normaliza("200gr 61x90"),88 },
                    { Normaliza("COUCHE")+"|"+Normaliza("300gr 61X90"),90 },
                    { Normaliza("COUCHE")+"|"+Normaliza("300gr 70x95"),96 },
                    { Normaliza("MINAGRIS")+"|"+Normaliza("57X87"),138 },
                    { Normaliza("MINAGRIS")+"|"+Normaliza("70X95"),137 },
                    { Normaliza("BOND")+"|"+Normaliza("75gr 57X87"),58 },
                    { Normaliza("BOND")+"|"+Normaliza("90gr 61X90"),70 },
                    { Normaliza("BOND")+"|"+Normaliza("90gr 70X95"),75 },
                    { Normaliza("BOND")+"|"+Normaliza("120gr 57X87"),60 },
                    { Normaliza("BOND")+"|"+Normaliza("120gr 70X95"),76 },
                    { Normaliza("CARTULINA BRISTOL")+"|"+Normaliza("180gr / 58KG 50X65CM"),117 },
                    { Normaliza("CARTULINA BRISTOL")+"|"+Normaliza("200gr / 65KG 50X65CM"),118 },
                    { Normaliza("CARTULINA BRISTOL")+"|"+Normaliza("200gr / 82KG 57X72CM"),119 },
                    { Normaliza("SULFATADA")+"|"+Normaliza("12 PUNTOS 71X104"),99 },
                };
                foreach(var p in lista)
                {
                    var enlazado=db.Database.SqlQuery<int>("SELECT id_insumo FROM dbo.CatalogoPapelPruebas WHERE clave=@clave",
                        new SqlParameter("@clave",p.Clave)).SingleOrDefault();
                    string grupo=Normaliza(p.Grupo);
                    string cat=grupo.StartsWith("ROLL UP")||grupo.StartsWith("BANNER")||grupo.StartsWith("BANDERAS")?"VARIOS":grupo;
                    if(grupo=="ADHERIBLE")cat="AUTOADHERIBLE";
                    if(grupo=="BOND")cat=p.Medida=="57X87"?"BOND BLANCO 57X87":p.Medida=="61X90"?"BLANCO 61X90":"BOND 70X95";
                    var categoria=categorias.SingleOrDefault(c=>Normaliza(c.nombre)==cat);
                    if(categoria==null) { reporte.Add(p.Fila+" · Categoría por revisar · "+p.Grupo);continue; }
                    var token=Normaliza(p.Descripcion);
                    string marca=grupo.StartsWith("BANDERAS")?"BANDERA":grupo.StartsWith("BANNER")?"BANNER":grupo.StartsWith("ROLL UP")?"ROLL UP":grupo;
                    if ((grupo=="PAPEL EDUCACION" && p.Medida=="70X95") || (grupo=="ADHERIBLE" && token=="FASSON PRESUAJADO 51X66"))
                    {
                        reporte.Add(p.Fila+" · Revisar unidad o presentación con un insumo existente · "+p.Descripcion);
                        continue;
                    }
                    if (equivalencias.TryGetValue(p.Clave,out int asociado)) p.Id=asociado;
                    var candidatos=existentes.Where(x=>x.id_categoria==categoria.id_categoria &&
                        (Coincide(Normaliza(x.descripcion),token,marca)||Coincide(Normaliza(x.descripcion),token,cat))).ToList();
                    if(p.Id.HasValue) candidatos=existentes.Where(x=>x.id_insumo==p.Id.Value).ToList();
                    if(enlazado==0 && candidatos.Count>1)
                    {
                        reporte.Add(p.Fila+" · Duplicado posible "+string.Join(",",candidatos.Select(c=>c.id_insumo))+" · "+p.Descripcion);
                        continue;
                    }
                    var existente=enlazado==0?candidatos.SingleOrDefault():existentes.Single(x=>x.id_insumo==enlazado);
                    if(!actualizarPrecios && existente!=null && existente.precio.GetValueOrDefault()>0 && p.Precio.HasValue &&
                        Math.Abs((decimal)existente.precio.Value-p.Precio.Value)>0.005m)
                        p.Revision=string.IsNullOrEmpty(p.Revision)?"Precio de Inventario diferente del Excel":p.Revision+"; precio existente distinto";
                    reporte.Add(p.Fila+" · "+(existente==null?"Nueva referencia":"Vinculada a "+existente.id_insumo)+" · "+p.Grupo+" · "+p.Descripcion+
                        (string.IsNullOrEmpty(p.Revision)?"":" · "+p.Revision));
                    if(!aplicar)continue;
                    if(existente==null)
                    {
                        var descripcion = grupo.StartsWith("BANDERAS") ? "BANDERA · "+p.Descripcion :
                            grupo=="BOND"?"BOND "+p.Descripcion : p.Descripcion;
                        existente=new Insumos{ id_categoria=categoria.id_categoria, descripcion=descripcion,stock=null,
                            estado="ACTIVO",precio=string.IsNullOrEmpty(p.Revision)?(double?)p.Precio:null };
                        db.Insumos.Add(existente);
                        db.SaveChanges();
                        existentes.Add(existente);
                    }
                    else if((actualizarPrecios||existente.precio.GetValueOrDefault()<=0) && p.Precio.HasValue && string.IsNullOrEmpty(p.Revision))
                    {
                        existente.precio=(double)p.Precio.Value;
                        db.SaveChanges();
                    }
                    db.Database.ExecuteSqlCommand(@"
UPDATE dbo.CatalogoPapelPruebas SET disponibilidad=@disp,medidas=@med,gramaje=@g,cortes_original=@raw,observacion=@nota,cortes=@cortes,
 precio_origen=@precio,precio_pareja=@pareja,revision=@revision WHERE clave=@clave;
IF @@ROWCOUNT=0 INSERT dbo.CatalogoPapelPruebas(clave,id_insumo,fila,grupo,disponibilidad,unidad,medidas,gramaje,cortes_original,
 observacion,cortes,precio_origen,precio_pareja,revision)
 VALUES(@clave,@id,@fila,@grupo,@disp,@uni,@med,@g,@raw,@nota,@cortes,@precio,@pareja,@revision);",
                        P("@clave",p.Clave),P("@id",existente.id_insumo),P("@fila",p.Fila),P("@grupo",p.Grupo),P("@disp",p.Disponibilidad),
                        P("@uni",p.Unidad),P("@med",p.Medida),P("@g",p.Gramaje),P("@raw",p.Original),P("@nota",p.Observacion),
                        P("@cortes",p.Cortes),P("@precio",p.Precio),P("@pareja",p.Pareja),P("@revision",p.Revision));
                }
                if(aplicar)tx.Commit();
            }
            return reporte;
        }

        internal static List<Informacion> Consultar()
        {
            using(var db=new ImpresosBDEntities())return db.Database.SqlQuery<Informacion>(@"
SELECT id_insumo AS Id,grupo AS Grupo,disponibilidad AS Disponibilidad,unidad AS Unidad,medidas AS Medidas,gramaje AS Gramaje,
 cortes AS Cortes,observacion AS Observacion,cortes_original AS Origen,precio_origen AS PrecioFuente,precio_pareja AS PrecioPareja,revision AS Revision
FROM dbo.CatalogoPapelPruebas").ToList();
        }

        internal static void Enriquecer(IEnumerable<Insumos> lista)
        {
            var datos=Consultar().ToDictionary(d=>d.Id);
            foreach(var insumo in lista) if(datos.TryGetValue(insumo.id_insumo,out var papel))insumo.Papel=papel;
        }
        internal static decimal Tarifa()
        {
            using(var db=new ImpresosBDEntities())return db.Database.SqlQuery<decimal>("SELECT tarifa_corte FROM dbo.ConfigInventarioPruebas WHERE id=1").Single();
        }

        internal static void Tarifa(decimal precio)
        {
            if(precio<0 || precio>100000)throw new InvalidOperationException("Indica una tarifa válida.");
            using(var db=new ImpresosBDEntities())db.Database.ExecuteSqlCommand("UPDATE dbo.ConfigInventarioPruebas SET tarifa_corte=@precio WHERE id=1",P("@precio",precio));
        }

        private static bool Coincide(string existente,string producto,string grupo)
        {
            string x=existente.Replace(" ",""); string y=producto.Replace(" ",""); string g=grupo.Replace(" ","");
            return x==y || (g!="" && (x==g+y||x==y+g));
        }
        private static string Normaliza(string s) => Regex.Replace(string.Concat((s??"").ToUpperInvariant().Normalize(NormalizationForm.FormD)
            .Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)),@"[^A-Z0-9.]+"," ").Trim();
        private static decimal? Numero(string s)=>decimal.TryParse(s,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal n)?(decimal?)n:null;
        private static SqlParameter P(string nombre,object valor)=>new SqlParameter(nombre,valor??DBNull.Value);

        public sealed class Informacion
        {
            public int Id {get;set;}
            public string Grupo {get;set;} public string Disponibilidad {get;set;} public string Unidad {get;set;}
            public string Medidas {get;set;} public int? Gramaje {get;set;} public string Cortes {get;set;}
            public string Observacion {get;set;} public string Origen {get;set;} public string Revision {get;set;}
            public decimal? PrecioFuente {get;set;} public decimal? PrecioPareja {get;set;}
        }
    }
}

namespace ImpresosAlvarez.Entity
{
    public partial class Insumos
    {
        internal CatalogoPapel.Informacion Papel { get; set; }
        internal MaterialesDesarrollo.Existencia ControlStock {get;set;}
        public string EstadoStock => ControlStock?.Estado;
        public decimal? CostoAdquisicion => ControlStock?.Costo;
        public decimal? StockMinimo => ControlStock?.Minimo;
        public decimal? StockObjetivo => ControlStock?.Objetivo;
        public string Disponibilidad => Papel?.Disponibilidad;
        public string MedidasCatalogo => Papel?.Medidas;
        public int? GramajeCatalogo => Papel?.Gramaje;
        public string UnidadCatalogo => Papel?.Unidad;
        public string RevisionCatalogo => Papel?.Revision;
    }
}