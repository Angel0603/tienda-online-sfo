namespace tienda_backend.Models
{
    /// <summary>
    /// Un número al que este vendedor dejó de atender.
    ///
    /// Es por vendedor y no global: que alguien moleste a una tienda no lo
    /// convierte en indeseable para las demás, y un bloqueo global sería un
    /// poder que ningún vendedor debería tener sobre los otros.
    ///
    /// Se guarda el teléfono y no el id del cliente porque el bloqueo tiene que
    /// funcionar desde el primer mensaje, antes de que exista una fila de
    /// cliente, y porque el número es lo que no cambia.
    ///
    /// Es la válvula de escape de los límites automáticos: ninguna regla le va
    /// a atinar a todo, y el vendedor sí sabe quién lo está molestando.
    /// </summary>
    public class ClienteBloqueado
    {
        public Guid Id { get; set; }

        public Guid VendedorId { get; set; }

        /// <summary>El WhatsApp del cliente, en el mismo formato en que llega del bot.</summary>
        public string Telefono { get; set; } = string.Empty;

        /// <summary>Para qué lo bloqueó, en sus palabras. Opcional.</summary>
        public string? Motivo { get; set; }

        /// <summary>Nombre con el que pidió, para reconocerlo en la lista.</summary>
        public string? Nombre { get; set; }

        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

        public Vendedor Vendedor { get; set; } = null!;
    }
}
