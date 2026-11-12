import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

/** Estado de la instancia en Evolution, tal como lo reporta. */
export type EstadoWhatsapp = 'open' | 'connecting' | 'close' | 'desconocido' | 'sin-instancia';

export interface VendedorAdmin {
  id: string;
  nombre: string;
  email: string;
  /** WhatsApp del negocio: el que ve el cliente y donde corre el bot. */
  whatsappNumero: string;
  /** Número personal para los avisos. Vacío = atiende desde el del negocio. */
  numeroAviso: string;
  evolutionInstance: string | null;
  rol: 'Vendedor' | 'Admin';
  activo: boolean;
  creadoEn: string;
  estadoWhatsapp: EstadoWhatsapp;
}

export interface CrearVendedorRequest {
  nombre: string;
  email: string;
  password: string;
  whatsappNumero: string;
  /** Opcional. Vacío si atiende desde el mismo WhatsApp del negocio. */
  numeroAviso?: string;
  /** Si va vacío, el backend la genera a partir del nombre. */
  evolutionInstance?: string;
  esAdmin: boolean;
}

export interface ActualizarVendedorRequest {
  nombre: string;
  whatsappNumero: string;
  numeroAviso?: string;
}

export interface CrearVendedorResponse {
  vendedor: VendedorAdmin;
  /** QR en base64 para vincular el WhatsApp del vendedor. */
  qr: string | null;
  aviso: string;
}

export interface QrResponse {
  qr: string | null;
  estado: EstadoWhatsapp;
}

/**
 * Panel de administración de vendedores.
 *
 * Todo pasa por el backend, nunca por Evolution directamente: la apikey de
 * Evolution vive en user secrets del backend y no debe llegar al navegador.
 */
@Injectable({
  providedIn: 'root'
})
export class AdminVendedoresService {
  private apiUrl = `${environment.apiUrl}/admin/vendedores`;

  constructor(private http: HttpClient) {}

  getTodos(): Observable<VendedorAdmin[]> {
    return this.http.get<VendedorAdmin[]>(this.apiUrl);
  }

  /** Da de alta al vendedor y crea su instancia de WhatsApp con el webhook puesto. */
  crear(request: CrearVendedorRequest): Observable<CrearVendedorResponse> {
    return this.http.post<CrearVendedorResponse>(this.apiUrl, request);
  }

  actualizar(id: string, request: ActualizarVendedorRequest): Observable<VendedorAdmin> {
    return this.http.put<VendedorAdmin>(`${this.apiUrl}/${id}`, request);
  }

  /** QR para vincular (o volver a vincular) el teléfono. Null si ya está conectado. */
  obtenerQr(id: string): Observable<QrResponse> {
    return this.http.get<QrResponse>(`${this.apiUrl}/${id}/qr`);
  }

  cambiarActivo(id: string, activo: boolean): Observable<VendedorAdmin> {
    return this.http.patch<VendedorAdmin>(`${this.apiUrl}/${id}/activo`, { activo });
  }

  /**
   * Vuelve a registrar el webhook de un vendedor. En desarrollo hace falta cada
   * vez que cambia la URL de ngrok, que con el plan gratis cambia al reiniciar.
   */
  reregistrarWebhook(id: string): Observable<{ message: string }> {
    return this.http.post<{ message: string }>(`${this.apiUrl}/${id}/webhook`, {});
  }

  /** Lo mismo, pero para todos los vendedores activos de una vez. */
  reregistrarTodos(): Observable<{ registrados: string[]; fallaron: string[] }> {
    return this.http.post<{ registrados: string[]; fallaron: string[] }>(
      `${this.apiUrl}/webhooks`, {}
    );
  }
}
