import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface SubidaCloudinary {
  url: string;
  deleteToken: string;
}

@Injectable({
  providedIn: 'root'
})
export class CloudinaryService {
  private base = `https://api.cloudinary.com/v1_1/${environment.cloudinary.cloudName}`;

  constructor(private http: HttpClient) {}

  subirImagen(archivo: Blob, sinFondo = false): Observable<SubidaCloudinary> {
    const formData = new FormData();
    const nombre = archivo instanceof File ? archivo.name : 'producto.png';
    formData.append('file', archivo, nombre);
    formData.append('upload_preset', environment.cloudinary.uploadPreset);

    return this.http.post<any>(`${this.base}/image/upload`, formData).pipe(
      map(response => {
        const cuadro = sinFondo
          ? 'c_pad,w_800,h_800,b_rgb:f5f5f5'
          : 'c_pad,w_800,h_800,b_blurred:400:15';

        return {
          url: response.secure_url.replace('/upload/', `/upload/${cuadro}/f_auto,q_auto/`),
          deleteToken: response.delete_token ?? ''
        };
      })
    );
  }

  borrarPorToken(token: string): Observable<unknown> {
    const formData = new FormData();
    formData.append('token', token);
    return this.http.post(`${this.base}/delete_by_token`, formData);
  }
}