using System;
using System.Collections.Generic;
using System.Text;

namespace GatoLongPolling.Models
{
    public class Sala
    {
        public string? NombreJug1 { get; set; }
        public string? NombreJug2 { get; set; }
        public string? IdJugador1 { get; set; }
        public string? IdJugador2 { get; set; }

        public Gato Gato { get; set; } = new();

        public  int Numero { get; set; }

        public bool EstaLlena => IdJugador2 != null && IdJugador1 != null;
    }
}
