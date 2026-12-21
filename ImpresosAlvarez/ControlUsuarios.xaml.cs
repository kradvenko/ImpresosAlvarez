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
            var areas=AccesosAreaDesarrollo.AreasPersonal.Select(a=>new KeyValuePair<string,string>(a,AccesosAreaDesarrollo.Etiqueta(a))).ToArray();
            var operativas=areas.Where(a=>a.Key!=AccesosAreaDesarrollo.Reparto).ToArray();
            Perfil.ItemsSource=operativas;
            Filtro.ItemsSource=new[]{new KeyValuePair<string,string>("","Todas las áreas")}.Concat(operativas)
                .Concat(new[]{new KeyValuePair<string,string>(AccesosAreaDesarrollo.Reparto,"Habilitados para Reparto")});
            foreach(var area in operativas)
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

        private void Filtrar(object sender,SelectionChangedEventArgs e)
        {
            if (!IsLoaded || !ReferenceEquals(sender, e.Source)) return;
            AplicarFiltro();
            Limpiar();
        }
        private void AplicarFiltro()
        {
            string area=Filtro.SelectedValue as string;
            Lista.ItemsSource=fichas.Where(f=>f.Activo==(Estados.SelectedIndex!=1) &&
                (string.IsNullOrEmpty(area) || (area==AccesosAreaDesarrollo.Reparto ? f.HabilitadoReparto :
                    (f.Areas??"").Split(new[]{", "},StringSplitOptions.None).Contains(area)))).ToList();
        }

        private void Seleccionar(object sender,SelectionChangedEventArgs e)
        {
            if(!(Lista.SelectedItem is CatalogoPersonal.Ficha ficha))return;
            Ejecutar(()=>{
                id=ficha.Id;
                original=ficha;
                Nombre.Text=ficha.Nombre;
                EstadoColaborador.IsEnabled=true;
                EstadoColaborador.Content=ficha.Activo?"Desactivar colaborador":"Reactivar colaborador";
                var areas=CatalogoPersonal.Membresias(administrador,ficha.Id);
                foreach(CheckBox opcion in Membresias.Children)opcion.IsChecked=areas.Contains((string)opcion.Tag);
                HabilitadoReparto.IsChecked=ficha.HabilitadoReparto;
                Aviso.Text="";
            });
        }

        private void Limpiar()
        {
            Lista.SelectedItem=null;
            id=null;
            original=null;
            Nombre.Clear();
            EstadoColaborador.IsEnabled=false;
            EstadoColaborador.Content="Desactivar colaborador";
            foreach(CheckBox opcion in Membresias.Children)opcion.IsChecked=false;
            HabilitadoReparto.IsChecked=false;
            Nombre.Focus();
        }

        private void Nuevo(object sender,RoutedEventArgs e){Estados.SelectedIndex=0;Limpiar();Aviso.Text="";}

        private void CambiarEstado(object sender, RoutedEventArgs e) => Ejecutar(() =>
        {
            var ficha = original;
            if (ficha == null) return;
            if (ficha.Activo)
            {
                int activos = CatalogoPersonal.TrabajosActivos(administrador, ficha.Id);
                if (activos > 0 && MessageBox.Show(this,
                    "El colaborador tiene " + activos + " órdenes activas. Las órdenes seguirán visibles y podrán reasignarse. ¿Desactivar de todos modos?",
                    "Órdenes activas", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            }
            CatalogoPersonal.CambiarEstado(administrador, ficha.Id, !ficha.Activo);
            Recargar();
            Limpiar();
            Aviso.Text=ficha.Activo?"Colaborador desactivado.":"Colaborador reactivado.";
        });
        private void Guardar(object sender,RoutedEventArgs e) => Ejecutar(()=>{
            var areas=Membresias.Children.OfType<CheckBox>().Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToArray();
            bool activo=original?.Activo??true;
            if(id.HasValue && CatalogoPersonal.Membresias(administrador,id.Value).Except(areas).Any(a=>a!=AccesosAreaDesarrollo.Reparto))
            {
                int activos=CatalogoPersonal.TrabajosActivos(administrador,id.Value);
                if(activos>0 && MessageBox.Show(this,"Este colaborador tiene "+activos+" órdenes activas. Sus asignaciones e historial se conservarán. ¿Guardar el cambio?",
                    "Órdenes activas",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
            }
            var guardado=CatalogoPersonal.Guardar(administrador,id,Nombre.Text,activo,areas,HabilitadoReparto.IsChecked==true);
            Recargar();
            Limpiar();
            Lista.SelectedItem=((IEnumerable<CatalogoPersonal.Ficha>)Lista.ItemsSource).FirstOrDefault(f=>f.Id==guardado);
            Aviso.Text="Colaborador guardado.";
        });

        private void Vincular(object sender,RoutedEventArgs e) => Ejecutar(()=>{
            if(!(Existente.SelectedValue is int elegido))throw new InvalidOperationException("Selecciona el registro existente que quieres vincular.");
            CatalogoPersonal.Vincular(administrador,elegido,Nombre.Text);
            Filtro.SelectedIndex=0;
            Recargar();
            Estados.SelectedIndex=fichas.Single(f=>f.Id==elegido).Activo?0:1;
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
