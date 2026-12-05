using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;

namespace ImpresosAlvarez
{
    internal static class ArchivosDePruebas
    {
        private static string CarpetaPdf
        {
            get
            {
                string baseApp=AppDomain.CurrentDomain.BaseDirectory;
                string configurada=EntornoAprobado.Ajuste("Entorno.CarpetaDocumentos");
                if(string.IsNullOrWhiteSpace(configurada))
                {
                    if(!EntornoAprobado.EsAislado)throw new IOException("Configura la carpeta de documentos autorizada.");
                    configurada=Path.Combine("DATOS_DE_PRUEBAS","Documentos");
                }
                string ruta=Path.GetFullPath(Path.IsPathRooted(configurada)?configurada:Path.Combine(baseApp,configurada))
                    .TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
                if(EntornoAprobado.EsAislado)
                {
                    string raiz=Path.GetFullPath(baseApp).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
                    if(!ruta.StartsWith(raiz,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Los documentos de pruebas deben quedar dentro de la instalación aislada.");
                }
                else if(!Path.IsPathRooted(configurada))throw new IOException("Configura una ruta absoluta de documentos.");
                return ruta;
            }
        }

        private static string Prefijo=>EntornoAprobado.Desarrollo?"PRUEBA_":"";
        internal static string CarpetaNotas
        {
            get
            {
                if (!EntornoAprobado.EsAislado) return @"C:\Impresos\Cotizaciones";
                var carpeta = new DirectoryInfo(Path.Combine(CarpetaPdf, "Cotizaciones"));
                if (!EsDiscoLocal(carpeta))
                    throw new IOException("Las notas de prueba requieren un disco local.");
                RevisarRuta(carpeta);
                return carpeta.FullName;
            }
        }

        internal static string NuevoPdf(string prefijo, object folio)
        {
            string nombre = Regex.Replace(prefijo + Convert.ToString(folio), @"[^a-zA-Z0-9_-]", "_");
            nombre = nombre.Substring(0, Math.Min(nombre.Length, 64));
            return Path.Combine(CarpetaPdf, Prefijo + nombre + "_" + Guid.NewGuid().ToString("N") + ".pdf");
        }

        internal static Stream CrearPdf(string ruta)
        {
            ruta = Path.GetFullPath(ruta);
            if (!string.Equals(Path.GetDirectoryName(ruta), CarpetaPdf, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException("El PDF debe guardarse dentro de la carpeta de pruebas.");
            }

            var carpeta = new DirectoryInfo(CarpetaPdf);
            if (EntornoAprobado.EsAislado && !EsDiscoLocal(carpeta))
            {
                throw new IOException("Los documentos de prueba requieren un disco local.");
            }

            RevisarRuta(carpeta);
            carpeta.Create();
            RevisarRuta(carpeta);
            return new FileStream(ruta, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }

        private static bool EsDiscoLocal(DirectoryInfo carpeta)
        {
            var tipo=new DriveInfo(carpeta.Root.FullName).DriveType;
            return tipo==DriveType.Fixed||tipo==DriveType.Removable;
        }

        private static void RevisarRuta(DirectoryInfo carpeta)
        {
            for (DirectoryInfo actual = carpeta; actual != null; actual = actual.Parent)
            {
                actual.Refresh();
                if (actual.Exists && (actual.Attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("La carpeta de pruebas contiene una ruta redirigida.");
                }
            }
        }

        internal static byte[] Logotipo() => LeerImagen("LogoAlvarez.png");
        internal static byte[] PlantillaLona() => LeerImagen("PlantillaOrdenLona.png");

        private static byte[] LeerImagen(string nombre)
        {
            var recurso = Application.GetResourceStream(new Uri("/ImpresosAlvarez;component/Imagenes/" + nombre, UriKind.Relative));
            using (var entrada = recurso.Stream)
            using (var salida = new MemoryStream())
            {
                entrada.CopyTo(salida);
                return salida.ToArray();
            }
        }

        internal static void AbrirOrdenPdf(string ruta)
        {
            ruta = Path.GetFullPath(ruta);
            if (!string.Equals(Path.GetDirectoryName(ruta), CarpetaPdf, StringComparison.OrdinalIgnoreCase) ||
                !Path.GetFileName(ruta).StartsWith(Prefijo+"Orden", StringComparison.Ordinal) ||
                !string.Equals(Path.GetExtension(ruta), ".pdf", StringComparison.OrdinalIgnoreCase))
                throw new IOException("El visor solo admite órdenes PDF generadas localmente.");

            RevisarRuta(new DirectoryInfo(CarpetaPdf));
            if ((File.GetAttributes(ruta) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("El documento de prueba está redirigido.");

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(ruta) { UseShellExecute = true });
        }

        internal static void MostrarPdf(string ruta)
        {
            MessageBox.Show("Documento guardado en " + ruta, "Documentos");
        }
    }
}
