import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, Subject } from 'rxjs';
import { tap } from 'rxjs/operators';
import { Pedido, EstadoPedido, Aviso, ClienteBloqueado } from '../models/pedido.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class PedidosService {
  private apiUrl = `${environment.apiUrl}/pedidos`;

  private bloqueos = new Subject<{ telefono: string; bloqueado: boolean }>();

  /**
   * Avisa cada vez que un número se bloquea o se desbloquea.
   *
   * El bloqueo es del número y no de un pedido: el mismo cliente puede estar en
   * cinco tarjetas de la pantalla, y verlas discrepar hace dudar de si la
   * acción funcionó. Se avisa desde aquí y no de hijo a padre porque esas
   * tarjetas pueden estar en pantallas distintas, y encadenar @Output hasta
   * cada una las ata al componente que las contiene.
   */
  readonly bloqueoCambiado$ = this.bloqueos.asObservable();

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

  /**
   * Deja de atender al cliente de este pedido.
   *
   * Se bloquea desde el pedido y no escribiendo un teléfono porque así es como
   * el vendedor se topa con el problema: tiene enfrente la tarjeta del pedido
   * que no debió existir. Teclear un número es otra oportunidad de equivocarse
   * y bloquear a un cliente bueno.
   */
  bloquearCliente(id: string, motivo?: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/${id}/bloquear-cliente`,
      { motivo: motivo || null }
    );
  }

  /**
   * Bloquea y avisa a quien esté mostrando a ese cliente.
   *
   * El teléfono se pasa aparte porque el endpoint recibe el pedido: el
   * servicio no sabría a quién bloqueó sin volver a preguntar.
   */
  bloquearYAvisar(id: string, telefono: string, motivo?: string): Observable<{ message: string }> {
    return this.bloquearCliente(id, motivo).pipe(
      tap(() => this.bloqueos.next({ telefono, bloqueado: true }))
    );
  }

  bloqueados(): Observable<ClienteBloqueado[]> {
    return this.http.get<ClienteBloqueado[]>(`${this.apiUrl}/bloqueados`);
  }

  desbloquear(telefono: string): Observable<{ message: string }> {
    return this.http.delete<{ message: string }>(
      `${this.apiUrl}/bloqueados/${encodeURIComponent(telefono)}`
    ).pipe(
      tap(() => this.bloqueos.next({ telefono, bloqueado: false }))
    );
  }
}
