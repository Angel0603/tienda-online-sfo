namespace tienda_backend.Models
{
    public enum EstadoPedido
    {
        Pendiente,
        Confirmado,
        EnCamino,
        Entregado,
        Cancelado
    }

    public class Pedido
    {
        public Guid Id { get; set; }
        public Guid VendedorId { get; set; }
        public Guid ClienteId { get; set; }
        public Guid? OpcionEntregaId { get; set; }
        public string? FechaRecogida { get; set; } // solo si se elige recoger en tienda
        public OpcionEntrega? OpcionEntrega { get; set; }
        public EstadoPedido Estado { get; set; } = EstadoPedido.Pendiente;
        public string DireccionEntrega { get; set; } = string.Empty;
        /// <summary>
        /// Cómo encontrar el domicilio: "casa azul con portón negro", "frente
        /// al Oxxo". Null cuando no aplica o el cliente no dio ninguna.
        ///
        /// Va aparte de DireccionEntrega porque se reutiliza: al siguiente
        /// pedido el bot ofrece las dos y el cliente no vuelve a escribirlas.
        /// </summary>
        public string? Referencia { get; set; }

        /// <summary>
        /// El punto exacto de la entrega, cuando el cliente lo compartió.
        ///
        /// Se guardan en columnas y no dentro del texto de la dirección: así el
        /// panel sabe si hay punto sin tener que buscarle un enlace adentro, y
        /// el texto puede volver a ser legible. Null en los pedidos donde el
        /// cliente escribió su dirección en palabras.
        /// </summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        /// <summary>
        /// True si el cliente ya corrigió sus datos de entrega desde la
        /// consulta pública.
        ///
        /// Se permite una vez y no más: cada cambio obliga al vendedor a
        /// revisar un pedido que ya tenía anotado, y un domicilio que se mueve
        /// tres veces deja de ser un dato y pasa a ser un problema. A partir de
        /// la segunda, la conversación va por WhatsApp, donde hay alguien que
        /// puede preguntar por qué.
        /// </summary>
        public bool EntregaEditada { get; set; }

        /// <summary>
        /// Código de 10 caracteres que abre este pedido en la consulta pública,
        /// sin teclear nada. Va en el enlace que el bot le manda al cliente.
        ///
        /// Existe porque el número de pedido es correlativo y los últimos
        /// cuatro dígitos del teléfono son diez mil combinaciones: adivinar un
        /// pedido ajeno era cuestión de tiempo, y desde que se puede cambiar la
        /// dirección de entrega, eso significa poder desviar una entrega.
        ///
        /// Null en los pedidos anteriores a este campo: esos siguen abriéndose
        /// con número y dígitos, que es solo de lectura.
        /// </summary>
        public string? CodigoConsulta { get; set; }

        /// <summary>
        /// Intentos fallidos de abrir este pedido con número y dígitos, y hasta
        /// cuándo está bloqueado.
        ///
        /// El límite por IP se rodea cambiando de red; este cuenta por pedido,
        /// así que pone un techo a los intentos totales venga de donde venga.
        /// </summary>
        public int IntentosConsulta { get; set; }
        public DateTime? ConsultaBloqueadaHasta { get; set; }

        public string? NumeroAlterno { get; set; } // teléfono alterno (10 dígitos), opcional
        public decimal Total { get; set; }
        public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
        public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;
        public int NumeroPedido { get; set; }

        // Navegación
        public Vendedor Vendedor { get; set; } = null!;
        public Cliente Cliente { get; set; } = null!;
        public ICollection<ItemPedido> Items { get; set; } = new List<ItemPedido>();
        public ICollection<AvisoPedido> Avisos { get; set; } = new List<AvisoPedido>();
    }
}