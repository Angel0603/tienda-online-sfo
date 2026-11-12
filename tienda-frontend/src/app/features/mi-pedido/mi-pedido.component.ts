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