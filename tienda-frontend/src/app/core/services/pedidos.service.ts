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

  enviarAviso(id: string, mensaje: string): Observable<{ aviso: Aviso; enviado: boolean }> {
  return this.http.post<{ aviso: Aviso; enviado: boolean }>(
    `${this.apiUrl}/${id}/avisos`,
    { mensaje }
  );
}
}