using System;
using System.Configuration;
using System.Data.Entity;
using System.Data.Entity.Core.EntityClient;
using System.Data.SqlClient;
using System.IO;
using System.Windows;
using ImpresosAlvarez.Entity;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                ValidateConnections();
                if (EntornoAprobado.EsAislado && ConfigurationManager.AppSettings["AislamientoDePruebasVerificado"] != "true")
                {
                    throw new InvalidOperationException("AislamientoDePruebasVerificado no está habilitado.");
                }

                if (EntornoAprobado.EsAislado) ComprobarBaseLocal();
                Database.SetInitializer<ImpresosBDEntities>(null);
            }
            catch (Exception ex)
            {
                string titulo = EntornoAprobado.EsAislado ? "ENTORNO DE PRUEBAS" : "Impresos Álvarez";
                MessageBox.Show("Inicio bloqueado. Verifica la configuración de entorno y conexiones.\n\n" + ex.Message,
                    titulo, MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown(1);
                return;
            }

            base.OnStartup(e);
        }

        private static void ComprobarBaseLocal()
        {
            EntornoAprobado.VerificarRutasAisladas();
            using (var connection = EntornoAprobado.Conexion())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
SELECT CONVERT(int, CASE WHEN DB_NAME() = @base
  AND CAST(SERVERPROPERTY('IsLocalDB') AS int) = 1
  AND EXISTS (SELECT 1 FROM sys.database_files WHERE type = 0 AND physical_name = @datos)
  AND EXISTS (SELECT 1 FROM sys.database_files WHERE type = 1 AND physical_name = @log)
  AND (SELECT COUNT(*) FROM sys.database_files) = 2
  AND NOT EXISTS (SELECT 1 FROM sys.databases WHERE database_id = DB_ID() AND (is_trustworthy_on = 1 OR is_db_chaining_on = 1))
  AND NOT EXISTS (SELECT 1 FROM sys.servers WHERE server_id > 0)
  AND NOT EXISTS (SELECT 1 FROM sys.external_data_sources)
  AND NOT EXISTS (SELECT 1 FROM sys.synonyms)
  AND NOT EXISTS (SELECT 1 FROM sys.assemblies WHERE is_user_defined = 1)
  AND NOT EXISTS (SELECT 1 FROM sys.sql_expression_dependencies
    WHERE referenced_server_name IS NOT NULL OR referenced_database_name IS NOT NULL)
  AND NOT EXISTS (SELECT 1 FROM sys.sql_modules WHERE definition IS NULL
    OR LOWER(definition) LIKE '%xp_cmdshell%' OR LOWER(definition) LIKE '%sp_oacreate%'
    OR LOWER(definition) LIKE '%openrowset%' OR LOWER(definition) LIKE '%openquery%'
    OR LOWER(definition) LIKE '%opendatasource%' OR LOWER(definition) LIKE '%sp_send_dbmail%'
    OR LOWER(definition) LIKE '%bulk insert%' OR LOWER(definition) LIKE '%sp_invoke_external_rest_endpoint%')
  THEN 1 ELSE 0 END);";
                    command.Parameters.AddWithValue("@base", connection.Database);
                    command.Parameters.AddWithValue("@datos", EntornoAprobado.ArchivoDatos);
                    command.Parameters.AddWithValue("@log", EntornoAprobado.ArchivoLog);
                    if (!object.Equals(command.ExecuteScalar(), 1))
                    {
                        throw new InvalidOperationException("El destino de desarrollo no cumple las comprobaciones de aislamiento.");
                    }
                }
            }
        }

        private static void ValidateConnections() => EntornoAprobado.Validar();
    }

    internal static class EntornoAprobado
    {
        private const string LocalDb = @"(localdb)\MSSQLLocalDB";
        internal static string Perfil => Ajuste("Entorno.Perfil") ?? "Desarrollo";
        internal static bool Desarrollo => Perfil == "Desarrollo";
        internal static bool EsAislado => Perfil != "Produccion";
        internal static string EtiquetaPruebas => EsAislado ? " · ENTORNO DE PRUEBAS" : "";

        internal static string Ajuste(string nombre) => ConfigurationManager.AppSettings[nombre];
        internal static string ArchivoDatos => Desarrollo ? @"C:\ImpresosAlvarez_Desarrollo\ImpresosBD_Desarrollo.mdf" : Ajuste("Entorno.ArchivoDatos");
        internal static string ArchivoLog => Desarrollo ? @"C:\ImpresosAlvarez_Desarrollo\ImpresosBD_Desarrollo_log.ldf" : Ajuste("Entorno.ArchivoLog");

        internal static void VerificarRutasAisladas()
        {
            string raiz = Desarrollo ? @"D:\ImpresosAlvarez_Desarrollo\ImpresosAlvarez" : Ajuste("Entorno.RaizAislada");
            if (string.IsNullOrWhiteSpace(raiz) || !Path.IsPathRooted(raiz) || raiz.StartsWith(@"\\", StringComparison.Ordinal))
                throw new ConfigurationErrorsException("Falta la raíz local de pruebas.");
            string prefijo = Path.GetFullPath(raiz).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
                throw new ConfigurationErrorsException("El ejecutable queda fuera de la raíz de pruebas.");
            if (Desarrollo) return;
            foreach (var archivo in new[] { ArchivoDatos, ArchivoLog })
            {
                if (string.IsNullOrWhiteSpace(archivo) || !Path.GetFullPath(archivo).StartsWith(prefijo, StringComparison.OrdinalIgnoreCase))
                    throw new ConfigurationErrorsException("Los archivos SQL deben quedar dentro de la raíz aislada.");
                for (var dir = new DirectoryInfo(Path.GetDirectoryName(archivo)); dir != null; dir = dir.Parent)
                    if (dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new ConfigurationErrorsException("La raíz SQL está redirigida.");
            }
        }

        internal static SqlConnection Conexion() => new SqlConnection(Validar().ConnectionString);

        private static bool MismoDestino(SqlConnectionStringBuilder a, SqlConnectionStringBuilder b)
        {
            return string.Equals(a.DataSource, b.DataSource, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.InitialCatalog, b.InitialCatalog, StringComparison.OrdinalIgnoreCase) &&
                   a.IntegratedSecurity == b.IntegratedSecurity &&
                   string.Equals(a.UserID, b.UserID, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.AttachDBFilename, b.AttachDBFilename, StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.FailoverPartner, b.FailoverPartner, StringComparison.OrdinalIgnoreCase) &&
                   a.UserInstance == b.UserInstance;
        }

        internal static SqlConnectionStringBuilder Validar()
        {
            var principal = Leer("ImpresosBDConn", false);
            if (!MismoDestino(principal, Leer("ImpresosBD", true)) ||
                !MismoDestino(principal, Leer("ImpresosBDEntities", true)))
                throw new ConfigurationErrorsException("Los destinos ADO.NET y Entity Framework deben coincidir.");
            if (principal.AttachDBFilename.Length != 0 || principal.FailoverPartner.Length != 0 || principal.UserInstance)
                throw new ConfigurationErrorsException("No se permiten destinos SQL adicionales.");
            var actual = Perfil;
            if (actual == "Desarrollo" || actual == "Integracion")
            {
                string bd = actual == "Desarrollo" ? "ImpresosBD_Desarrollo" : Ajuste("Entorno.BaseAutorizada");
                if (actual == "Integracion" && (string.IsNullOrWhiteSpace(bd) || !bd.StartsWith("ImpresosBD_Integracion_", StringComparison.Ordinal)))
                    throw new ConfigurationErrorsException("Usa una base independiente ImpresosBD_Integracion_*.");
                var esperado = new SqlConnectionStringBuilder
                {
                    DataSource = LocalDb,
                    InitialCatalog = bd,
                    IntegratedSecurity = true,
                    ConnectTimeout = 10
                };
                if (!esperado.EquivalentTo(principal)) throw new ConfigurationErrorsException("Destino de pruebas no autorizado.");
            }
            else if (actual == "Produccion")
            {
                if (Ajuste("Entorno.ProduccionAutorizada") != "true" || Ajuste("AislamientoDePruebasVerificado") == "true" ||
                    string.IsNullOrWhiteSpace(principal.DataSource) || string.IsNullOrWhiteSpace(principal.InitialCatalog) ||
                    principal.DataSource == "CONFIGURAR" || principal.InitialCatalog == "CONFIGURAR" ||
                    principal.DataSource.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(principal.DataSource, Ajuste("Entorno.ServidorAutorizado"), StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(principal.InitialCatalog, Ajuste("Entorno.BaseAutorizada"), StringComparison.OrdinalIgnoreCase))
                    throw new ConfigurationErrorsException("La instalación de producción requiere habilitación y un destino explícito.");
            }
            else throw new ConfigurationErrorsException("Perfil de entorno desconocido.");
            return principal;
        }

        private static SqlConnectionStringBuilder Leer(string nombre, bool entity)
        {
            var cs = ConfigurationManager.ConnectionStrings[nombre];
            if (cs == null || cs.ProviderName != (entity ? "System.Data.EntityClient" : "System.Data.SqlClient"))
                throw new ConfigurationErrorsException("Falta la conexión " + nombre + ".");
            if (!entity) return new SqlConnectionStringBuilder(cs.ConnectionString);
            var ef = new EntityConnectionStringBuilder(cs.ConnectionString);
            if (ef.Provider != "System.Data.SqlClient") throw new ConfigurationErrorsException("Proveedor de EF no admitido.");
            return new SqlConnectionStringBuilder(ef.ProviderConnectionString);
        }
    }
}
