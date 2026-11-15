import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { GuardarPerfil, Local, Perfil } from '../models/perfil.model';

/**
 * El perfil del vendedor con sesión abierta.
 *
 * Ningún método manda el id del vendedor: el backend lo toma del token, así que
 * desde aquí no hay forma de editar el perfil de otro.
 */
@Injectable({ providedIn: 'root' })
export class PerfilService {
  private readonly url = `${environment.apiUrl}/perfil`;

  /**
   * El último perfil que llegó del servidor. Lo guarda para que la barra de
   * pendientes y el aviso de "perfil incompleto" los pueda leer cualquier
   * pantalla sin volver a pedirlo.
   */
  private ultimo: Perfil | null = null;

  constructor(private http: HttpClient) { }

  get enMemoria(): Perfil | null {
    return this.ultimo;
  }

  obtener(): Observable<Perfil> {
    return this.http.get<Perfil>(this.url)
      .pipe(tap(p => this.ultimo = p));
  }

  guardar(datos: GuardarPerfil): Observable<Perfil> {
    return this.http.put<Perfil>(this.url, datos)
      .pipe(tap(p => this.ultimo = p));
  }

  crearLocal(local: Local): Observable<Local> {
    return this.http.post<Local>(`${this.url}/locales`, local);
  }

  actualizarLocal(id: string, local: Local): Observable<Local> {
    return this.http.put<Local>(`${this.url}/locales/${id}`, local);
  }

  eliminarLocal(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/locales/${id}`);
  }
}
