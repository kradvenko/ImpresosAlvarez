using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows;
using System.Text.RegularExpressions;

namespace ImpresosAlvarez
{
    internal static class FormatoOrden
    {
        static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("en-US");
        internal static string Dinero(double? valor) => valor?.ToString("N2", Cultura) ?? "";
        internal static string Unidades(int? valor) => valor?.ToString("N0", Cultura) ?? "";

        internal static bool Cantidad(string texto, out int valor) =>
            int.TryParse(texto, NumberStyles.AllowThousands, Cultura, out valor) &&
            Regex.IsMatch(texto, @"^(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)$");

        static bool Importe(string texto, out decimal valor) =>
            decimal.TryParse(texto, NumberStyles.AllowThousands | NumberStyles.AllowDecimalPoint, Cultura, out valor)
            && Regex.IsMatch(texto, @"^(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)(?:\.[0-9]{0,2})?$|^\.[0-9]{1,2}$");

        internal static void Preparar(TextBox cantidad, params TextBox[] importes)
        {
            Agrupar(cantidad);
            cantidad.LostKeyboardFocus += (s,e) => {
                if (Cantidad(cantidad.Text,out var n)) cantidad.Text=Unidades(n);
            };
            foreach(var campo in importes)
            {
                Agrupar(campo);
                campo.LostKeyboardFocus += (s,e) => {
                    if (Importe(campo.Text,out var n)) campo.Text=n.ToString("N2",Cultura);
                };
            }
        }

        // Solo mientras se escribe. No altera el texto pegado, la selección ni la parte decimal.
        static void Agrupar(TextBox campo)
        {
            campo.GotKeyboardFocus += (s,e) =>
            {
                // Editar cifras sin separadores evita dejar una coma suelta al borrar.
                if (!campo.Text.Contains(",")) return;
                var inicio=campo.SelectionStart;
                var fin=inicio+campo.SelectionLength;
                var texto=campo.Text;
                if(!Importe(texto,out _))return;
                campo.Text=texto.Replace(",","");
                int posicion=texto.Substring(0,inicio).Replace(",","").Length;
                campo.Select(posicion,texto.Substring(inicio,fin-inicio).Replace(",","").Length);
            };
            campo.PreviewTextInput += (s,e) =>
            {
                if (campo.SelectionLength!=0 || campo.CaretIndex!=campo.Text.Length ||
                    e.Text.Length!=1 || !char.IsDigit(e.Text[0]) || campo.Text.Contains(".")) return;
                if (campo.Text.Contains(",") && !Importe(campo.Text,out _)) return;
                string digitos=campo.Text.Replace(",","")+e.Text;
                if (digitos.Length<4 || digitos.StartsWith("0") || !decimal.TryParse(digitos,out var n)) return;
                campo.Text=n.ToString("N0",Cultura);
                campo.CaretIndex=campo.Text.Length;
                e.Handled=true;
            };
        }

        internal static bool Validar(params TextBox[] importes)
        {
            foreach(var campo in importes)
            {
                if (campo.Text.Length==0) continue;
                if (!Importe(campo.Text,out var n))
                {
                    MessageBox.Show("Revisa el importe. Ejemplo: 15,500.50");
                    campo.Focus();
                    return false;
                }
                campo.Text=n.ToString("N2",Cultura);
            }
            return true;
        }

        internal static double? Leer(TextBox campo, double? anterior = null)
        {
            if (anterior.HasValue && Dinero(anterior)==campo.Text) return anterior;
            if (!Importe(campo.Text,out var n)) throw new FormatException("Revisa el importe.");
            return (double)n;
        }
    }
}