import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { OpcionEntrega } from '../models/opcion-entrega.model';
import { environment } from '../../../environments/environment';

/**
 * Opciones de entrega. Solo lectura.
 *
 * Ya no se capturan: el backend las genera del perfil del vendedor, con una de
 * domicilio si tiene el reparto activado y una por cada local activo. Por eso
 * se fueron crear, actualizar, eliminar y toggleActiva: sus endpoints ya no
 * existen, y dejarlos aquí solo serviría para provocar un 404.
 *
 * Para cambiar la lista se edita el perfil, en /vendedor/perfil.
 */
@Injectable({
  providedIn: 'root'
})
export class OpcionesEntregaService {
  private apiUrl = `${environment.apiUrl}/opcionesEntrega`;

  constructor(private http: HttpClient) { }

  /** Activas. Sin vendedorId trae las de todos, que rara vez es lo que se quiere. */
  getAll(vendedorId?: string): Observable<OpcionEntrega[]> {
    const url = vendedorId
      ? `${this.apiUrl}?vendedorId=${encodeURIComponent(vendedorId)}`
      : this.apiUrl;

    return this.http.get<OpcionEntrega[]>(url);
  }

  /** Las del vendedor con sesión abierta, incluidas las inactivas. */
  getByVendedor(vendedorId: string): Observable<OpcionEntrega[]> {
    return this.http.get<OpcionEntrega[]>(`${this.apiUrl}/vendedor/${vendedorId}`);
  }
}
