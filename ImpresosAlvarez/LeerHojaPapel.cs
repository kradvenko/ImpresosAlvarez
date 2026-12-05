using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace ImpresosAlvarez
{
    internal static class LeerHojaPapel
    {
        internal static IEnumerable<string> Leer(string archivo)
        {
            var ruta=Path.GetFullPath(archivo);
            var tipo=new DriveInfo(Path.GetPathRoot(ruta)).DriveType;
            if(tipo!=DriveType.Fixed&&tipo!=DriveType.Removable)throw new IOException("Selecciona un Excel local.");
            using(var flujo=File.Open(ruta,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var zip=new ZipArchive(flujo,ZipArchiveMode.Read))
            {
                var libro=Documento(zip,"xl/workbook.xml");
                var hoja=libro.Descendants().SingleOrDefault(e=>e.Name.LocalName=="sheet"&&(string)e.Attribute("name")=="Papel");
                if(hoja==null)throw new InvalidDataException("El archivo debe contener la hoja Papel.");
                string id=hoja.Attributes().Single(a=>a.Name.LocalName=="id").Value;
                var relaciones=Documento(zip,"xl/_rels/workbook.xml.rels");
                var rel=relaciones.Descendants().SingleOrDefault(e=>(string)e.Attribute("Id")==id);
                string target=(string)rel?.Attribute("Target")??"";
                if(target.StartsWith("/")) target=target.TrimStart('/'); else target="xl/"+target;
                if(!target.StartsWith("xl/worksheets/",StringComparison.Ordinal)||target.Contains(".."))
                    throw new InvalidDataException("La hoja Papel no está almacenada localmente en el Excel.");
                var celdas=zip.GetEntry("xl/sharedStrings.xml")==null?new List<string>():
                    Documento(zip,"xl/sharedStrings.xml").Descendants().Where(e=>e.Name.LocalName=="si")
                    .Select(e=>string.Concat(e.Descendants().Where(x=>x.Name.LocalName=="t").Select(x=>x.Value))).ToList();
                string categoria="",notaGrupo="";
                bool encabezado=false;
                foreach(var fila in Documento(zip,target).Descendants().Where(e=>e.Name.LocalName=="row"))
                {
                    int indice=int.Parse((string)fila.Attribute("r"),CultureInfo.InvariantCulture);
                    var cols=new string[5];
                    foreach(var celda in fila.Elements().Where(x=>x.Name.LocalName=="c"))
                    {
                        var letra=Regex.Match((string)celda.Attribute("r")??"", "^[A-E](?=[0-9])").Value;
                        if(letra=="")continue;
                        string valor=celda.Elements().FirstOrDefault(e=>e.Name.LocalName=="v")?.Value??"";
                        string tip=(string)celda.Attribute("t");
                        if(tip=="s"&&int.TryParse(valor,out int k)&&k>=0&&k<celdas.Count)valor=celdas[k];
                        if(tip=="inlineStr")valor=string.Concat(celda.Descendants().Where(e=>e.Name.LocalName=="t").Select(e=>e.Value));
                        cols[letra[0]-'A']=Regex.Replace(valor.Trim(),@"\s+"," ");
                    }
                    string a=cols[0]??"", b=cols[1]??"", c=cols[2]??"", d=cols[3]??"", observacion=cols[4]??"";
                    if(!encabezado){encabezado=a.ToUpperInvariant().StartsWith("DESCRIPCI",StringComparison.Ordinal)&&
                        b.Equals("Existencia",StringComparison.OrdinalIgnoreCase)&&c.Equals("PRECIO",StringComparison.OrdinalIgnoreCase);continue;}
                    if(a=="")continue;
                    if(b=="" && (c==""||c=="1PIEZA")){categoria=a;notaGrupo=observacion;continue;}
                    string disp=b.ToUpperInvariant();
                    if(disp=="SI TENEMOS")disp="SI"; else if(disp=="(SOLO SI PIDEN)")disp="SOBRE PEDIDO";
                    if(disp!="SI"&&disp!="A VECES"&&disp!="SOBRE PEDIDO")throw new InvalidDataException("Fila "+indice+": disponibilidad inválida.");
                    decimal? precio=decimal.TryParse(c,NumberStyles.Number,CultureInfo.InvariantCulture,out decimal p)?(decimal?)p:null;
                    string medida=Regex.Match(a,@"\b\d+(?:[.,]\d+)?\s*[X×]\s*\d+(?:[.,]\d+)?\b",RegexOptions.IgnoreCase).Value.ToUpperInvariant();
                    string gramaje=Regex.Match(a,@"\b(\d{2,3})\s*gr?\b",RegexOptions.IgnoreCase).Groups[1].Value;
                    var grupo=categoria.ToUpperInvariant();
                    bool bandera=grupo.StartsWith("BANDERAS");
                    string unidad=grupo=="SOBRES"?"CAJA":bandera||grupo.StartsWith("ROLL UP")||grupo.StartsWith("BANNER")?"PIEZA":"PLIEGO";
                    if(grupo=="PAPEL SEGURIDAD" && observacion.IndexOf("SOLO VIENE EN TABLOIDE",StringComparison.OrdinalIgnoreCase)>=0)
                        unidad="TABLOIDE";
                    var opciones=new Dictionary<string,string>();
                    if(unidad=="PLIEGO")
                    foreach(Match m in Regex.Matches((d+" "+observacion).ToUpperInvariant(),
                      @"\b(\d+)\s*(?:DE\s+)?(CARTAS?|OFICIOS?|TABLO(?:IDES?|IES)|\d+(?:[.,]\d+)?\s*[X×]\s*\d+(?:[.,]\d+)?(?:\s*CM|"")?)"))
                    {
                        string nom=Regex.Replace(m.Groups[2].Value,@"\s+","");
                        if(nom.StartsWith("CARTA"))nom="CARTA";else if(nom.StartsWith("OFICIO"))nom="OFICIO";else if(nom.StartsWith("TABLO"))nom="TABLOIDE";
                        opciones[nom]=m.Groups[1].Value;
                    }
                    string pareja=bandera?Regex.Match(d,@"^(\d+(?:\.\d+)?)\s+x las (2|dos)",RegexOptions.IgnoreCase).Groups[1].Value:"";
                    string revision=!precio.HasValue?"Precio faltante":"";
                    if(Regex.IsMatch(d,@"\$\s*\d") || (bandera&&Regex.IsMatch(observacion,@"\d")&&pareja!=""&&a.StartsWith("SOLO BANDERA")))
                        revision="Precios contradictorios en la hoja";
                    if(notaGrupo!="")observacion=string.Join(" · ",new[]{observacion,notaGrupo}.Where(n=>n!=""));
                    yield return string.Join("\t",new[]{indice.ToString(),categoria,a,disp,precio?.ToString(CultureInfo.InvariantCulture)??"",
                        medida,gramaje,unidad,d,observacion,string.Join(";",opciones.Select(o=>o.Key+"="+o.Value)),pareja,revision});
                }
                if(!encabezado)throw new InvalidDataException("Papel requiere las columnas Descripción, Existencia y Precio.");
            }
        }

        private static XDocument Documento(ZipArchive archivo,string ruta)
        {
            var entrada=archivo.GetEntry(ruta);
            if(entrada==null||entrada.Length>30L*1024*1024)throw new InvalidDataException("No se pudo leer "+ruta+".");
            using(var s=entrada.Open())
            using(var r=XmlReader.Create(s,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))
                return XDocument.Load(r);
        }
    }
}