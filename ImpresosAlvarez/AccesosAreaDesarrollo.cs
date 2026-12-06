using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;

namespace ImpresosAlvarez
{
    internal static class AccesosAreaDesarrollo
    {
        internal static readonly string[] Areas = { "ADMIN", "RECEPCION", "DISENO", "IMPRESION", "TERMINADO", "MELE", "INVENTARIO" };

        internal static string OrigenAlias(bool produccion=false)=>EntornoAprobado.Desarrollo
            ? (produccion?"dbo.AccesoProduccionPruebas":"dbo.PersonaAreaPruebas")
            : "(SELECT id_usuario,nombre AS alias FROM dbo.Usuarios)";

        internal static bool PerfilNativo(string tipo,string area)
        {
            switch(area)
            {
                case "DISENO": return tipo=="DISEÑO";
                case "MELE": return tipo==ProduccionDesarrollo.Jefe;
                case "IMPRESION": return tipo=="IMPRESION"||tipo=="TALLER";
                case "TERMINADO": return tipo=="TERMINADO"||tipo=="TALLER";
                default: return Areas.Contains(area)&&tipo==area;
            }
        }

        internal static bool Habilitado()
        {
            if(!EntornoAprobado.Desarrollo)return false;
            using (var c = ProduccionDesarrollo.Conexion())
            using (var q = c.CreateCommand())
            {
                c.Open();
                q.CommandText = "SELECT CASE WHEN OBJECT_ID(N'dbo.ClaveAreaPruebas') IS NULL THEN 0 ELSE 1 END";
                return (int)q.ExecuteScalar() == 1;
            }
        }

        internal static string Huella(string secreto)
        {
            var sal = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(sal);
            using (var kdf = new Rfc2898DeriveBytes(secreto, sal, 180000, HashAlgorithmName.SHA256))
                return Convert.ToBase64String(sal) + "$" + Convert.ToBase64String(kdf.GetBytes(32));
        }

        private static bool Verificar(string secreto, string huella)
        {
            if (string.IsNullOrEmpty(secreto) || string.IsNullOrEmpty(huella)) return false;
            string[] partes = huella.Split('$');
            if (partes.Length != 2) return false;
            byte[] sal = Convert.FromBase64String(partes[0]), esperada = Convert.FromBase64String(partes[1]);
            using (var kdf = new Rfc2898DeriveBytes(secreto, sal, 180000, HashAlgorithmName.SHA256))
            {
                var actual = kdf.GetBytes(esperada.Length);
                int diferencia = 0;
                for (int i = 0; i < esperada.Length; i++) diferencia |= actual[i] ^ esperada[i];
                return diferencia == 0;
            }
        }

        internal static string AutorizarArea(string clave)
        {
            clave = (clave ?? "").Trim();
            if (clave.Length > 120 || clave.Length == 0) return null;
            int punto = clave.IndexOf('.');
            string area = (punto > 0 ? clave.Substring(0, punto) : clave.TrimEnd('0','1','2','3','4','5','6','7','8','9')).ToUpperInvariant();
            if (!Areas.Contains(area)) return null;
            using (var c = ProduccionDesarrollo.Conexion())
            using (var q = c.CreateCommand())
            {
                c.Open();
                q.Parameters.AddWithValue("@area", area);
                q.CommandText = "SELECT huella FROM dbo.ClaveAreaPruebas WHERE area=@area;";
                return Verificar(clave, q.ExecuteScalar() as string) ? area : null;
            }
        }

        internal sealed class Persona
        {
            public int Id {get;set;}
            public string Nombre {get;set;}
        }

        internal static List<Persona> Personal(string area)
        {
            if(!EntornoAprobado.Desarrollo)
            {
                using(var original=new ImpresosBDEntities())
                {
                    var usuarios=original.Usuarios.AsNoTracking().Where(u=>u.estado=="ACTIVO")
                        .Select(u=>new{u.id_usuario,u.nombre,u.tipo}).ToList();
                    var nombres = area == "DISENO" ? FlujoDisenoPruebas.Disenadores :
                        area == "IMPRESION" ? new[] { "Esmeralda", "Mele", "Héctor", "Miriam", "Alejandra" } :
                        area == "TERMINADO" ? new[] { "Esmeralda", "Mele", "Héctor", "Miriam", "Alejandra", "Esther", "Don Jorge", "Don Luis", "Brandon", "Antonio", "Jassiel" } :
                        area == "MELE" ? new[] { "Mele" } : null;
                    if (nombres != null)
                    {
                        var personal = new List<Persona>();
                        foreach (string alias in nombres)
                        {
                            string valor = EntornoAprobado.Ajuste("Entorno.Colaborador." + area + "." + alias);
                            var autorizados = usuarios.Where(u => PerfilNativo(u.tipo, area) &&
                                !string.IsNullOrWhiteSpace(u.nombre) && !string.Equals(u.nombre.Trim(), "DISEÑO", StringComparison.OrdinalIgnoreCase) &&
                                !string.Equals(u.nombre.Trim(), "impresion", StringComparison.OrdinalIgnoreCase)).ToList();
                            var candidatos = string.IsNullOrWhiteSpace(valor)
                                ? autorizados.Where(u => CoincideAlias(u.nombre, alias.StartsWith("Don ", StringComparison.Ordinal) ? alias.Substring(4) : alias)).Take(2).ToList()
                                : int.TryParse(valor, out int id) ? autorizados.Where(u => u.id_usuario == id).Take(2).ToList()
                                : autorizados.Take(0).ToList();
                            if (candidatos.Count == 1 && !personal.Any(p => p.Id == candidatos[0].id_usuario))
                                personal.Add(new Persona { Id = candidatos[0].id_usuario, Nombre = alias });
                        }
                        return personal;
                    }
                    return usuarios.Where(u=>PerfilNativo(u.tipo,area)&&!string.IsNullOrWhiteSpace(u.nombre))
                        .OrderBy(u=>u.nombre).Select(u=>new Persona{Id=u.id_usuario,Nombre=u.nombre}).ToList();
                }
            }
            using (var db = new ImpresosBDEntities())
                return db.Database.SqlQuery<Persona>(@"
SELECT p.id_usuario AS Id,p.alias AS Nombre FROM dbo.PersonaAreaPruebas p JOIN dbo.Usuarios u ON u.id_usuario=p.id_usuario
JOIN dbo.PermisoAreaPruebas a ON a.id_usuario=p.id_usuario WHERE a.area=@p0 AND a.habilitado=1 AND u.estado=N'ACTIVO'
ORDER BY p.alias;", area).ToList();
        }

        internal static List<Persona> Receptores()
        {
            using (var db = new ImpresosBDEntities())
            {
                var usuarios = db.Usuarios.AsNoTracking().Where(u => u.estado == "ACTIVO")
                    .Select(u => new { u.id_usuario, u.nombre, u.tipo }).ToList();
                var disponibles = new List<Persona>();
                foreach (string alias in new[] { "Aide", "Lidia", "Víctor Jr.", "Víctor" })
                {
                    string configurado = EntornoAprobado.Ajuste("Entorno.Colaborador.RECEPCION." +
                        (alias == "Víctor Jr." ? "VictorJr" : alias == "Víctor" ? "Victor" : alias));
                    var candidatos = usuarios.Where(u => (u.tipo == "RECEPCION" || Login.TipoDeSesion(u.tipo) == "ADMIN") &&
                        !string.IsNullOrWhiteSpace(u.nombre) &&
                        FlujoDisenoPruebas.Cultura.CompareInfo.Compare(u.nombre.Trim(), "recepcion",
                            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) != 0);
                    if (!string.IsNullOrWhiteSpace(configurado))
                        candidatos = int.TryParse(configurado, out int id) ? candidatos.Where(u => u.id_usuario == id) : candidatos.Take(0);
                    else if (alias == "Víctor Jr." || alias == "Víctor")
                        candidatos = candidatos.Where(u => CoincideAlias(u.nombre, "Víctor") &&
                            CoincideAlias(u.nombre, "Jr") == (alias == "Víctor Jr."));
                    else
                        candidatos = candidatos.Where(u => CoincideAlias(u.nombre, alias));
                    var coincidentes = candidatos.Take(2).ToList();
                    if (coincidentes.Count == 1 && disponibles.All(p => p.Id != coincidentes[0].id_usuario))
                        disponibles.Add(new Persona { Id = coincidentes[0].id_usuario, Nombre = alias });
                }
                return disponibles;
            }
        }

        private static bool CoincideAlias(string nombre, string alias)
        {
            var comparador = FlujoDisenoPruebas.Cultura.CompareInfo;
            return nombre.Split(new[] { ' ', '-', '.', ',' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(parte => comparador.Compare(parte, alias,
                    System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) == 0);
        }

        private static Usuarios CrearSesion(string area, Persona persona)
        {
            string tipo = area == "DISENO" ? "DISEÑO" : area == "MELE" ? ProduccionDesarrollo.Jefe : area;
            return new Usuarios { id_usuario=persona.Id,nombre=persona.Nombre,tipo=tipo,estado="ACTIVO",AreaAutenticada=area };
        }

        internal static bool Vigente(Usuarios actor)
        {
            if (actor == null) return false;
            if(!EntornoAprobado.Desarrollo)
            {
                using(var db=new ImpresosBDEntities())
                {
                    var tipoVigente = db.Usuarios.AsNoTracking()
                        .Where(u => u.id_usuario == actor.id_usuario && u.estado == "ACTIVO")
                        .Select(u => u.tipo).SingleOrDefault();
                    return tipoVigente != null && Login.TipoDeSesion(tipoVigente) == Login.TipoDeSesion(actor.tipo);
                }
            }
            if (actor.AreaAutenticada == null) return !Habilitado();
            return Personal(actor.AreaAutenticada).Any(p => p.Id == actor.id_usuario);
        }

        internal static Usuarios ElegirEnArea(Usuarios sesion, int id)
        {
            if(!EntornoAprobado.Desarrollo)
                return sesion?.id_usuario==id&&PerfilNativo(sesion.tipo,"IMPRESION")&&Vigente(sesion)?sesion:null;
            if (sesion?.AreaAutenticada != "IMPRESION" || !Vigente(sesion)) return null;
            var persona=Personal("IMPRESION").SingleOrDefault(p=>p.Id==id);
            return persona==null?null:CrearSesion("IMPRESION",persona);
        }

        internal static Usuarios Solicitar(Window padre, string area)
        {
            var personal = Personal(area);
            if (personal.Count == 1) return CrearSesion(area, personal[0]);
            if (personal.Count == 0) return null;

            var w = new Window { Owner=padre, Title="Seleccionar colaborador · "+area, Width=390,
                SizeToContent=SizeToContent.Height, WindowStartupLocation=WindowStartupLocation.CenterOwner };
            var panel = new StackPanel { Margin=new Thickness(15) };
            var persona = new ComboBox { Name="ColaboradorArea", ItemsSource=personal, DisplayMemberPath="Nombre" };
            var entrar = new Button { Name="ContinuarArea", Content="Continuar", IsDefault=true,
                IsEnabled=false, Margin=new Thickness(0,8,0,0) };
            panel.Children.Add(new TextBlock { Text="¿Quién realizará el trabajo?" });
            panel.Children.Add(persona);
            panel.Children.Add(entrar);
            w.Content=panel;
            Usuarios actor=null;
            persona.SelectionChanged+=(s,e)=>entrar.IsEnabled=persona.SelectedItem is Persona;
            entrar.Click+=(s,e)=>
            {
                if (!(persona.SelectedItem is Persona elegida)) return;
                actor=CrearSesion(area, elegida);
                w.DialogResult=true;
            };
            w.Loaded+=(s,e)=>persona.Focus();
            w.ShowDialog();
            return actor;
        }

        internal static void Guardar(Usuarios admin, int id, string alias, IList<string> areas)
        {
            if (!EntornoAprobado.Desarrollo || admin?.tipo!="ADMIN" || !Vigente(admin)) throw new InvalidOperationException("Se requiere Administración.");
            alias=(alias??"").Trim();
            if(alias.Length==0||alias.Length>80)throw new InvalidOperationException("Captura un nombre de hasta 80 caracteres.");
            if (areas.Any(a=>!Areas.Contains(a))) throw new InvalidOperationException("Perfil no reconocido.");
            if (id==admin.id_usuario && !areas.Contains("ADMIN")) throw new InvalidOperationException("Conserva tu propio acceso de administrador.");
            if (areas.Contains("MELE") && id!=14) throw new InvalidOperationException("La jefatura de Mele usa su único registro de usuario.");
            if (areas.Contains("DISENO") && (id==14 || alias.Length>20 || string.Equals(alias,ProduccionDesarrollo.Mele,StringComparison.OrdinalIgnoreCase) ||
                alias==FlujoDisenoPruebas.Encargado || alias==FlujoDisenoPruebas.Recepcion))
                throw new InvalidOperationException("Diseño requiere un nombre único de hasta 20 caracteres y su propio perfil.");
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if (areas.Contains("DISENO") && db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.PersonaAreaPruebas p JOIN dbo.PermisoAreaPruebas a ON a.id_usuario=p.id_usuario
WHERE p.id_usuario<>@p0 AND p.alias=@p1 AND a.area=N'DISENO';",id,alias).Single()>0)
                    throw new InvalidOperationException("Ese nombre ya identifica a un diseñador en el historial.");
                if (db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.PersonaAreaPruebas p JOIN dbo.PermisoAreaPruebas a ON a.id_usuario=p.id_usuario
WHERE p.id_usuario=@p0 AND a.area=N'DISENO' AND p.alias<>@p1;",id,alias).Single()>0)
                    throw new InvalidOperationException("Conserva el nombre de Diseño para que las órdenes y el historial sigan asociados al mismo responsable.");
                if(!db.Usuarios.Any(u=>u.id_usuario==id && u.estado=="ACTIVO"))throw new InvalidOperationException("El usuario debe estar activo en Usuarios.");
                if (db.Database.ExecuteSqlCommand("UPDATE dbo.PersonaAreaPruebas SET alias=@p1 WHERE id_usuario=@p0;",id,alias)==0)
                    db.Database.ExecuteSqlCommand("INSERT dbo.PersonaAreaPruebas(id_usuario,alias,huella) VALUES(@p0,@p1,@p2);",
                        id,alias,Huella(Guid.NewGuid().ToString("N")));
                db.Database.ExecuteSqlCommand("UPDATE dbo.PermisoAreaPruebas SET habilitado=0 WHERE id_usuario=@p0;",id);
                foreach(string area in areas)
                    db.Database.ExecuteSqlCommand(@"
UPDATE dbo.PermisoAreaPruebas SET habilitado=1 WHERE id_usuario=@p0 AND area=@p1;
IF @@ROWCOUNT=0 INSERT dbo.PermisoAreaPruebas(id_usuario,area,habilitado) VALUES(@p0,@p1,1);",id,area);
                tx.Commit();
            }
        }

        internal static void Administrar(Window padre, Usuarios admin)
        {
            if (!EntornoAprobado.Desarrollo || admin?.tipo!="ADMIN") return;
            var w=new Window{Owner=padre,Title="Colaboradores y accesos de área · ENTORNO DE PRUEBAS",Width=540,
                SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new StackPanel{Margin=new Thickness(15)};
            var usuario=new ComboBox{DisplayMemberPath="Nombre",SelectedValuePath="Id"};
            var alias=new TextBox{MaxLength=80};
            var aviso=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,4)};
            var opciones=Areas.Select(a=>new CheckBox{Content=a,Margin=new Thickness(0,2,0,2)}).ToList();
            using(var db=new ImpresosBDEntities())
                usuario.ItemsSource=db.Database.SqlQuery<Persona>(@"
SELECT u.id_usuario AS Id, CONVERT(nvarchar(12),u.id_usuario)+N' · '+COALESCE(p.alias,u.nombre) AS Nombre
FROM dbo.Usuarios u LEFT JOIN dbo.PersonaAreaPruebas p ON p.id_usuario=u.id_usuario WHERE u.estado=N'ACTIVO'
ORDER BY COALESCE(p.alias,u.nombre);").ToList();
            panel.Children.Add(new TextBlock{Text="Usuario existente · Crea usuarios nuevos en Administración → Usuarios."});
            panel.Children.Add(usuario);panel.Children.Add(new TextBlock{Text="Nombre mostrado"});panel.Children.Add(alias);
            foreach(var opcion in opciones)panel.Children.Add(opcion);
            panel.Children.Add(aviso);var guardar=new Button{Content="Guardar identidad y permisos"};panel.Children.Add(guardar);
            usuario.SelectionChanged+=(s,e)=>{
                if(!(usuario.SelectedValue is int id))return;
                using(var db=new ImpresosBDEntities())
                {
                    alias.Text=db.Database.SqlQuery<string>("SELECT alias FROM dbo.PersonaAreaPruebas WHERE id_usuario=@p0;",id).SingleOrDefault()??"";
                    var permisos=db.Database.SqlQuery<string>("SELECT area FROM dbo.PermisoAreaPruebas WHERE id_usuario=@p0 AND habilitado=1;",id).ToList();
                    foreach(var opcion in opciones)opcion.IsChecked=permisos.Contains((string)opcion.Content);
                }
            };
            guardar.Click+=(s,e)=>{
                try{
                    if(!(usuario.SelectedValue is int id))throw new InvalidOperationException("Selecciona un usuario.");
                    Guardar(admin,id,alias.Text,opciones.Where(o=>o.IsChecked==true).Select(o=>(string)o.Content).ToList());
                    aviso.Text="Colaborador y permisos guardados.";
                }catch(Exception ex){aviso.Text=ex.GetBaseException().Message;}
            };
            w.Content=panel;w.ShowDialog();
        }
    }
}
namespace ImpresosAlvarez.Entity
{
    public partial class Usuarios
    {
        internal string AreaAutenticada { get; set; }
    }
}