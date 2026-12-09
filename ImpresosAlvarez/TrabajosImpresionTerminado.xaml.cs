using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ImpresosAlvarez
{
    /// <summary>
    /// Lógica de interacción para TrabajosImpresionTerminado.xaml
    /// </summary>
    public partial class TrabajosImpresionTerminado : Window
    {
        List<Ordenes> TrabajosPendientes;
        public TrabajosImpresionTerminado()
        {
            InitializeComponent();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            using (ImpresosBDEntities dbContext = new ImpresosBDEntities())
            {
                TrabajosPendientes = dbContext.Ordenes.Where(T => T.estado == "IMPRESION" || T.estado == "TERMINADO").ToList();
                dgTrabajos.ItemsSource = TrabajosPendientes;
            }
        }

        private void btnEnviar_Click(object sender, RoutedEventArgs e)
        {
            if(!(dgTrabajos.SelectedItem is Ordenes orden))return;
            var actor=MainWindow.MenuDelModulo(this)?.CurrentUser;
            try
            {
                var seguimiento=new SeguimientoOrdenes(actor);
                if(orden.estado=="IMPRESION")seguimiento.AbrirTransferenciaImpresion(this,orden.id_orden,"POR ENTREGAR");
                else if(orden.estado=="TERMINADO")seguimiento.AbrirTransferenciaTerminado(this,orden.id_orden);
                Window_Loaded(this,new RoutedEventArgs());
            }
            catch(Exception ex){MessageBox.Show(this,ex.GetBaseException().Message,"Seguimiento de Órdenes");}
        }

        public void EnviarOrden(bool aplica,int idLamina,int idNegativo,Usuarios usuarioGuarda)
        {
            if(!(dgTrabajos.SelectedItem is Ordenes seleccion))return;
            var actor=MainWindow.MenuDelModulo(this)?.CurrentUser;
            using(var db=new ImpresosBDEntities())
            {
                var orden=db.Ordenes.AsNoTracking().SingleOrDefault(o=>o.id_orden==seleccion.id_orden);
                if(orden==null || (orden.estado!="IMPRESION" && orden.estado!="TERMINADO") ||
                    !FlujoDisenoPruebas.Transferir(orden,actor,"POR ENTREGAR"))return;
                if(aplica)
                {
                    db.InfoTaller.Add(new Entity.InfoTaller{IdUsuarioLamina=idLamina,IdUsuarioNegativo=idNegativo,Fecha=DateTime.Now,IdUsuarioGuarda=actor.id_usuario});
                    db.SaveChanges();
                }
            }
            FlujoDisenoPruebas.NotificarCambio();
            Window_Loaded(this,new RoutedEventArgs());
        }

        private void btnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
