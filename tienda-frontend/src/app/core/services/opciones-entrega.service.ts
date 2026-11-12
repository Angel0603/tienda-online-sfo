import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { OpcionEntrega } from '../models/opcion-entrega.model';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class OpcionesEntregaService {
  private apiUrl = `${environment.apiUrl}/opcionesEntrega`;

  constructor(private http: HttpClient) {}

  getAll(): Observable<OpcionEntrega[]> {
    return this.http.get<OpcionEntrega[]>(this.apiUrl);
  }

  getByVendedor(vendedorId: string): Observable<OpcionEntrega[]> {
    return this.http.get<OpcionEntrega[]>(`${this.apiUrl}/vendedor/${vendedorId}`);
  }

  crear(opcion: Partial<OpcionEntrega>): Observable<OpcionEntrega> {
    return this.http.post<OpcionEntrega>(this.apiUrl, opcion);
  }

  actualizar(id: string, opcion: Partial<OpcionEntrega>): Observable<OpcionEntrega> {
    return this.http.put<OpcionEntrega>(`${this.apiUrl}/${id}`, opcion);
  }

  eliminar(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/${id}`);
  }

  toggleActiva(id: string): Observable<{ activa: boolean }> {
    return this.http.patch<{ activa: boolean }>(`${this.apiUrl}/${id}/toggle`, {});
  }
}