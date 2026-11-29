using System.ComponentModel.DataAnnotations;

namespace tienda_backend.DTOs
{
    public class PedidoResponse
    {
        public Guid Id { get; set; }
        public string ClienteNombre { get; set; } = string.Empty;
        public string ClienteTelefono { get; set; } = string.Empty;

        /// <summary>
        /// True si este vendedor dejó de atender a ese número.
        ///
        /// Viaja en cada pedido y no en una lista aparte para que el panel no
        /// tenga que cruzar dos respuestas: así todas las tarjetas del mismo
        /// cliente se ven bloqueadas, no solo aquella donde se hizo clic.
        /// </summary>
        public bool ClienteBloqueado { get; set; }
        public Guid? OpcionEntregaId { get; set; }
        public string? NombreOpcionEntrega { get; set; }

        /// <summary>
        /// "Domicilio" o "RecogerEnTienda". Vacío en pedidos viejos sin opción.
        ///
        /// Va explícito y no se deduce de si hay fecha de recogida: esa
        /// correlación se cumple hoy, pero es una coincidencia del flujo, no
        /// una regla, y el día que alguien agende una entrega a domicilio
        /// dejaría de valer sin que nada avise.
        /// </summary>
        public string TipoEntrega { get; set; } = string.Empty;
        public string? FechaRecogida { get; set; }
        public string DireccionEntrega { get; set; } = string.Empty;

        /// <summary>Cómo encontrar el domicilio. Null si no dio ninguna.</summary>
        public string? Referencia { get; set; }

        /// <summary>El punto exacto, si el cliente lo compartió. Null si no.</summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        /// <summary>True si el cliente ya usó su único cambio de entrega.</summary>
        public bool EntregaEditada { get; set; }

        /// <summary>
        /// El código del enlace de consulta. Solo se devuelve a quien ya lo
        /// tenía: entrar con número y dígitos no lo entrega, o adivinar cuatro
        /// dígitos valdría por conocer el código.
        /// </summary>
        public string? CodigoConsulta { get; set; }

        public string Estado { get; set; } = string.Empty;
        public decimal Total { get; set; }
        public DateTime CreadoEn { get; set; }
        public List<ItemPedidoResponse> Items { get; set; } = new();
        public int NumeroPedido { get; set; }
        public string? NumeroAlterno { get; set; }
        public List<AvisoResponse> Avisos { get; set; } = new();
    }

    public class ItemPedidoResponse
    {
        public Guid Id { get; set; }
        public Guid ProductoId { get; set; }
        public string NombreProducto { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public string TipoPrecio { get; set; } = string.Empty;
    }

    public class CrearPedidoRequest
    {
        public string ClienteTelefono { get; set; } = string.Empty;
        public string ClienteNombre { get; set; } = string.Empty;
        public Guid? OpcionEntregaId { get; set; }
        public string? FechaRecogida { get; set; }
        public string DireccionEntrega { get; set; } = string.Empty;
        public string? Referencia { get; set; }
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }
        public string? NumeroAlterno { get; set; }
        public Guid VendedorId { get; set; }
        public List<ItemPedidoRequest> Items { get; set; } = new();
    }

    public class ItemPedidoRequest
    {
        public Guid ProductoId { get; set; }
        public int Cantidad { get; set; }
    }

    /// <summary>
    /// Lo que el bot le ofrece al cliente que ya pidió a domicilio con este
    /// vendedor: su última dirección y su referencia, para no volver a pedirlas.
    /// </summary>
    public class UltimaEntregaResponse
    {
        public string Direccion { get; set; } = string.Empty;
        public string? Referencia { get; set; }

        /// <summary>El punto de la vez pasada, para volver a mandar la tarjeta.</summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }

        /// <summary>
        /// Su número alterno más reciente, de cualquier pedido: a diferencia de
        /// la dirección, sirve igual si la vez pasada pasó a recoger.
        /// </summary>
        public string? NumeroAlterno { get; set; }
    }

    /// <summary>
    /// Lo que el cliente puede corregir de su propia entrega desde la consulta
    /// pública, mientras el pedido no haya salido.
    ///
    /// Un campo en null es "no lo toques"; uno en cadena vacía es "bórralo".
    /// Hacen falta los dos: el formulario manda solo lo que aplica según el
    /// tipo de entrega, y un alterno vacío tiene que poder quitarse.
    /// </summary>
    public class CambiarEntregaRequest
    {
        /// <summary>
        /// Un enlace de Google Maps, Apple Maps o Waze con el punto marcado.
        ///
        /// Aquí no se acepta una dirección escrita a mano: es el destino de una
        /// entrega, y un texto que nadie puede comprobar manda al repartidor a
        /// buscar una calle que quizá no existe. Lo que el cliente quiera decir
        /// con palabras va en la referencia, que acompaña al punto en vez de
        /// sustituirlo.
        /// </summary>
        public string? EnlaceMapa { get; set; }

        public string? Referencia { get; set; }
        public string? NumeroAlterno { get; set; }

        /// <summary>
        /// El punto que dio el navegador al tocar "usar mi ubicación actual".
        ///
        /// Es lo más preciso que puede mandar el cliente, y en un municipio sin
        /// nomenclatura vale más que cualquier texto. Si no viene, y la
        /// dirección trae un enlace de mapa, el backend lo resuelve.
        /// </summary>
        public double? Latitud { get; set; }
        public double? Longitud { get; set; }
    }

    public class ActualizarEstadoRequest
    {
        public string Estado { get; set; } = string.Empty;
    }

    public class CrearAvisoRequest
    {
        public string Mensaje { get; set; } = string.Empty;
    }

    public class AvisoResponse
    {
        public Guid Id { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public bool EnviadoWhatsapp { get; set; }
        public DateTime CreadoEn { get; set; }
    }

    /// <summary>Un número que este vendedor dejó de atender.</summary>
    public class ClienteBloqueadoResponse
    {
        public string Telefono { get; set; } = string.Empty;
        public string? Nombre { get; set; }
        public string? Motivo { get; set; }
        public DateTime CreadoEn { get; set; }
    }

    public class BloquearClienteRequest
    {
        /// <summary>Para qué lo bloqueó, en sus palabras. Opcional.</summary>
        [MaxLength(300)]
        public string? Motivo { get; set; }
    }
}
