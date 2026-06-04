using GatoLongPolling.Models;
using GatoLongPolling.Models.DTOs;
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace GatoLongPolling.Services
{
    public class GatoService
    {
        private HttpListener servidor;
        private bool activo;
        Salas salas = new();

        public event Action<string>? OnLog;

        public GatoService()
        {
            servidor = new HttpListener();
            string url = $"http://localhost:8080/gato/";
            servidor.Prefixes.Add(url);
        }

        public void Iniciar()
        {
            servidor.Start();
            activo = true;

            Thread hiloPrincipal = new Thread(EscucharPeticiones)
            {
                IsBackground = true
            };
            hiloPrincipal.Start();

            OnLog?.Invoke($"Servidor iniciado");
        }

        private void EscucharPeticiones()
        {
            while (activo)
            {
                try
                {
                    var context = servidor.GetContext();

                    Thread hiloPeticion = new Thread(() => ProcesarPeticion(context))
                    {
                        IsBackground = true,
                    };
                    hiloPeticion.Start();
                }
                catch (HttpListenerException ex)
                {
                    OnLog?.Invoke($"Error: {ex.Message}");
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"Error inesperado: {ex.Message}");
                }
            }
        }

        private void ProcesarPeticion(HttpListenerContext context)
        {
            var request = context.Request;
            var response = context.Response;

            try
            {
                if (request.HttpMethod == "GET" && request.RawUrl == "/gato/")
                {
                    ServirArchivo(response, "index.html", "text/html");
                }
                else if(request.HttpMethod=="GET" && request.Url.AbsolutePath == "/gato/esperarTurno")
                {
                    //obtener id
                    //buscar la sala
                    //esperar hasta que sea su turno
                    //regresar el tablero

                    var id = request.QueryString["id"];

                    if(id == null)
                    {
                        response.StatusCode = 400;
                    }
                    else
                    {
                        var sala = salas.SolicitarSala(id);
                        if(sala == null)
                        {
                            response.StatusCode = 404;
                        }
                        else
                        {
                            while(sala.Gato.Terminado==false && id!= (sala.Gato.Turno == "X" ? sala.IdJugador1 : sala.IdJugador2))
                            {
                                Thread.Sleep(500);
                            }

                            RegresarTablero(response, sala);

                            if (sala.Gato.Terminado)
                            {
                                salas.SalasDisponibles.Remove(sala);
                            }
                        }
                    }





                }
                else if (request.HttpMethod == "POST" && request.RawUrl == "/gato/jugar")
                {
                    byte[] buffer = new byte[request.ContentLength64];
                    request.InputStream.ReadExactly(buffer, 0, buffer.Length);
                    var json = Encoding.UTF8.GetString(buffer);
                    var jugada = JsonSerializer.Deserialize<JugadaDTO>(json);

                    if (jugada == null)
                    {
                        response.StatusCode = 400;//bad request
                    }
                    else
                    {
                        Sala? sala = salas.SolicitarSala(jugada.Id);
                        if (sala == null)
                        {
                            response.StatusCode = 404;
                        }
                        else
                        {
                            var simbolo = sala.IdJugador1 == jugada.Id ? "X" : "O";
                            if(sala.Gato.HacerMovimiento(simbolo, jugada.Posicion))
                            {
                                RegresarTablero(response, sala);
                            }
                            else
                            {
                                response.StatusCode = 400;
                            }


                        }
                    }

                }
                else if (request.HttpMethod == "POST" && request.RawUrl == "/gato/registrar")
                {
                    byte[] buffer = new byte[request.ContentLength64];
                    request.InputStream.ReadExactly(buffer,0,buffer.Length);
                    var json = Encoding.UTF8.GetString(buffer);
                    var usuario = JsonSerializer.Deserialize<RegistrarDTO>(json);

                    if (usuario == null)
                    {
                        response.StatusCode = 400;//bad request
                    }
                    else
                    {
                        var sala = salas.SolicitarSala(usuario.Nombre??"", usuario.Id??"");

                        if (sala.EstaLlena)
                        {
                            RegresarTablero(response, sala);
                        }
                        else
                        {
                            //Long polling, no responder hasta que este llena

                            while (!sala.EstaLlena)
                            {
                                Thread.Sleep(500);
                            }
                            RegresarTablero(response, sala);
                        }
                    }

                    
                    
                }
                else
                {
                    response.StatusCode = 404;
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"Error: {ex.Message}");
                response.StatusCode = 500;
            }
            finally
            {
                response.Close();
            }
        }

        private void RegresarTablero(HttpListenerResponse response, Sala sala)
        {
            lock (sala.Gato)
            {


                TableroDTO tablero = new TableroDTO()
                {
                    IdTurno = sala.Gato.Turno == "X" ? sala.IdJugador1 : sala.IdJugador2,
                    Tablero = sala.Gato.Tablero,
                    MensajeInferior = "Turno de " + sala.Gato.Turno == "X" ? sala.NombreJug1 : sala.NombreJug2,
                    MensajeSuperior = $"Sala {sala.Numero}<br>{sala.NombreJug1} vs {sala.NombreJug2}"
                };

                if (sala.Gato.Terminado)
                {
                    tablero.IdTurno = "";
                    tablero.Terminado = true;
                    tablero.MensajeSuperior = $"Sala #{sala.Numero}<br>juego terminado";
                    tablero.MensajeInferior = sala.Gato.Ganador == "empate" ? "Los jugadores empataron" :
                        sala.Gato.Ganador == "X" ? $"{sala.NombreJug1} gano el juego" : $"{sala.NombreJug2} gano el juego";
                }

                var json = JsonSerializer.Serialize(tablero);
                byte[] buffer = Encoding.UTF8.GetBytes(json);
                response.ContentLength64 = buffer.Length;
                response.ContentType = "application/json";
                response.OutputStream.Write(buffer, 0, buffer.Length);
            }
        }

        private void ServirArchivo(HttpListenerResponse response, string nombreArchivo, string contentType)
        {
            string ruta = Path.Combine("Assets", nombreArchivo);

            if (File.Exists(ruta))
            {
                byte[] buffer = File.ReadAllBytes(ruta);
                response.ContentLength64 = buffer.Length;
                response.ContentType = contentType;
                response.OutputStream.Write(buffer, 0, buffer.Length);
                response.StatusCode = 200;
            }
            else
            {
                response.StatusCode = 404;
            }
        }

        public void Detener()
        {
            activo = false;
            servidor.Stop();
            OnLog?.Invoke("Servidor detenido");
        }

    }
}