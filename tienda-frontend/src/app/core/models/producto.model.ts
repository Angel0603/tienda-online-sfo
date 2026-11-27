import { Categoria } from './categoria.model';
import { Atributo } from './variantes.model';

export interface Producto {
  id: string;
  nombre: string;
  descripcion: string;
  imagenUrl: string;

  /**
   * Todas las fotos de esta presentación, empezando por la principal.
   *
   * La galería del detalle muestra estas. El catálogo y el carrito usan
   * imagenUrl, que es la primera de la lista.
   */
  imagenes?: string[];

  /**
   * True si a las fotos se les quitó el fondo.
   *
   * Solo cambia cómo se pintan: un recorte sobre blanco se ve flotando, y con
   * un fondo tenue detrás el objeto se ve asentado. No se puede deducir de la
   * imagen, así que viene marcado desde que el vendedor la subió.
   */
  sinFondo?: boolean;

  precioMenudeo: number;
  precioMayoreo: number;
  cantidadMayoreo: number;
  disponible: boolean;

  /**
   * Piezas en existencia, o null si este producto no lleva inventario.
   *
   * Null es lo normal: el vendedor marca a mano con `disponible` cuando algo
   * se acaba. Con un número, el sistema lo descuenta al hacerse el pedido, lo
   * devuelve si se cancela, y marca el producto como agotado al llegar a cero.
   */
  existencias?: number | null;

  /** Grupo al que pertenece, o null si se vende en una sola presentación. */
  grupoId?: string | null;

  /**
   * Lo que distingue a esta presentación: Color = Rojo, Talla = M.
   *
   * Viene vacío en un producto que se vende en una sola presentación.
   */
  atributos?: Atributo[];

  /** "Rojo · M", los mismos valores en un renglón. */
  resumenAtributos?: string;
  vendedorId: string;
  categorias: Categoria[];
}