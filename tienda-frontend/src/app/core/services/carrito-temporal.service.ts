import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ProductoCarrito } from './carrito.service';

export interface GuardarCarritoResponse {
  codigo: string;
}

/** Lo que se manda al backend por cada producto. */
interface ItemCarritoTemporal {
  productoId: string;
  cantidad: number;
}

@Injectable({
  providedIn: 'root'
})
export class CarritoTemporalService {
  private apiUrl = `${environment.apiUrl}/carritoTemporal`;

  constructor(private http: HttpClient) {}

  /**
   * Guarda el carrito completo y devuelve un código de 6 caracteres.
   *
   * Se manda el carrito entero, de todos los vendedores, y un solo código: cada
   * bot usa el mismo código y el backend le entrega únicamente los productos de
   * su vendedor. Así el cliente no tiene que manejar un código por vendedor.
   *
   * Solo se envían el id y la cantidad: el nombre, el precio y el vendedor los
   * toma el backend de la tabla de productos, que es la fuente real. Por eso el
   * total que se manda es solo informativo.
   */
  guardar(items: ProductoCarrito[], total: number): Observable<GuardarCarritoResponse> {
    return this.http.post<GuardarCarritoResponse>(this.apiUrl, this.armar(items, total));
  }

  /**
   * Reemplaza los productos de un carrito ya guardado, conservando su código.
   *
   * El cliente puede volver al catálogo y cambiar el carrito después de haber
   * tocado "pedir por WhatsApp" pero antes de enviar el mensaje. El bot no lee
   * el texto del mensaje, sino que le pregunta al backend qué trae el código:
   * si no se actualiza, el pedido sale con los productos de antes.
   *
   * Responde 409 si algún vendedor ya cerró su pedido con ese código.
   */
  actualizar(codigo: string, items: ProductoCarrito[], total: number)
      : Observable<GuardarCarritoResponse> {
    return this.http.put<GuardarCarritoResponse>(
      `${this.apiUrl}/${codigo}`, this.armar(items, total)
    );
  }

  private armar(items: ProductoCarrito[], total: number) {
    return {
      total,
      items: items.map<ItemCarritoTemporal>(p => ({
        productoId: p.id,
        cantidad: p.cantidad
      }))
    };
  }
}
