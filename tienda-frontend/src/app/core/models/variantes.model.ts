export interface Atributo {
  nombre: string;
  valor: string;
}

/**
 * Una presentación del producto: un color, una talla, una medida.
 *
 * En la base de datos cada una es un producto con su precio, su inventario y su
 * foto. Aquí se ven juntas porque el vendedor las captura en una sola pantalla.
 */
export interface Variante {
  /** Null si es nueva. Con id, se actualiza la que ya existe. */
  id?: string | null;

  atributos: Atributo[];

  /**
   * Las fotos de esta presentación, en orden. La primera es la principal: es
   * la que se ve en el catálogo, en el carrito y en el chat del bot.
   */
  imagenes: string[];

  /** Se mantiene por compatibilidad; el backend la toma de imagenes[0]. */
  imagenUrl: string;

  /**
   * True si a estas fotos se les quitó el fondo.
   *
   * Solo cambia cómo las pinta la tienda: un recorte sobre blanco se ve
   * flotando. Se marca solo al usar "Quitar fondo"; al editar un producto
   * viejo, las fotos ya vienen de Cloudinary y el valor guardado es lo único
   * que hay, así que la pantalla deja corregirlo a mano.
   */
  sinFondo: boolean;
  precioMenudeo: number;
  precioMayoreo: number;
  cantidadMayoreo: number;
  disponible: boolean;
  existencias?: number | null;
  descripcion: string;
}

/** Un producto con todas sus presentaciones, tal como se captura y se guarda. */
export interface ProductoConVariantes {
  grupoId?: string | null;
  nombre: string;
  descripcion: string;
  categoriaIds: string[];
  variantes: Variante[];
}

/** Un grupo en la lista del vendedor. */
export interface GrupoProducto {
  id: string;
  nombre: string;
  descripcion: string;
  totalPresentaciones: number;
}

export function varianteVacia(): Variante {
  return {
    id: null,
    atributos: [],
    imagenes: [],
    imagenUrl: '',
    precioMenudeo: 0,
    precioMayoreo: 0,
    cantidadMayoreo: 0,
    disponible: true,
    sinFondo: false,
    // Null y no 0: null es "no llevo inventario", 0 es "se acabó"
    existencias: null,
    descripcion: ''
  };
}
