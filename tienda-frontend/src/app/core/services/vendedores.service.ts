import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map, shareReplay } from 'rxjs';
import { environment } from '../../../environments/environment';

/** Lo que el endpoint público devuelve de cada vendedor activo. */
export interface VendedorPublico {
  id: string;
  nombre: string;
  whatsappNumero: string;
}

@Injectable({
  providedIn: 'root'
})
export class VendedoresService {
  private apiUrl = `${environment.apiUrl}/vendedores`;

  /**
   * Vendedores activos, con su número de WhatsApp. Es lo que la tienda necesita
   * para pintar el botón de cada grupo del carrito.
   *
   * Se cachea con shareReplay: la lista cambia poco y el carrito la consulta en
   * cada carga. Si se da de alta un vendedor, basta recargar la página.
   */
  private activos$?: Observable<VendedorPublico[]>;

  constructor(private http: HttpClient) {}

  getActivos(): Observable<VendedorPublico[]> {
    if (!this.activos$) {
      this.activos$ = this.http.get<VendedorPublico[]>(this.apiUrl).pipe(
        shareReplay({ bufferSize: 1, refCount: false })
      );
    }
    return this.activos$;
  }

  /** La misma lista como mapa por id, que es como la usa el carrito al agrupar. */
  getMapa(): Observable<Map<string, { nombre: string; whatsappNumero: string }>> {
    return this.getActivos().pipe(
      map(vendedores => new Map(
        vendedores.map(v => [v.id, { nombre: v.nombre, whatsappNumero: v.whatsappNumero }])
      ))
    );
  }
}
