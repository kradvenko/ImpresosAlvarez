using System;
using System.Linq;
using System.Windows;
using ImpresosAlvarez.Entity;

namespace ImpresosAlvarez
{
    public partial class CatalogoMaquinas : Window
    {
        readonly Usuarios actor;
        public class Equipo
        {
            public int Id {get;set;}
            public string Nombre {get;set;}
            public string Area {get;set;}
            public bool Activa {get;set;}
            public byte[] Version {get;set;}
        }
        public CatalogoMaquinas(Usuarios usuario)
        {
            actor=usuario;
            InitializeComponent();
            Area.ItemsSource=TallerOperativo.Areas;
            Recargar();
        }

        void Recargar()
        {
            if (actor?.tipo!="ADMIN" || !AccesosAreaDesarrollo.Vigente(actor))
                throw new InvalidOperationException("Se requiere Administración.");
            using(var db=new ImpresosBDEntities())
                Lista.ItemsSource=db.Database.SqlQuery<Equipo>(
                    "SELECT id_maquina Id,nombre Nombre,area Area,activa Activa,version_fila Version FROM dbo.MaquinaOperativa ORDER BY area,nombre").ToList();
            Nuevo(null,null);
        }

        void Nuevo(object sender,RoutedEventArgs e)
        {
            Lista.SelectedIndex=-1;
            Nombre.Clear();
            Area.SelectedIndex=0;
            Activa.IsChecked=true;
        }

        void Elegir(object sender,RoutedEventArgs e)
        {
            var item=Lista.SelectedItem as Equipo;
            if(item==null)return;
            Nombre.Text=item.Nombre;
            Area.SelectedItem=item.Area;
            Activa.IsChecked=item.Activa;
        }

        void Guardar(object sender,RoutedEventArgs e)
        {
            try
            {
                if(actor?.tipo!="ADMIN" || !AccesosAreaDesarrollo.Vigente(actor)) return;
                var item=Lista.SelectedItem as Equipo;
                if(string.IsNullOrWhiteSpace(Nombre.Text) || Area.SelectedIndex<0)
                    throw new InvalidOperationException("Indica nombre y área.");
                using(var db=new ImpresosBDEntities())
                {
                    var datos=new object[]{Nombre.Text.Trim(), Area.SelectedItem, Activa.IsChecked==true};
                    int n=item==null ? db.Database.ExecuteSqlCommand(
                        "INSERT dbo.MaquinaOperativa(nombre,area,activa) VALUES(@p0,@p1,@p2)",datos)
                        :db.Database.ExecuteSqlCommand(@"UPDATE dbo.MaquinaOperativa SET nombre=@p0,area=@p1,activa=@p2
 WHERE id_maquina=@p3 AND version_fila=@p4",datos.Concat(new object[]{item.Id,item.Version}).ToArray());
                    Recargar();
                    Aviso.Text=n==1?"Guardado.":"Se modificó en otra estación. Vuelve a seleccionar.";
                }
            }
            catch(Exception ex){Aviso.Text=ex.GetBaseException().Message;}
        }
    }
}