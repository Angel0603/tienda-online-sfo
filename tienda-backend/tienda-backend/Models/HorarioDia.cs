using System.Text.Json;
using System.Text.Json.Serialization;

namespace tienda_backend.Models
{
    /// <summary>
    /// El horario de un día. No es una entidad: los siete días se guardan como
    /// JSON en una columna de Vendedor, porque siempre se leen y escriben juntos
    /// y nunca hace falta consultarlos por separado.
    /// </summary>
    public class HorarioDia
    {
        /// <summary>0 = domingo, 6 = sábado, igual que DayOfWeek de .NET.</summary>
        public int Dia { get; set; }

        /// <summary>Apagado = ese día no se atiende.</summary>
        public bool Abierto { get; set; }

        /// <summary>Formato "HH:mm". Vacío si está cerrado.</summary>
        public string Abre { get; set; } = string.Empty;
        public string Cierra { get; set; } = string.Empty;

        /// <summary>
        /// Lo que el bot le dice al cliente ese día, en palabras del vendedor:
        /// "abrimos mañana a las 9", "tuvimos una salida", "solo entregas".
        ///
        /// Vale tanto para un día cerrado como para matizar uno abierto
        /// ("cerramos de 2 a 4"). Sin esto, el bot solo podría decir "cerrado",
        /// que deja al cliente sin saber cuándo volver.
        /// </summary>
        public string Aviso { get; set; } = string.Empty;
    }

    /// <summary>
    /// Lee y escribe la lista de horarios. Vive aquí para que el controlador, el
    /// bot y la pantalla del vendedor usen todos el mismo formato.
    /// </summary>
    public static class Horarios
    {
        private static readonly JsonSerializerOptions Opciones = new()
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never
        };

        public static readonly string[] NombresDia =
        {
            "Domingo", "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado"
        };

        /// <summary>Siete días cerrados: lo que ve un vendedor nuevo.</summary>
        public static List<HorarioDia> Vacios() =>
            Enumerable.Range(0, 7)
                .Select(d => new HorarioDia { Dia = d, Abierto = false })
                .ToList();

        public static List<HorarioDia> Leer(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return Vacios();

            try
            {
                var leidos = JsonSerializer.Deserialize<List<HorarioDia>>(json, Opciones);
                if (leidos == null || leidos.Count == 0) return Vacios();

                // Se normaliza a siete días en orden: si el JSON viene incompleto
                // o desordenado, el resto del sistema no tiene que preocuparse.
                return Enumerable.Range(0, 7)
                    .Select(d => leidos.FirstOrDefault(h => h.Dia == d)
                                 ?? new HorarioDia { Dia = d, Abierto = false })
                    .ToList();
            }
            catch (JsonException)
            {
                return Vacios();
            }
        }

        public static string Escribir(List<HorarioDia> horarios) =>
            JsonSerializer.Serialize(horarios, Opciones);
    }
}
