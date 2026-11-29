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

  /** True si este vendedor dejó de atender a ese número. */
  clienteBloqueado: boolean;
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

  /** 'Domicilio' | 'RecogerEnTienda'. Vacío en pedidos viejos sin opción. */
  tipoEntrega?: string;

  /** True si el cliente ya usó su único cambio de datos de entrega. */
  entregaEditada?: boolean;

  /**
   * El código del enlace. Solo llega si se entró por él: quien consulta con
   * número y dígitos no lo recibe, y por eso no puede cambiar nada.
   */
  codigoConsulta?: string | null;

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

/** Un número al que el vendedor dejó de atender. */
export interface ClienteBloqueado {
  telefono: string;
  nombre: string | null;
  motivo: string | null;
  creadoEn: string;
}
