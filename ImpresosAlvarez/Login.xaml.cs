using ImpresosAlvarez.Entity;
using System;
using System.Linq;
using System.Collections.Generic;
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
            Perfil.ItemsSource=new[]{new KeyValuePair<string,string>("","Acceso existente")}.Concat(
                AccesosAreaDesarrollo.Areas.Select(a=>new KeyValuePair<string,string>(a,AccesosAreaDesarrollo.Etiqueta(a))));
            Perfil.SelectedIndex=0;
            if (EntornoAprobado.EsAislado)
            {
                Title = "Inicio de sesión · ENTORNO DE PRUEBAS";
            }
        }

        private void tbClave_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Ingresar();
        }

        private void btnIngresoTaller_Click(object sender, RoutedEventArgs e)
        {
            Ingresar();
        }

        private void Ingresar()
        {
            string titulo = EntornoAprobado.EsAislado ? "ENTORNO DE PRUEBAS" : "Inicio de Sesión";
            try
            {
                string area=Perfil.SelectedValue as string;
                string clave=tbClave.Password;
                tbClave.Clear();
                Usuarios usuario;
                if(string.IsNullOrEmpty(area))usuario=Autenticar(clave);
                else
                {
                    var revision=AccesosAreaDesarrollo.AutorizarArea(area,clave);
                    usuario=revision.HasValue?AccesosAreaDesarrollo.Solicitar(this,area,revision.Value):null;
                }
                if(!AccesosAreaDesarrollo.Vigente(usuario))
                {
                    MessageBox.Show(this,"Clave incorrecta, acceso sin configurar o colaborador inactivo.",titulo);
                    return;
                }

                parent.CambiarSesion(usuario);
                DialogResult = true;
            }
            catch(Exception ex)
            {
                var sql=ex.GetBaseException() as System.Data.SqlClient.SqlException;
                string mensaje="No se pudo abrir la sesión con la base de datos.";
                if(sql?.Number==208)
                    mensaje="La base de datos no tiene una estructura que requiere esta versión. Pide a soporte que verifique las migraciones 100 y 110 en la base activa.";
                else if(sql?.Number==229)
                    mensaje="La conexión del sistema no tiene permiso para leer el catálogo de accesos. Pide a soporte que revise los permisos de SQL Server.";
                MessageBox.Show(this,mensaje,titulo);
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
            if(usuario?.tipo=="ADMIN")return FlujoDisenoPruebas.Encargado;
            return usuario?.tipo=="DISEÑO"?
                AccesosAreaDesarrollo.Personal("DISENO").SingleOrDefault(p=>p.Id==usuario.id_usuario)?.Nombre:null;
        }

        private void Window_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e) { tbClave.Focus(); }
    }
}
