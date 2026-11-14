import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map, shareReplay } from 'rxjs';
import { Categoria, CategoriaConRuta } from '../models/categoria.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class CategoriasService {
  private apiUrl = `${environment.apiUrl}/categorias`;

  /** El árbol se pide una vez y se reparte: son ~458 filas que casi nunca cambian. */
  private arbol$?: Observable<Categoria[]>;
  private planas$?: Observable<CategoriaConRuta[]>;

  constructor(private http: HttpClient) {}

  /** Lista plana de categorías activas (lo que ya usaba el catálogo). */
  getAll(soloPrincipales = false): Observable<Categoria[]> {
    const params = soloPrincipales
      ? new HttpParams().set('soloPrincipales', true)
      : undefined;
    return this.http.get<Categoria[]>(this.apiUrl, { params });
  }

  /** Principales con sus subcategorías dentro. Solo las activas. */
  getArbol(): Observable<Categoria[]> {
    if (!this.arbol$) {
      this.arbol$ = this.http.get<Categoria[]>(`${this.apiUrl}/arbol`).pipe(
        shareReplay({ bufferSize: 1, refCount: false })
      );
    }
    return this.arbol$;
  }

  /**
   * El árbol completo, con las categorías apagadas incluidas. Solo para el
   * panel de administración.
   *
   * No se cachea a propósito: ahí se está editando el catálogo y hay que ver el
   * estado real después de cada cambio. El backend rechaza esta petición si
   * quien la hace no tiene el rol Admin.
   */
  getArbolAdmin(): Observable<Categoria[]> {
    const params = new HttpParams().set('incluirInactivas', true);
    return this.http.get<Categoria[]>(`${this.apiUrl}/arbol`, { params });
  }

  /**
   * Todas las categorías en una sola lista, con su ruta resuelta.
   *
   * Es lo que alimenta el buscador del formulario de productos: con el árbol en
   * memoria, filtrar es instantáneo y no hace falta una petición por cada tecla.
   */
  getPlanas(): Observable<CategoriaConRuta[]> {
    if (!this.planas$) {
      this.planas$ = this.getArbol().pipe(
        map(arbol => {
          const planas: CategoriaConRuta[] = [];

          for (const principal of arbol) {
            planas.push({
              id: principal.id,
              nombre: principal.nombre,
              padre: '',
              padreId: principal.id,
              ruta: principal.nombre,
              esPrincipal: true
            });

            for (const sub of principal.subcategorias ?? []) {
              planas.push({
                id: sub.id,
                nombre: sub.nombre,
                padre: principal.nombre,
                padreId: principal.id,
                ruta: `${principal.nombre} › ${sub.nombre}`,
                esPrincipal: false
              });
            }
          }

          return planas;
        }),
        shareReplay({ bufferSize: 1, refCount: false })
      );
    }
    return this.planas$;
  }

  getSubcategorias(categoriaId: string): Observable<Categoria[]> {
    return this.http.get<Categoria[]>(`${this.apiUrl}/${categoriaId}/subcategorias`);
  }

  /**
   * Buscador del backend. El formulario no lo usa, porque filtra en memoria,
   * pero queda disponible si algún día el catálogo crece tanto que no convenga
   * descargarlo entero.
   */
  buscar(q: string, limite = 10): Observable<CategoriaConRuta[]> {
    const params = new HttpParams().set('q', q).set('limite', limite);
    return this.http.get<CategoriaConRuta[]>(`${this.apiUrl}/buscar`, { params });
  }

  // ── Administración ──────────────────────────────────────────────────────
  // Solo para el rol Admin: los vendedores ya no crean categorías.

  crear(categoria: Partial<Categoria>): Observable<Categoria> {
    return this.http.post<Categoria>(this.apiUrl, categoria);
  }

  actualizar(id: string, categoria: Partial<Categoria>): Observable<Categoria> {
    return this.http.put<Categoria>(`${this.apiUrl}/${id}`, categoria);
  }

  cambiarActiva(id: string, activa: boolean): Observable<Categoria> {
    return this.http.patch<Categoria>(`${this.apiUrl}/${id}/activa`, { activa });
  }

  eliminar(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  /**
   * Olvida el árbol cacheado. Hay que llamarlo tras cambiar el catálogo desde
   * el panel: si no, la tienda y el formulario de productos seguirían usando la
   * versión anterior hasta recargar la página.
   */
  olvidarCache(): void {
    this.arbol$ = undefined;
    this.planas$ = undefined;
  }
}
