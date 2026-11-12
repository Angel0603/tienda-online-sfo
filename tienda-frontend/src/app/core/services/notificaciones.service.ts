import { Injectable } from '@angular/core';
import Swal from 'sweetalert2';

@Injectable({
  providedIn: 'root'
})
export class NotificacionesService {

  exito(mensaje: string, titulo = '¡Listo!'): void {
    Swal.fire({
      toast: true,
      position: 'bottom-end',
      icon: 'success',
      title: titulo,
      text: mensaje,
      showConfirmButton: false,
      timer: 3000,
      timerProgressBar: true
    });
  }

  error(mensaje: string, titulo = 'Error'): void {
    Swal.fire({
      toast: true,
      position: 'bottom-end',
      icon: 'error',
      title: titulo,
      text: mensaje,
      showConfirmButton: false,
      timer: 4000,
      timerProgressBar: true
    });
  }

  advertencia(mensaje: string, titulo = 'Atención'): void {
    Swal.fire({
      toast: true,
      position: 'bottom-end',
      icon: 'warning',
      title: titulo,
      text: mensaje,
      showConfirmButton: false,
      timer: 3000,
      timerProgressBar: true
    });
  }

  info(mensaje: string, titulo = 'Info'): void {
    Swal.fire({
      toast: true,
      position: 'bottom-end',
      icon: 'info',
      title: titulo,
      text: mensaje,
      showConfirmButton: false,
      timer: 3000,
      timerProgressBar: true
    });
  }

  // ── Confirmaciones y alertas importantes ──────────

  async confirmarEliminar(nombre: string): Promise<boolean> {
    const result = await Swal.fire({
      title: '¿Eliminar?',
      text: `¿Seguro que quieres eliminar "${nombre}"? Esta acción no se puede deshacer.`,
      icon: 'warning',
      showCancelButton: true,
      confirmButtonColor: '#e94560',
      cancelButtonColor: '#6c757d',
      confirmButtonText: 'Sí, eliminar',
      cancelButtonText: 'Cancelar'
    });
    return result.isConfirmed;
  }

  async confirmarAccion(titulo: string, texto: string): Promise<boolean> {
    const result = await Swal.fire({
      title: titulo,
      text: texto,
      icon: 'question',
      showCancelButton: true,
      confirmButtonColor: '#1a1a2e',
      cancelButtonColor: '#6c757d',
      confirmButtonText: 'Confirmar',
      cancelButtonText: 'Cancelar'
    });
    return result.isConfirmed;
  }

  async errorImportante(titulo: string, texto: string): Promise<void> {
    await Swal.fire({
      title: titulo,
      text: texto,
      icon: 'error',
      confirmButtonColor: '#e94560'
    });
  }

  async exitoImportante(titulo: string, texto: string): Promise<void> {
    await Swal.fire({
      title: titulo,
      text: texto,
      icon: 'success',
      confirmButtonColor: '#1a1a2e'
    });
  }
}