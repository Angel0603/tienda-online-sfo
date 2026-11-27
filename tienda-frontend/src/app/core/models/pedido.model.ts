export type EstadoPedido = 'pendiente' | 'confirmado' | 'en_camino' | 'entregado' | 'cancelado';

export interface ItemPedido {
  id: string;
  productoId: string;
  nombreProducto: string;
  cantidad: number;
  precioUnitario: number;
  tipoPrecio: 'menudeo' | 'mayoreo';
}

export interface Pedido {
  id: string;
  numeroPedido: number;
  clienteNombre: string;
  clienteTelefono: string;
  direccionEntrega: string;

  /** Cómo encontrar el domicilio. Vacío si el cliente no dio ninguna. */
  referencia?: string;

  /**
   * El punto exacto de la entrega, cuando el cliente lo compartió.
   *
   * Null en los pedidos donde escribió su dirección en palabras. Con punto, el
   * mapa cae exacto; sin él solo se puede buscar el texto, que en un municipio
   * sin nomenclatura acierta poco.
   */
  latitud?: number | null;
  longitud?: number | null;

  estado: EstadoPedido;
  items: ItemPedido[];
  total: number;
  creadoEn: Date;
  nombreOpcionEntrega?: string;
  fechaRecogida?: string;
  numeroAlterno?: string;
  avisos?: Aviso[];
}

export interface Aviso {
  id: string;
  mensaje: string;
  enviadoWhatsapp: boolean;
  creadoEn: Date;
}