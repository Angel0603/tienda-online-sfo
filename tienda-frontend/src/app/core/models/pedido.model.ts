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