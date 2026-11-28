import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Pedido, EstadoPedido, Aviso } from '../models/pedido.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class PedidosService {
  private apiUrl = `${environment.apiUrl}/pedidos`;

  constructor(private http: HttpClient) { }

  getByVendedor(vendedorId: string): Observable<Pedido[]> {
    return this.http.get<Pedido[]>(`${this.apiUrl}/vendedor/${vendedorId}`);
  }

  getById(id: string): Observable<Pedido> {
    return this.http.get<Pedido>(`${this.apiUrl}/${id}`);
  }

  actualizarEstado(id: string, estado: EstadoPedido): Observable<Pedido> {
    return this.http.patch<Pedido>(`${this.apiUrl}/${id}/estado`, { estado });
  }

  consultarPorNumero(numeroPedido: number, ultimosDigitos: string): Observable<Pedido> {
    return this.http.get<Pedido>(`${this.apiUrl}/consultar/${numeroPedido}`, {
      params: { telefono: ultimosDigitos }
    });
  }

  /**
   * El cliente corrige sus datos de entrega desde la consulta pública.
   *
   * Exige el código del enlace, no el número con los cuatro dígitos: eso son
   * diez mil combinaciones y aquí se está autorizando desviar una entrega.
   *
   * Solo se mandan los campos que quiere cambiar: un campo ausente es "no lo
   * toques" y una cadena vacía es "bórralo".
   */
  cambiarEntrega(
    codigo: string,
    cambios: {
      enlaceMapa?: string;
      referencia?: string;
      numeroAlterno?: string;
      latitud?: number;
      longitud?: number;
    }
  ): Observable<Pedido> {
    return this.http.put<Pedido>(`${this.apiUrl}/consulta/${codigo}/entrega`, cambios);
  }

  /** El pedido por el código de su enlace: el camino normal, sin teclear nada. */
  consultarPorCodigo(codigo: string): Observable<Pedido> {
    return this.http.get<Pedido>(`${this.apiUrl}/consulta/${codigo}`);
  }

  enviarAviso(id: string, mensaje: string): Observable<{ aviso: Aviso; enviado: boolean }> {
    return this.http.post<{ aviso: Aviso; enviado: boolean }>(
      `${this.apiUrl}/${id}/avisos`,
      { mensaje }
    );
  }

  /**
   * Devuelve al bot la conversación con el cliente de este pedido.
   *
   * Cuando un chat pasa al vendedor, el bot se calla 12 horas con ese cliente.
   * Esto lo despierta antes, para cuando el vendedor ya terminó de atenderlo.
   */
  reactivarBot(id: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/${id}/reactivar-bot`,
      {}
    );
  }
}
