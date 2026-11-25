import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  GrupoProducto,
  ProductoConVariantes,
  Variante
} from '../models/variantes.model';

/** Lo que devuelve el backend al cargar o guardar un grupo. */
export interface GrupoGuardado {
  grupoId: string;
  nombre: string;
  descripcion: string;
  categoriaIds?: string[];
  variantes: Variante[];
}

/**
 * Productos que se venden en varias presentaciones.
 *
 * Todo va en una sola petición: si se guardara presentación por presentación,
 * un fallo a la mitad dejaría tres colores dados de alta y dos perdidos.
 */
@Injectable({ providedIn: 'root' })
export class VariantesService {
  private productosUrl = `${environment.apiUrl}/productos`;
  private gruposUrl = `${environment.apiUrl}/grupos-producto`;

  constructor(private http: HttpClient) { }

  /** Los grupos del vendedor, para elegir uno al dar de alta otra presentación. */
  getGrupos(): Observable<GrupoProducto[]> {
    return this.http.get<GrupoProducto[]>(this.gruposUrl);
  }

  /** Un grupo con todas sus presentaciones, incluidas las apagadas. */
  getGrupo(grupoId: string): Observable<GrupoGuardado> {
    return this.http.get<GrupoGuardado>(`${this.gruposUrl}/${grupoId}`);
  }

  /** Crea el producto con sus presentaciones, o actualiza las de un grupo. */
  guardar(datos: ProductoConVariantes): Observable<GrupoGuardado> {
    let params = new HttpParams();
    if (datos.grupoId) params = params.set('grupoId', datos.grupoId);

    return this.http.post<GrupoGuardado>(
      `${this.productosUrl}/con-variantes`,
      {
        nombre: datos.nombre,
        descripcion: datos.descripcion,
        categoriaIds: datos.categoriaIds,
        variantes: datos.variantes
      },
      { params }
    );
  }

  /** Deshace el grupo. Sus productos no se borran: quedan sueltos. */
  eliminarGrupo(grupoId: string): Observable<void> {
    return this.http.delete<void>(`${this.gruposUrl}/${grupoId}`);
  }
}
