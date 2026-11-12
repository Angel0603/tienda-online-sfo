import { Categoria } from './categoria.model';

export interface Producto {
  id: string;
  nombre: string;
  descripcion: string;
  imagenUrl: string;
  precioMenudeo: number;
  precioMayoreo: number;
  cantidadMayoreo: number;
  disponible: boolean;
  vendedorId: string;
  categorias: Categoria[];
}