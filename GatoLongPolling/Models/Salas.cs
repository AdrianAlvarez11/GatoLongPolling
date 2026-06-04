using System;
using System.Collections.Generic;
using System.Text;

namespace GatoLongPolling.Models
{
    public class Salas
    {
        public List<Sala> SalasDisponibles { get; set; } = new();

        public Sala? SolicitarSala(string id)
        {
            var existente = SalasDisponibles.FirstOrDefault(x => x.IdJugador1 == id || x.IdJugador2 == id);
            
            return existente;
            
        }
        public Sala SolicitarSala(string nombre, string id)
        {
            //primero verificar si ya tiene sala
            var existente = SalasDisponibles.FirstOrDefault(x=>x.IdJugador1 == id || x.IdJugador2==id);
            if (existente!=null)
            {
                return existente;
            }

            var salaabierta = SalasDisponibles.FirstOrDefault(x=>x.IdJugador1==null || x.IdJugador2 == null);

            if (salaabierta == null)
            {
               var nueva = new Sala();
                nueva.Numero = SalasDisponibles.Count == 0 ? 1 : SalasDisponibles.Max(x => x.Numero) + 1;
                nueva.IdJugador1 = id;
                nueva.NombreJug1 = nombre;
                SalasDisponibles.Add(nueva);
                return nueva;

            }
            else
            {
                salaabierta.IdJugador2 = id;
                salaabierta.NombreJug2 = nombre;
                return salaabierta;
            }


        }
    }
}
