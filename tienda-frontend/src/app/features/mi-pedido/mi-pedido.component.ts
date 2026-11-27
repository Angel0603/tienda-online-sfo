import { Component } from '@angular/core';
import { Pedido, EstadoPedido } from '../../core/models/pedido.model';
import { PedidosService } from '../../core/services/pedidos.service';

@Component({
  selector: 'app-mi-pedido',
  templateUrl: './mi-pedido.component.html',
  styleUrls: ['./mi-pedido.component.scss']
})
export class MiPedidoComponent {
  numeroPedido: number | null = null;
  ultimosDigitos = '';
  pedido: Pedido | null = null;
  cargando = false;
  error = '';

  estadoLabel: Record<EstadoPedido, string> = {
    pendiente: 'Pendiente de confirmación',
    confirmado: 'Confirmado',
    en_camino: 'En camino',
    entregado: 'Entregado',
    cancelado: 'Cancelado'
  };

  estadoIcono: Record<EstadoPedido, string> = {
    pendiente: '🕐',
    confirmado: '✅',
    en_camino: '🚚',
    entregado: '📦',
    cancelado: '❌'
  };

  pasos = [
    { estado: 'pendiente' as EstadoPedido, icono: '🕐', label: 'Recibido' },
    { estado: 'confirmado' as EstadoPedido, icono: '✅', label: 'Confirmado' },
    { estado: 'en_camino' as EstadoPedido, icono: '🚚', label: 'En camino' },
    { estado: 'entregado' as EstadoPedido, icono: '📦', label: 'Entregado' }
  ];

  ordenEstados: EstadoPedido[] = ['pendiente', 'confirmado', 'en_camino', 'entregado'];

  constructor(private pedidosService: PedidosService) { }

  /** Avisos del vendedor (del más reciente al más antiguo); lista vacía si no hay. */
  get avisos(): NonNullable<Pedido['avisos']> {
    return this.pedido?.avisos ?? [];
  }

  consultar(): void {
    if (!this.numeroPedido) {
      this.error = 'Por favor ingresa un número de pedido.';
      return;
    }

    const digitos = this.ultimosDigitos.trim();
    if (!/^\d{4}$/.test(digitos)) {
      this.error = 'Ingresa los últimos 4 dígitos del WhatsApp con el que hiciste el pedido.';
      return;
    }

    if (this.cargando) return;

    const esOtroPedido = this.pedido?.numeroPedido !== this.numeroPedido;

    // Solo se limpia la vista si se consulta un pedido distinto
    if (esOtroPedido) {
      this.pedido = null;
    }

    this.cargando = true;
    this.error = '';

    this.pedidosService.consultarPorNumero(this.numeroPedido, digitos).subscribe({
      next: (nuevo) => {
        this.cargando = false;

        // Si es el mismo pedido y no cambió ni el estado ni los avisos, no se toca la vista
        if (!esOtroPedido && this.pedido && this.pedido.estado === nuevo.estado
          && (this.pedido.avisos?.length ?? 0) === (nuevo.avisos?.length ?? 0)) {
          return;
        }

        this.pedido = nuevo;
      },
      error: (err) => {
        this.cargando = false;
        this.pedido = null;
        this.error = err?.status === 429
          ? 'Demasiados intentos. Espera un minuto e inténtalo de nuevo.'
          : 'No encontramos un pedido con esos datos. Verifica el número de pedido y los últimos 4 dígitos de tu WhatsApp.';
      }
    });
  }

  // ── Fecha y mapa ─────────────────────────────────────────

  /**
   * '2026-11-29' → '29-11-2026'.
   *
   * Se parte el texto en lugar de usar el pipe `date`: Angular interpreta una
   * fecha sin hora como UTC, y con UTC-6 eso muestra el día anterior. Un
   * cliente que lee "28" y pasa el 28 encuentra la tienda sin su pedido.
   */
  get fechaRecogida(): string {
    const iso = this.pedido?.fechaRecogida ?? '';
    const partes = iso.split('-');

    return partes.length === 3 ? `${partes[2]}-${partes[1]}-${partes[0]}` : iso;
  }

  /** "lat,lng" del pedido, o null si el cliente escribió su dirección. */
  private get punto(): string | null {
    const lat = this.pedido?.latitud;
    const lng = this.pedido?.longitud;

    return lat != null && lng != null ? `${lat},${lng}` : null;
  }

  get tienePunto(): boolean {
    return !!this.punto;
  }

  /**
   * Los dos enlaces de mapa. Con punto caen exacto; sin él se busca la
   * dirección escrita, que puede equivocarse — por eso el botón cambia de
   * nombre y no promete más de lo que puede.
   */
  get mapaUrl(): string | null {
    const destino = this.punto
      ?? (this.pedido?.direccionEntrega
          ? encodeURIComponent(this.pedido.direccionEntrega)
          : null);

    return destino ? `https://www.google.com/maps/search/?api=1&query=${destino}` : null;
  }

  get comoLlegarUrl(): string | null {
    const destino = this.punto
      ?? (this.pedido?.direccionEntrega
          ? encodeURIComponent(this.pedido.direccionEntrega)
          : null);

    return destino ? `https://www.google.com/maps/dir/?api=1&destination=${destino}` : null;
  }

  esPasoActivo(estado: EstadoPedido): boolean {
    return this.pedido?.estado === estado;
  }

  esPasoCompletado(estado: EstadoPedido): boolean {
    if (!this.pedido) return false;
    const indexActual = this.ordenEstados.indexOf(this.pedido.estado);
    const indexPaso = this.ordenEstados.indexOf(estado);
    return indexPaso < indexActual;
  }
}