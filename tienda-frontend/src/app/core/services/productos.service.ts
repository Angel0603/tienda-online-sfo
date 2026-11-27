import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Producto } from '../models/producto.model';
import { DetalleProducto } from '../models/detalle-producto.model';
import { environment } from '../../../environments/environment';

/** Un producto como lo muestra el buscador mientras se escribe. */
export interface SugerenciaProducto {
  id: string;
  nombre: string;
  imagenUrl: string;
  precioMenudeo: number;
  resumenAtributos: string;
}

export interface Sugerencias {
  productos: SugerenciaProducto[];

  /** Lo que probablemente quiso escribir, cuando no hubo resultados. */
  sugerencia: string | null;
}

export interface ProductosPaginados {
  total: number;
  pagina: number;
  porPagina: number;
  totalPaginas: number;
  datos: Producto[];
}

@Injectable({
  providedIn: 'root'
})
export class ProductosService {
  private apiUrl = `${environment.apiUrl}/productos`;

  constructor(private http: HttpClient) {}

  /**
   * Catálogo público. Los dos filtros son opcionales y se combinan.
   *
   * Con vendedorId el backend devuelve solo los productos de ese vendedor; es lo
   * mismo que usa el bot para no cotizar catálogos ajenos.
   */
  getAll(
    pagina = 1,
    porPagina = 20,
    categoriaId?: string,
    vendedorId?: string,
    busqueda?: string
  ): Observable<ProductosPaginados> {
    let params = new HttpParams()
      .set('pagina', pagina)
      .set('porPagina', porPagina);

    if (categoriaId) params = params.set('categoriaId', categoriaId);
    if (vendedorId) params = params.set('vendedorId', vendedorId);
    if (busqueda) params = params.set('busqueda', busqueda);

    return this.http.get<ProductosPaginados>(this.apiUrl, { params });
  }

  /**
   * Lo que se muestra debajo del buscador mientras el cliente escribe.
   *
   * Pocos productos y, si no hubo ninguno, la corrección de lo que escribió.
   */
  getSugerencias(q: string, vendedorId?: string): Observable<Sugerencias> {
    let params = new HttpParams().set('q', q);
    if (vendedorId) params = params.set('vendedorId', vendedorId);

    return this.http.get<Sugerencias>(`${this.apiUrl}/sugerencias`, { params });
  }

  getById(id: string): Observable<Producto> {
    return this.http.get<Producto>(`${this.apiUrl}/${id}`);
  }

  /**
   * El producto con sus hermanos de grupo y las opciones para cambiar entre
   * ellos: es lo que necesita la página de detalle.
   *
   * Va en una sola petición en lugar de pedir el producto y luego sus
   * presentaciones: así la pantalla no se dibuja dos veces.
   */
  getDetalle(id: string): Observable<DetalleProducto> {
    return this.http.get<DetalleProducto>(`${this.apiUrl}/${id}/detalle`);
  }

  getByVendedor(vendedorId: string, pagina = 1, porPagina = 20, categoriaId?: string): Observable<ProductosPaginados> {
    let params = new HttpParams()
      .set('pagina', pagina)
      .set('porPagina', porPagina);

    if (categoriaId) params = params.set('categoriaId', categoriaId);

    return this.http.get<ProductosPaginados>(`${this.apiUrl}/vendedor/${vendedorId}`, { params });
  }

  create(producto: Partial<Producto> & { categoriaIds?: string[] }): Observable<Producto> {
    return this.http.post<Producto>(this.apiUrl, producto);
  }

  update(id: string, producto: Partial<Producto> & { categoriaIds?: string[] }): Observable<Producto> {
    return this.http.put<Producto>(`${this.apiUrl}/${id}`, producto);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }
}
