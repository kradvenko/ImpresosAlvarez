using ImpresosAlvarez.Entity;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace ImpresosAlvarez
{
    public partial class ControlUsuarios : Window
    {
        private readonly Usuarios administrador;
        private List<CatalogoPersonal.Ficha> fichas=new List<CatalogoPersonal.Ficha>();
        private int? id;
        private CatalogoPersonal.Ficha original;

        internal ControlUsuarios(Usuarios administrador)
        {
            this.administrador=administrador;
            InitializeComponent();
            Title="Administración · Usuarios"+EntornoAprobado.EtiquetaPruebas;
            var areas=AccesosAreaDesarrollo.Areas.Select(a=>new KeyValuePair<string,string>(a,AccesosAreaDesarrollo.Etiqueta(a))).ToArray();
            Perfil.ItemsSource=areas;
            Filtro.ItemsSource=new[]{new KeyValuePair<string,string>("","Todas las áreas")}.Concat(areas);
            foreach(var area in areas)
                Membresias.Children.Add(new CheckBox{Content=area.Value,Tag=area.Key,MinWidth=145,Margin=new Thickness(0,5,8,4)});
        }

        private void AlCargar(object sender,RoutedEventArgs e) => Ejecutar(()=>{
            Filtro.SelectedIndex=0;
            Perfil.SelectedIndex=0;
            Recargar();
            Limpiar();
        });

        private void Recargar()
        {
            fichas=CatalogoPersonal.Fichas(administrador);
            Existente.ItemsSource=CatalogoPersonal.SinVincular(administrador);
            AplicarFiltro();
        }

        private void Filtrar(object sender,SelectionChangedEventArgs e) => AplicarFiltro();
        private void AplicarFiltro()
        {
            string area=Filtro.SelectedValue as string;
            Lista.ItemsSource=string.IsNullOrEmpty(area)?fichas:fichas.Where(f=>(f.Areas??"").Split(new[]{", "},StringSplitOptions.None).Contains(area)).ToList();
        }

        private void Seleccionar(object sender,SelectionChangedEventArgs e)
        {
            if(!(Lista.SelectedItem is CatalogoPersonal.Ficha ficha))return;
            Ejecutar(()=>{
                id=ficha.Id;
                original=ficha;
                Nombre.Text=ficha.Nombre;
                Activo.IsChecked=ficha.Activo;
                var areas=CatalogoPersonal.Membresias(administrador,ficha.Id);
                foreach(CheckBox opcion in Membresias.Children)opcion.IsChecked=areas.Contains((string)opcion.Tag);
                Aviso.Text="";
            });
        }

        private void Limpiar()
        {
            Lista.SelectedItem=null;
            id=null;
            original=null;
            Nombre.Clear();
            Activo.IsChecked=true;
            foreach(CheckBox opcion in Membresias.Children)opcion.IsChecked=false;
            Nombre.Focus();
        }

        private void Nuevo(object sender,RoutedEventArgs e){Limpiar();Aviso.Text="";}
        private void Guardar(object sender,RoutedEventArgs e) => Ejecutar(()=>{
            var areas=Membresias.Children.OfType<CheckBox>().Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToArray();
            bool activo=Activo.IsChecked==true;
            if(id.HasValue && (original.Activo&&!activo || CatalogoPersonal.Membresias(administrador,id.Value).Except(areas).Any()))
            {
                int activos=CatalogoPersonal.TrabajosActivos(administrador,id.Value);
                if(activos>0 && MessageBox.Show(this,"Este colaborador tiene "+activos+" órdenes activas. Sus asignaciones e historial se conservarán. ¿Guardar el cambio?",
                    "Órdenes activas",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            }
            var guardado=CatalogoPersonal.Guardar(administrador,id,Nombre.Text,activo,areas);
            Recargar();
            Limpiar();
            Lista.SelectedItem=fichas.Single(f=>f.Id==guardado);
            Aviso.Text="Colaborador guardado.";
        });

        private void Vincular(object sender,RoutedEventArgs e) => Ejecutar(()=>{
            if(!(Existente.SelectedValue is int elegido))throw new InvalidOperationException("Selecciona el registro existente que quieres vincular.");
            CatalogoPersonal.Vincular(administrador,elegido,Nombre.Text);
            Filtro.SelectedIndex=0;
            Recargar();
            Lista.SelectedItem=fichas.Single(f=>f.Id==elegido);
            Aviso.Text="Registro vinculado. Marca sus áreas y guarda el colaborador.";
        });

        private void CambiarClave(object sender,RoutedEventArgs e)
        {
            try
            {
                Ejecutar(()=>{
                    if(Clave.Password!=Confirmacion.Password)throw new InvalidOperationException("Las contraseñas no coinciden.");
                    CatalogoPersonal.CambiarClave(administrador,Perfil.SelectedValue as string,Clave.Password);
                    Aviso.Text="Contraseña guardada. Las sesiones anteriores de esa área perderán vigencia.";
                });
            }
            finally {Clave.Clear();Confirmacion.Clear();}
        }

        private void Ejecutar(Action accion)
        {
            try{accion();}
            catch(InvalidOperationException ex){Aviso.Text=ex.Message;}
            catch(Exception){Aviso.Text="El cambio no se pudo completar. Actualiza el módulo y vuelve a intentarlo.";}
        }
    }
}
