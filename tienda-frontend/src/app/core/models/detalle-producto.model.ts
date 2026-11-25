import { Producto } from './producto.model';

/** Un selector de la página de detalle: Color → Rojo, Azul, Negro. */
export interface OpcionGrupo {
  nombre: string;
  valores: string[];
}

/**
 * Lo que la página de detalle recibe del backend.
 *
 * Trae el producto que se está viendo y sus hermanos: los mismos audífonos en
 * otros colores. Cada hermano es un producto completo, con su precio, su foto
 * y su inventario, porque así se guardan.
 */
export interface DetalleProducto {
  producto: Producto;

  grupoId: string | null;
  grupoNombre: string;
  grupoDescripcion: string;

  /** Todas las presentaciones, incluida la que se está viendo. */
  presentaciones: Producto[];

  /** Los selectores, ya armados por el backend a partir de los atributos. */
  opciones: OpcionGrupo[];
}
