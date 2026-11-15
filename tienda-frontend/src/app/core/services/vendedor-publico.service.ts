import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { VendedorPagina } from '../models/vendedor-pagina.model';

/**
 * La página pública de un vendedor. Sin sesión: la abre cualquiera con el
 * enlace, que es justamente el punto.
 */
@Injectable({ providedIn: 'root' })
export class VendedorPublicoService {
  private readonly url = `${environment.apiUrl}/tienda/vendedor`;

  constructor(private http: HttpClient) { }

  getPorSlug(slug: string): Observable<VendedorPagina> {
    return this.http.get<VendedorPagina>(`${this.url}/${encodeURIComponent(slug)}`);
  }
}
