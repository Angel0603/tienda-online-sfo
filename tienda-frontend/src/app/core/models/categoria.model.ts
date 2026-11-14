export interface Categoria {
  id: string;
  nombre: string;
  slug: string;
  descripcion: string;
  /** null = categoría principal. Con valor = subcategoría. */
  categoriaPadreId: string | null;
  orden: number;
  activa: boolean;
  /** Solo viene lleno al pedir el árbol. */
  subcategorias?: Categoria[];
}

/**
 * Una categoría lista para mostrar en el buscador o en las etiquetas del
 * formulario, con el nombre de su principal ya resuelto.
 *
 * Hace falta porque hay nombres que se repiten en ramas distintas: "Ropa
 * Deportiva" está en Deportes y en Ropa, y "Herramientas Industriales" en
 * Herramientas y en Industrias. Sin la ruta, el vendedor no puede distinguirlas.
 */
export interface CategoriaConRuta {
  id: string;
  nombre: string;
  /** Nombre de la principal, o cadena vacía si esta ya lo es. */
  padre: string;
  /** Id de la principal, o el suyo propio si ya es principal. */
  padreId: string;
  /** "Herramientas › Herramientas Eléctricas" */
  ruta: string;
  esPrincipal: boolean;
}
