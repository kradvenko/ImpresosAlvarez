using System;
using System.Collections.Generic;


namespace ImpresosAlvarez
{
    internal sealed class SemaforoEntrega
    {
        internal readonly int Orden;
        internal readonly string Texto;
        internal readonly string Color;
        private SemaforoEntrega(int orden,string texto,string color){Orden=orden;Texto=texto;Color=color;}

        internal static int? Restantes(DateTime? fecha,ISet<DateTime> feriados=null)
        {
            if(!fecha.HasValue)return null;
            var hoy=DateTime.Today;
            int diferencia=(fecha.Value.Date-hoy).Days;
            if(diferencia<=0)return diferencia;
            int dias=diferencia/7*5;
            for(int i=diferencia/7*7+1;i<=diferencia;i++)
                if(hoy.AddDays(i).DayOfWeek!=DayOfWeek.Saturday&&hoy.AddDays(i).DayOfWeek!=DayOfWeek.Sunday)dias++;
            if(feriados!=null)
                foreach(var dia in feriados)
                    if(dia>hoy && dia<=fecha.Value.Date && dia.DayOfWeek!=DayOfWeek.Saturday && dia.DayOfWeek!=DayOfWeek.Sunday)dias--;
            return dias;
        }

        internal static SemaforoEntrega Calcular(DateTime? fecha,bool terminada,int umbral=2,ISet<DateTime> feriados=null)
        {
            if (terminada) return new SemaforoEntrega(5,"Terminada","#306080");
            if (!fecha.HasValue) return new SemaforoEntrega(4,"Sin fecha","#586477");
            var hoy=DateTime.Today;
            if (fecha.Value.Date<hoy) return new SemaforoEntrega(0,"Vencida","#B42335");
            if (fecha.Value.Date==hoy) return new SemaforoEntrega(1,"Hoy","#B34F00");
            int dias=Restantes(fecha,feriados).Value;
            return new SemaforoEntrega(dias<=umbral?2:3,dias.ToString()+" d háb.",dias<=umbral?"#8A5D00":"#16714F");
        }
    }
}