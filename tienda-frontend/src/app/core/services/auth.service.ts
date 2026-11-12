import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap, BehaviorSubject } from 'rxjs';
import { environment } from '../../../environments/environment';

export type Rol = 'Vendedor' | 'Admin';

export interface LoginResponse {
  token: string;
  vendedorId: string;
  nombre: string;
  email: string;
  /** 'Admin' o 'Vendedor'. Un admin también vende. */
  rol: Rol;
}

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private apiUrl = `${environment.apiUrl}/auth`;
  private _loggedIn = new BehaviorSubject<boolean>(this.isLoggedIn());
  loggedIn$ = this._loggedIn.asObservable();

  constructor(private http: HttpClient) {}

  login(email: string, password: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>(`${this.apiUrl}/login`, { email, password }).pipe(
      tap(response => {
        localStorage.setItem('token', response.token);
        localStorage.setItem('vendedorId', response.vendedorId);
        localStorage.setItem('nombre', response.nombre);
        localStorage.setItem('rol', response.rol ?? 'Vendedor');
        this._loggedIn.next(true);
      })
    );
  }

  logout(): void {
    localStorage.clear();
    this._loggedIn.next(false);
  }

  isLoggedIn(): boolean {
    return !!localStorage.getItem('token');
  }

  getToken(): string | null {
    return localStorage.getItem('token');
  }

  getVendedorId(): string | null {
    return localStorage.getItem('vendedorId');
  }

  getNombre(): string | null {
    return localStorage.getItem('nombre');
  }

  getRol(): Rol {
    return localStorage.getItem('rol') === 'Admin' ? 'Admin' : 'Vendedor';
  }

  /**
   * Solo sirve para ocultar menús y rutas: cualquiera puede editar el
   * localStorage. La seguridad real está en el backend, donde los endpoints de
   * administración exigen [Authorize(Roles = "Admin")] y validan el token.
   */
  esAdmin(): boolean {
    return this.getRol() === 'Admin';
  }
}
