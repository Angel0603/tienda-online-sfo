export type TipoEntrega = 'Domicilio' | 'RecogerEnTienda';

export interface OpcionEntrega {
  id: string;
  nombre: string;
  descripcion: string;
  tipo: TipoEntrega;
  activa: boolean;
}