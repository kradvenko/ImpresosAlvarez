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
        internal static readonly string[] Areas = { "RECEPCION", "DISENO", "IMPRESION", "TERMINADO", "INVENTARIO", "CONTABILIDAD", "MELE", "ADMIN", "ADMINJR" };
        private static readonly string[] Etiquetas = { "Recepción", "Diseño y Plotter", "Impresión y Mili", "Terminado", "Inventario", "Contabilidad", "Jefatura de Producción", "Administración · Sr. Víctor", "Administración · Víctor Jr." };

        internal const string Reparto = "REPARTO";
        internal static IEnumerable<string> AreasPersonal => Areas.Concat(new[] { Reparto });
        internal static string Etiqueta(string area) => area == Reparto ? "Reparto" : Etiquetas[Array.IndexOf(Areas,area)];
        internal static string OrigenAlias(bool produccion = false) =>
            "(SELECT id_usuario,nombre COLLATE DATABASE_DEFAULT AS alias FROM dbo.ColaboradorOperativo)";

        internal static bool Administrador(string area) => area=="ADMIN" || area=="ADMINJR";
        internal static string Tipo(string area) => area=="ADMINJR"?"ADMIN":area=="DISENO"?"DISEÑO":area=="MELE"?ProduccionDesarrollo.Jefe:area;
        internal static bool PerfilNativo(string tipo,string area) =>
            (area!="ADMINJR" && Login.TipoDeSesion(tipo)==Tipo(area)) || (tipo=="TALLER" && (area=="IMPRESION" || area=="TERMINADO"));

        internal static string Huella(string secreto)
        {
            var sal = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(sal);
            using (var kdf = new Rfc2898DeriveBytes(secreto, sal, 180000, HashAlgorithmName.SHA256))
                return Convert.ToBase64String(sal) + "$" + Convert.ToBase64String(kdf.GetBytes(32));
        }

        internal static bool Verificar(string secreto,string huella)
        {
            if(string.IsNullOrEmpty(secreto)||secreto.Length>120||string.IsNullOrEmpty(huella))return false;
            string[] partes=huella.Split('$');
            if(partes.Length!=2)return false;
            byte[] sal=Convert.FromBase64String(partes[0]),esperada=Convert.FromBase64String(partes[1]);
            if(sal.Length!=16 || esperada.Length!=32)return false;
            using(var kdf=new Rfc2898DeriveBytes(secreto,sal,180000,HashAlgorithmName.SHA256))
            {
                var actual=kdf.GetBytes(esperada.Length);
                int diferencia=0;
                for(int i=0;i<esperada.Length;i++)diferencia|=actual[i]^esperada[i];
                return diferencia==0;
            }
        }

        internal static Guid? AutorizarArea(string area,string clave)
        {
            if(!Areas.Contains(area))return null;
            using(var c=EntornoAprobado.Conexion())
            using(var q=new SqlCommand("SELECT huella,revision FROM dbo.AccesoDepartamento WHERE area=@area AND huella IS NOT NULL;",c))
            {
                q.Parameters.Add("@area",SqlDbType.NVarChar,12).Value=area;
                c.Open();
                using(var r=q.ExecuteReader())
                    return r.Read() && Verificar(clave,r.GetString(0)) ? (Guid?)r.GetGuid(1) : null;
            }
        }

        internal sealed class Persona
        {
            public int Id {get;set;}
            public string Nombre {get;set;}
        }

        internal static List<Persona> Personal(string area, string segundaArea = null)
        {
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<Persona>(@"
SELECT DISTINCT p.id_usuario AS Id,p.nombre AS Nombre FROM dbo.ColaboradorOperativo p JOIN dbo.Usuarios u ON u.id_usuario=p.id_usuario
JOIN dbo.ColaboradorDepartamento d ON d.id_usuario=p.id_usuario WHERE (d.area=@p0 OR d.area=@p1) AND u.estado=N'ACTIVO'
ORDER BY p.nombre;",area,segundaArea ?? area).ToList();
        }

        internal static List<Persona> Receptores() => Personal("RECEPCION");
        internal static List<Persona> PersonasQueEntregan()
        {
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<Persona>(@"
SELECT p.id_usuario Id,p.nombre Nombre FROM dbo.ColaboradorOperativo p
JOIN dbo.Usuarios u ON u.id_usuario=p.id_usuario
WHERE p.habilitado_reparto=1 AND u.estado=N'ACTIVO' ORDER BY p.nombre;").ToList();
        }

        // Comprueba la autorización dentro de la transacción que registra la entrega.
        internal static void ExigirReparto(ImpresosBDEntities db,int id)
        {
            if(db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.ColaboradorOperativo p WITH(HOLDLOCK)
JOIN dbo.Usuarios u WITH(HOLDLOCK) ON u.id_usuario=p.id_usuario
WHERE p.id_usuario=@p0 AND p.habilitado_reparto=1 AND u.estado=N'ACTIVO';",id).Single()!=1)
                throw new InvalidOperationException("El colaborador ya no está autorizado para entregar.");
        }

        internal static Usuarios CrearSesion(string area,Persona persona,Guid revision) =>
            new Usuarios {id_usuario=persona.Id,nombre=persona.Nombre,tipo=Tipo(area),estado="ACTIVO",
                AreaAutenticada=area,RevisionAcceso=revision};

        private static string NombreSesionCompartida(string area) =>
            area=="IMPRESION" ? "Sesión de Impresión y Mili" :
            area=="TERMINADO" ? "Sesión de Terminado" : null;

        internal static bool EsSesionCompartida(Usuarios actor) => actor?.RevisionAcceso.HasValue==true &&
            NombreSesionCompartida(actor.AreaAutenticada) is string nombre && actor.nombre==nombre;

        internal static bool Vigente(Usuarios actor)
        {
            if(actor==null)return false;
            using(var db=new ImpresosBDEntities())
            {
                if(actor.RevisionAcceso.HasValue)
                {
                    if(actor.tipo!=Tipo(actor.AreaAutenticada))return false;
                    if(EsSesionCompartida(actor))
                        return db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.AccesoDepartamento a CROSS JOIN dbo.Usuarios u
WHERE a.area=@p0 AND a.revision=@p1 AND a.huella IS NOT NULL
AND u.id_usuario=@p2 AND u.nombre=@p3 AND u.tipo=N'SESION AREA' AND u.estado=N'INACTIVO';",
                            actor.AreaAutenticada,actor.RevisionAcceso.Value,actor.id_usuario,actor.nombre).Single()==1;
                    return db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.AccesoDepartamento a
JOIN dbo.ColaboradorDepartamento d ON d.area=a.area JOIN dbo.Usuarios u ON u.id_usuario=d.id_usuario
WHERE a.area=@p0 AND a.revision=@p1 AND a.huella IS NOT NULL AND u.id_usuario=@p2 AND u.estado=N'ACTIVO';",
                        actor.AreaAutenticada,actor.RevisionAcceso.Value,actor.id_usuario).Single()==1;
                }
                var tipo=db.Usuarios.AsNoTracking().Where(u=>u.id_usuario==actor.id_usuario && u.estado=="ACTIVO")
                    .Select(u=>u.tipo).SingleOrDefault();
                if(tipo==null || Login.TipoDeSesion(tipo)!=Login.TipoDeSesion(actor.tipo))return false;
                var roles=db.Database.SqlQuery<string>(
                    "SELECT area FROM dbo.AccesoDepartamento WHERE huella IS NOT NULL;").ToList();
                return !roles.Any(a=>PerfilNativo(tipo,a));
            }
        }

        internal static Usuarios Solicitar(Window padre,string area,Guid revision)
        {
            if(NombreSesionCompartida(area) is string nombre)
            {
                using(var db=new ImpresosBDEntities())
                {
                    var id=db.Usuarios.AsNoTracking().Where(u=>u.nombre==nombre && u.tipo=="SESION AREA" &&
                        u.estado=="INACTIVO").Select(u=>(int?)u.id_usuario).SingleOrDefault();
                    if(!id.HasValue)
                        throw new InvalidOperationException("Aplica la actualización 130 para habilitar esta sesión de departamento.");
                    return CrearSesion(area,new Persona{Id=id.Value,Nombre=nombre},revision);
                }
            }
            var personal=Personal(area);
            if(personal.Count==0 || (Administrador(area) && personal.Count!=1))return null;
            if(personal.Count==1)return CrearSesion(area,personal[0],revision);
            var w=new Window { Owner=padre,Title="Seleccionar colaborador · "+Etiqueta(area),Width=390,
                SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner };
            var panel=new StackPanel { Margin=new Thickness(15) };
            var persona=new ComboBox { ItemsSource=personal,DisplayMemberPath="Nombre" };
            var entrar=new Button { Content="Continuar",IsDefault=true,IsEnabled=false,Margin=new Thickness(0,8,0,0) };
            panel.Children.Add(new TextBlock { Text="¿Quién realizará el trabajo?" });
            panel.Children.Add(persona);
            panel.Children.Add(entrar);
            persona.SelectionChanged+=(s,e)=>entrar.IsEnabled=persona.SelectedItem is Persona;
            entrar.Click+=(s,e)=>w.DialogResult=true;
            w.Content=panel;
            return w.ShowDialog()==true && persona.SelectedItem is Persona elegida ? CrearSesion(area,elegida,revision) : null;
        }
    }
}
namespace ImpresosAlvarez.Entity
{
    public partial class Usuarios
    {
        internal string AreaAutenticada {get;set;}
        internal Guid? RevisionAcceso {get;set;}
    }
}
