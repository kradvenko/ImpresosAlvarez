using ImpresosAlvarez.Entity;
using System;
using System.Data.SqlClient;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

namespace ImpresosAlvarez
{
    internal static partial class ClasificacionDiseno
    {
        internal const string SinClasificar = "Sin clasificar";
        internal static readonly string[] Tipos = {"SIN CAMBIOS","CON CAMBIOS","DISEÑO NUEVO"};
        internal static bool EsValida(string tipo) => Tipos.Contains(tipo);
        internal static string Mostrar(string tipo) => EsValida(tipo) ? tipo : SinClasificar;
        internal static bool PuedeCorregir(Usuarios actor) => actor?.tipo == "RECEPCION" || actor?.tipo == "ADMIN";

        internal static string LeerTipo(ImpresosBDEntities db, int id) =>
            db.Database.SqlQuery<string>("SELECT tipo_diseno FROM dbo.Ordenes WHERE id_orden=@p0;",id).SingleOrDefault();

        internal static void GuardarAlta(ImpresosBDEntities db,int id,string tipo)
        {
            if(!EsValida(tipo))throw new InvalidOperationException("El Tipo de diseño es obligatorio.");
            if(db.Database.ExecuteSqlCommand("UPDATE dbo.Ordenes SET tipo_diseno=@p1 WHERE id_orden=@p0 AND tipo_diseno IS NULL;",id,tipo)!=1)
                throw new InvalidOperationException("Ya hay una clasificación para la orden.");
        }

        internal static bool Corregir(Usuarios actor,int id,string anterior,string tipo,string motivo)
        {
            if (!PuedeCorregir(actor) || !AccesosAreaDesarrollo.Vigente(actor))
                throw new InvalidOperationException("Solo Recepción o Administración puede corregir el Tipo de diseño.");
            motivo=(motivo??"").Trim();
            if(!EsValida(tipo)||motivo.Length==0||motivo.Length>200)
                throw new InvalidOperationException("Selecciona una clasificación y escribe un motivo de hasta 200 caracteres.");
            if(anterior==tipo)return false;
            using(var db=new ImpresosBDEntities())
            using(var tx=db.Database.BeginTransaction())
            {
                int cambios=db.Database.ExecuteSqlCommand(@"UPDATE dbo.Ordenes WITH(UPDLOCK) SET tipo_diseno=@p1
WHERE id_orden=@p0 AND (tipo_diseno=@anterior OR (tipo_diseno IS NULL AND @anterior IS NULL));",
                    new SqlParameter("@p0",id),new SqlParameter("@p1",tipo),
                    new SqlParameter("@anterior",System.Data.SqlDbType.NVarChar,16){Value=(object)anterior??DBNull.Value});
                if(cambios!=1)return false;
                db.Database.ExecuteSqlCommand(@"INSERT dbo.CambiosTipoDisenoPruebas(id_orden,id_usuario,anterior,nuevo,motivo)
VALUES(@id,@usuario,@anterior,@tipo,@motivo);",new SqlParameter("@id",id),new SqlParameter("@usuario",actor.id_usuario),
                    new SqlParameter("@anterior",System.Data.SqlDbType.NVarChar,16){Value=(object)anterior??DBNull.Value},
                    new SqlParameter("@tipo",tipo),new SqlParameter("@motivo",motivo));
                tx.Commit();
            }
            FlujoDisenoPruebas.NotificarCambio();
            return true;
        }

        internal static bool DialogoCorreccion(Window padre,Usuarios actor,int id)
        {
            if(!PuedeCorregir(actor))return false;
            string anterior;
            List<Cambio> historial;
            using(var db=new ImpresosBDEntities())
            {
                anterior=LeerTipo(db,id);
                historial=db.Database.SqlQuery<Cambio>(@"SELECT u.nombre AS Usuario,c.momento_utc AS Fecha,c.anterior AS Anterior,c.nuevo AS Nuevo,c.motivo AS Motivo
FROM dbo.CambiosTipoDisenoPruebas c JOIN dbo.Usuarios u ON u.id_usuario=c.id_usuario
WHERE c.id_orden=@p0 ORDER BY c.id_cambio DESC;",id).ToList();
            }
            var dialogo=new Window{Owner=padre,Title="Tipo de diseño · Seguimiento de Órdenes",Width=670,
                SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            var panel=new StackPanel{Margin=new Thickness(16)};
            panel.Children.Add(new TextBlock{Text="Clasificación actual · "+Mostrar(anterior)});
            var tipos=new ComboBox{Name="ElegirTipoDiseno",ItemsSource=Tipos,Margin=new Thickness(0,8,0,6)};
            panel.Children.Add(tipos);
            panel.Children.Add(new TextBlock{Text="Motivo obligatorio"});
            var motivo=new TextBox{Name="MotivoTipoDiseno",MaxLength=200};
            panel.Children.Add(motivo);
            var guardar=new Button{Name="GuardarTipoDiseno",Content="Guardar corrección",Margin=new Thickness(0,8,0,6),IsDefault=true};
            panel.Children.Add(guardar);
            var informe=new TextBlock{TextWrapping=TextWrapping.Wrap};
            panel.Children.Add(informe);
            if(historial.Count>0)
                panel.Children.Add(new ListBox{MaxHeight=180,ItemsSource=historial.Select(h=>h.Fecha.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss")+" · "+h.Usuario+" · "+Mostrar(h.Anterior)+" → "+h.Nuevo+" · "+h.Motivo)});
            guardar.Click+=(s,e)=>{
                try{
                    if(Corregir(actor,id,anterior,tipos.SelectedItem as string,motivo.Text))dialogo.DialogResult=true;
                    else informe.Text="La orden ya tiene esa clasificación o se modificó. Vuelve a consultar el folio.";
                }catch(Exception ex){informe.Text=ex.GetBaseException().Message;}
            };
            dialogo.Content=panel;
            return dialogo.ShowDialog()==true;
        }

        public sealed class Cambio
        {
            public string Usuario{get;set;} public DateTime Fecha{get;set;}
            public string Anterior{get;set;} public string Nuevo{get;set;} public string Motivo{get;set;}
        }
    }
}