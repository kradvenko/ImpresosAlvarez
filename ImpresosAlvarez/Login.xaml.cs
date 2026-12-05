using ImpresosAlvarez.Entity;
using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace ImpresosAlvarez
{
    public partial class Login : Window
    {
        private readonly MainWindow parent;
        internal const string PrefijoPruebas = "IA DESARROLLO 6F42 ";

        public Login(MainWindow parent)
        {
            InitializeComponent();
            this.parent = parent;
            if (EntornoAprobado.EsAislado)
            {
                Title = "Inicio de sesión · ENTORNO DE PRUEBAS";
            }
        }

        private void tbClave_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Ingresar(false);
        }

        private void btnIngresoTaller_Click(object sender, RoutedEventArgs e)
        {
            Ingresar(true);
        }

        private void Ingresar(bool taller)
        {
            string titulo = EntornoAprobado.EsAislado ? "ENTORNO DE PRUEBAS" : "Inicio de Sesión";
            try
            {
                bool accesosPorArea = AccesosAreaDesarrollo.Habilitado();
                string area = accesosPorArea ? AccesosAreaDesarrollo.AutorizarArea(tbClave.Password) : null;
                var usuario = accesosPorArea
                    ? (area == null || (taller && area != "IMPRESION") ? null : AccesosAreaDesarrollo.Solicitar(this, area))
                    : Autenticar(tbClave.Password);
                if (usuario == null || (taller && !accesosPorArea && !AccesosAreaDesarrollo.PerfilNativo(usuario.tipo, "IMPRESION")))
                {
                    MessageBox.Show(this,
                        taller ? "Ingresa una clave válida con perfil de Taller / Impresión." : "Clave incorrecta o usuario inactivo.",
                        titulo);
                    return;
                }

                parent.CambiarSesion(usuario);
                DialogResult = true;
            }
            catch (Exception)
            {
                MessageBox.Show(this, "No se pudo abrir la sesión con la base de datos.", titulo);
            }
        }

        internal static Usuarios Autenticar(string clave)
        {
            if (string.IsNullOrWhiteSpace(clave)) return null;
            if (!EntornoAprobado.Desarrollo)
            {
                // El original compara la clave vigente de Usuarios; no asignar perfiles ni modificar la clave.
                using (var db = new ImpresosBDEntities())
                {
                    var coincidencias = db.Usuarios.AsNoTracking().Where(u => u.pass == clave && u.estado == "ACTIVO")
                        .ToList().Where(u => string.Equals(u.pass, clave, StringComparison.Ordinal)).Take(2).ToList();
                    if (coincidencias.Count != 1) return null;
                    var autenticado = coincidencias[0];
                    autenticado.tipo = TipoDeSesion(autenticado.tipo);
                    autenticado.pass = null;
                    return autenticado;
                }
            }
            string huella;
            using (var sha = SHA256.Create())
            {
                huella = "v1$" + Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(clave.Trim())));
            }

            using (var db = new ImpresosBDEntities())
            {
                var candidatos = db.Usuarios.AsNoTracking()
                    .Where(u => u.nombre.StartsWith(PrefijoPruebas) && u.pass == huella && u.estado == "ACTIVO")
                    .Select(u => new { u.id_usuario, u.nombre, u.tipo, u.pass }).Take(2).ToList();
                if (candidatos.Count == 0) return ProduccionDesarrollo.Autenticar(huella);
                if (candidatos.Count != 1 || !string.Equals(candidatos[0].pass, huella, StringComparison.Ordinal)) return null;
                var registro = candidatos[0];
                return new Usuarios { id_usuario = registro.id_usuario, nombre = registro.nombre, tipo = registro.tipo, estado = "ACTIVO" };
            }
        }

        internal static string TipoDeSesion(string tipo)
        {
            if (string.Equals(tipo?.Trim(), "ADMINISTRACION", StringComparison.OrdinalIgnoreCase))
                return "ADMIN";
            return tipo;
        }

        internal static string ActorDeDiseno(Usuarios usuario)
        {
            if (ProduccionDesarrollo.EsJefe(usuario)) return ProduccionDesarrollo.Mele;
            if (!EntornoAprobado.Desarrollo)
            {
                if (TipoDeSesion(usuario?.tipo) == "ADMIN")
                    return FlujoDisenoPruebas.Encargado;
                if (usuario?.tipo != "DISEÑO")
                    return null;
                return AccesosAreaDesarrollo.Personal("DISENO").SingleOrDefault(p => p.Id == usuario.id_usuario)?.Nombre
                    ?? usuario.nombre;
            }
            if (usuario?.AreaAutenticada == "ADMIN") return FlujoDisenoPruebas.Encargado;
            if (usuario?.AreaAutenticada == "DISENO")
                return usuario.nombre;
            if (usuario == null || !(usuario.nombre ?? "").StartsWith(PrefijoPruebas, StringComparison.Ordinal)) return null;
            if (usuario.tipo == "ADMIN") return FlujoDisenoPruebas.Encargado;
            if (usuario.tipo != "DISEÑO") return null;
            return FlujoDisenoPruebas.Disenadores.SingleOrDefault(persona =>
                usuario.nombre.StartsWith(PrefijoPruebas + persona.ToUpperInvariant() + " ", StringComparison.Ordinal));
        }

        private void Window_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e) { tbClave.Focus(); }
    }
}
