using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;

namespace ImpresosAlvarez
{
    internal static class CatalogoPersonal
    {
        internal sealed class Ficha
        {
            public int Id { get; set; }
            public string Nombre { get; set; }
            public bool Activo { get; set; }
            public bool HabilitadoReparto { get; set; }
            public string Areas { get; set; }
            public string Estado => Activo ? "Activo" : "Inactivo";
            public string AreasVisibles => string.Join(", ",(Areas??"").Split(new[]{", "},StringSplitOptions.RemoveEmptyEntries)
                .Select(AccesosAreaDesarrollo.Etiqueta));
        }

        private static void ExigirAdmin(Usuarios actor)
        {
            if (actor?.tipo != "ADMIN" || !AccesosAreaDesarrollo.Vigente(actor))
                throw new InvalidOperationException("Se requiere una sesión vigente de Administración.");
        }

        internal static List<Ficha> Fichas(Usuarios actor)
        {
            ExigirAdmin(actor);
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<Ficha>(@"
SELECT p.id_usuario Id,p.nombre Nombre,CONVERT(bit,CASE WHEN u.estado=N'ACTIVO' THEN 1 ELSE 0 END) Activo,
 p.habilitado_reparto HabilitadoReparto,
 STUFF((SELECT N', '+d.area FROM dbo.ColaboradorDepartamento d WHERE d.id_usuario=p.id_usuario
 ORDER BY d.area FOR XML PATH(''),TYPE).value('.','nvarchar(max)'),1,2,N'') Areas
FROM dbo.ColaboradorOperativo p JOIN dbo.Usuarios u ON u.id_usuario=p.id_usuario ORDER BY p.nombre;").ToList();
        }

        internal static string[] Membresias(Usuarios actor,int id)
        {
            ExigirAdmin(actor);
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<string>(
                    "SELECT area FROM dbo.ColaboradorDepartamento WHERE id_usuario=@p0;",id).ToArray();
        }

        internal static int TrabajosActivos(Usuarios actor,int id)
        {
            ExigirAdmin(actor);
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM
 (SELECT p.id_orden FROM dbo.TrabajoProduccionPruebas p JOIN dbo.Ordenes o ON o.id_orden=p.id_orden AND o.estado=p.area
   WHERE p.id_responsable=@p0 AND p.fin_utc IS NULL
  UNION SELECT f.id_orden FROM dbo.FlujoDisenoPruebas f JOIN dbo.Ordenes o ON o.id_orden=f.id_orden AND o.estado=N'DISEÑO'
   WHERE f.id_responsable_operativo=@p0 AND f.terminada_utc IS NULL
  UNION SELECT t.id_orden FROM dbo.ActividadTerminadoPruebas t JOIN dbo.Ordenes o ON o.id_orden=t.id_orden AND o.estado=N'TERMINADO'
   WHERE t.id_colaborador=@p0 AND t.fin_utc IS NULL) activos;",id).Single();
        }

        internal static int Guardar(Usuarios actor,int? id,string nombre,bool activo,IEnumerable<string> areas,bool habilitadoReparto)
        {
            ExigirAdmin(actor);
            nombre=string.Join(" ",(nombre??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries));
            var membresias=areas.Distinct().ToArray();
            if(nombre.Length==0 || nombre.Length>50)throw new InvalidOperationException("Escribe un nombre de hasta 50 caracteres.");
            if(membresias.Any(a=>!AccesosAreaDesarrollo.Areas.Contains(a)))throw new InvalidOperationException("Área no reconocida.");
            if(id==actor.id_usuario && (!activo || !membresias.Contains(actor.AreaAutenticada??"ADMIN")))
                throw new InvalidOperationException("Conserva tu acceso activo a Administración.");

            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                if(db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.ColaboradorOperativo WITH(UPDLOCK,HOLDLOCK)
WHERE nombre=@p0 AND id_usuario<>@p1;",nombre,id??-1).Single()!=0)
                    throw new InvalidOperationException("El nombre ya existe. Agrega áreas al registro que ya está en el catálogo.");

                // El alta de la segunda identidad se realiza solo con el registro verificado del 200.
                if(membresias.Contains("ADMINJR") && (!id.HasValue || db.Database.SqlQuery<int>(
                    "SELECT COUNT(*) FROM dbo.ColaboradorDepartamento WITH(UPDLOCK,HOLDLOCK) WHERE area=N'ADMINJR' AND id_usuario=@p0;",id.Value).Single()!=1))
                    throw new InvalidOperationException("Este perfil es individual y requiere su titular autorizado.");
                if(membresias.Any(AccesosAreaDesarrollo.Administrador) || membresias.Contains("MELE"))
                {
                    foreach(string especial in membresias.Where(a=>AccesosAreaDesarrollo.Administrador(a) || a=="MELE"))
                        if(db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.ColaboradorDepartamento d WITH(UPDLOCK,HOLDLOCK)
WHERE d.area=@p0 AND d.id_usuario<>@p1;",especial,id??-1).Single()!=0)
                            throw new InvalidOperationException("Administración y Jefatura admiten una sola identidad por perfil.");
                }
                if(!id.HasValue)
                {
                    if(db.Database.SqlQuery<int>(@"
SELECT COUNT(*) FROM dbo.Usuarios WITH(UPDLOCK,HOLDLOCK)
WHERE LTRIM(RTRIM(nombre)) COLLATE Latin1_General_100_CI_AI=@p0;",nombre).Single()!=0)
                        throw new InvalidOperationException("Existe una cuenta histórica con ese nombre. Vincula su registro en vez de duplicarlo.");
                    id=db.Database.SqlQuery<int>(@"
INSERT dbo.Usuarios(nombre,pass,tipo,estado) VALUES(@p0,N'',N'COLABORADOR',@p1);
SELECT CONVERT(int,SCOPE_IDENTITY());",nombre,activo?"ACTIVO":"INACTIVO").Single();
                    db.Database.ExecuteSqlCommand("INSERT dbo.ColaboradorOperativo(id_usuario,nombre,habilitado_reparto) VALUES(@p0,@p1,@p2);",id.Value,nombre,habilitadoReparto);
                }
                else
                {
                    if(db.Database.ExecuteSqlCommand("UPDATE dbo.ColaboradorOperativo SET nombre=@p1,habilitado_reparto=@p2 WHERE id_usuario=@p0;",id.Value,nombre,habilitadoReparto)!=1)
                        throw new InvalidOperationException("El colaborador ya no existe en el catálogo.");
                    db.Database.ExecuteSqlCommand("UPDATE dbo.Usuarios SET estado=@p1 WHERE id_usuario=@p0;",id.Value,activo?"ACTIVO":"INACTIVO");
                }
                // Las membresías previas de Reparto se conservan como área histórica.
                // El nuevo permiso de entrega es independiente de todas las áreas.
                var previas=db.Database.SqlQuery<string>(
                    "SELECT area FROM dbo.ColaboradorDepartamento WITH(UPDLOCK,HOLDLOCK) WHERE id_usuario=@p0;",id.Value).ToArray();
                foreach(var area in previas.Except(membresias).Where(a=>a!=AccesosAreaDesarrollo.Reparto))
                    db.Database.ExecuteSqlCommand("DELETE dbo.ColaboradorDepartamento WHERE id_usuario=@p0 AND area=@p1;",id.Value,area);
                foreach(var area in membresias.Except(previas))
                    db.Database.ExecuteSqlCommand("INSERT dbo.ColaboradorDepartamento(area,id_usuario) VALUES(@p0,@p1);",area,id.Value);
                tx.Commit();
            }
            FlujoDisenoPruebas.NotificarCambio();
            return id.Value;
        }

        internal static void CambiarEstado(Usuarios actor, int id, bool activo)
        {
            ExigirAdmin(actor);
            if (id == actor.id_usuario && !activo)
                throw new InvalidOperationException("Conserva tu acceso activo a Administración.");
            using (var db = new ImpresosBDEntities())
                if (db.Database.ExecuteSqlCommand(@"
UPDATE u SET estado=@p1 FROM dbo.Usuarios u JOIN dbo.ColaboradorOperativo p ON p.id_usuario=u.id_usuario
WHERE u.id_usuario=@p0 AND u.estado=@p2;", id, activo ? "ACTIVO" : "INACTIVO", activo ? "INACTIVO" : "ACTIVO") != 1)
                    throw new InvalidOperationException("El estado del colaborador cambió. Actualiza el catálogo.");
            FlujoDisenoPruebas.NotificarCambio();
        }

        internal static List<AccesosAreaDesarrollo.Persona> SinVincular(Usuarios actor)
        {
            ExigirAdmin(actor);
            using(var db=new ImpresosBDEntities())
                return db.Database.SqlQuery<AccesosAreaDesarrollo.Persona>(@"
SELECT u.id_usuario Id,u.nombre + N' · ' + u.tipo Nombre FROM dbo.Usuarios u
WHERE NOT EXISTS(SELECT 1 FROM dbo.ColaboradorOperativo p WHERE p.id_usuario=u.id_usuario)
ORDER BY u.nombre,u.id_usuario;").ToList();
        }

        internal static int Vincular(Usuarios actor,int id,string nombre)
        {
            ExigirAdmin(actor);
            nombre=(nombre??"").Trim();
            if(nombre.Length==0 || nombre.Length>50)throw new InvalidOperationException("Escribe un nombre de hasta 50 caracteres.");
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction(IsolationLevel.Serializable))
            {
                int resultado=db.Database.ExecuteSqlCommand(@"
INSERT dbo.ColaboradorOperativo(id_usuario,nombre)
SELECT u.id_usuario,@p1 FROM dbo.Usuarios u WHERE u.id_usuario=@p0
AND NOT EXISTS(SELECT 1 FROM dbo.ColaboradorOperativo WITH(UPDLOCK,HOLDLOCK) WHERE id_usuario=@p0 OR nombre=@p1);",id,nombre);
                if(resultado!=1)throw new InvalidOperationException("La persona ya está vinculada o el nombre ya existe.");
                tx.Commit();
            }
            return id;
        }

        internal static void CambiarClave(Usuarios actor,string area,string clave)
        {
            ExigirAdmin(actor);
            if(!AccesosAreaDesarrollo.Areas.Contains(area) || string.IsNullOrWhiteSpace(clave) || clave.Length>120 || clave.Trim()!=clave)
                throw new InvalidOperationException("Escribe la clave del área, sin espacios al inicio ni al final y con un máximo de 120 caracteres.");
            string huella=AccesosAreaDesarrollo.Huella(clave);
            using(var c=EntornoAprobado.Conexion())
            using(var q=new SqlCommand(@"
UPDATE a SET huella=@huella,revision=NEWID(),cambiado_utc=SYSUTCDATETIME(),id_modificado_por=@actor
OUTPUT inserted.revision
FROM dbo.AccesoDepartamento a
WHERE a.area=@area AND EXISTS(SELECT 1 FROM dbo.ColaboradorDepartamento d JOIN dbo.Usuarios u ON u.id_usuario=d.id_usuario
 WHERE d.area=a.area AND u.estado=N'ACTIVO');",c))
            {
                q.Parameters.Add("@huella",SqlDbType.VarChar,100).Value=huella;
                q.Parameters.Add("@area",SqlDbType.NVarChar,12).Value=area;
                q.Parameters.Add("@actor",SqlDbType.Int).Value=actor.id_usuario;
                c.Open();
                using (var tx=c.BeginTransaction(IsolationLevel.Serializable))
                {
                    q.Transaction=tx;
                    using(var control=c.CreateCommand())
                    {
                        control.Transaction=tx;
                        control.CommandText=@"SELECT huella FROM dbo.AccesoDepartamento WITH(UPDLOCK,HOLDLOCK)
 WHERE area<>@area AND huella IS NOT NULL AND (@admin=1 OR area IN ('ADMIN','ADMINJR')) ORDER BY area;";
                        control.Parameters.Add("@area",SqlDbType.NVarChar,12).Value=area;
                        control.Parameters.Add("@admin",SqlDbType.Bit).Value=AccesosAreaDesarrollo.Administrador(area);
                        using(var lector=control.ExecuteReader())
                            while(lector.Read())
                                if(AccesosAreaDesarrollo.Verificar(clave,lector.GetString(0)))
                                    throw new InvalidOperationException("Elige una clave distinta de los perfiles administrativos y de área.");
                    }
                    if(!(q.ExecuteScalar() is Guid revision))
                        throw new InvalidOperationException("El área necesita al menos un colaborador activo antes de configurar su acceso.");
                    tx.Commit();
                    if(actor.AreaAutenticada==area)actor.RevisionAcceso=revision;
                }
            }
        }
    }
}
