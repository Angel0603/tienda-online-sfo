import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class ImagenesService {
  private apiUrl = `${environment.apiUrl}/imagenes`;

  constructor(private http: HttpClient) {}

  quitarFondo(archivo: File): Observable<Blob> {
    const formData = new FormData();
    formData.append('imagen', archivo);

    // El AuthInterceptor agrega el token solo
    return this.http.post(`${this.apiUrl}/quitar-fondo`, formData, {
      responseType: 'blob'
    });
  }
}