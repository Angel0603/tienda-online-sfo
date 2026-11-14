import { Component, Input, Output, EventEmitter } from '@angular/core';
import { Pedido, EstadoPedido } from '../../../../core/models/pedido.model';
import { PedidosService } from '../../../../core/services/pedidos.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-pedido-card',
  templateUrl: './pedido-card.component.html',
  styleUrls: ['./pedido-card.component.scss']
})
export class PedidoCardComponent {
  @Input() pedido!: Pedido;
  @Output() estadoCambiado = new EventEmitter<{ id: string, estado: EstadoPedido }>();

  reactivando = false;

  estadoLabel: Record<EstadoPedido, string> = {
    pendiente: '🕐 Pendiente',
    confirmado: '✅ Confirmado',
    en_camino: '🚚 En camino',
    entregado: '📦 Entregado',
    cancelado: '❌ Cancelado'
  };

  estados = [
    { value: 'pendiente', label: '🕐 Pendiente' },
    { value: 'confirmado', label: '✅ Confirmado' },
    { value: 'en_camino', label: '🚚 En camino' },
    { value: 'entregado', label: '📦 Entregado' },
    { value: 'cancelado', label: '❌ Cancelado' }
  ];

  constructor(
    private pedidosService: PedidosService,
    private notificaciones: NotificacionesService
  ) {}

  cambiarEstado(event: Event): void {
    const select = event.target as HTMLSelectElement;
    this.estadoCambiado.emit({
      id: this.pedido.id,
      estado: select.value as EstadoPedido
    });
  }

  /**
   * Devuelve la conversación al bot.
   *
   * Cuando un chat se traspasa, el bot se calla 12 horas con ese cliente. Si el
   * vendedor ya terminó de atenderlo, esto lo despierta: si no, el cliente que
   * vuelve a escribir esa misma tarde no recibe respuesta, y la única salida es
   * que recuerde escribir "menú", palabra que el bot mencionó una sola vez.
   *
   * No se sabe desde aquí si el chat estaba pausado o no: el bot lo reactiva en
   * cualquier caso y solo avisa al cliente si de verdad estaba callado.
   */
  async devolverAlBot(): Promise<void> {
    if (this.reactivando) return;

    const confirmado = await this.notificaciones.confirmarAccion(
      '¿Devolver la conversación al bot?',
      `El bot volverá a responderle a ${this.pedido.clienteNombre || 'este cliente'} ` +
      'por WhatsApp. Hazlo solo si ya terminaste de atenderlo.'
    );
    if (!confirmado) return;

    this.reactivando = true;
    this.pedidosService.reactivarBot(this.pedido.id).subscribe({
      next: () => {
        this.reactivando = false;
        this.notificaciones.exito('El bot volvió a atender a este cliente.');
      },
      error: (err) => {
        this.reactivando = false;
        this.notificaciones.error(
          err?.error?.message ?? 'No se pudo devolver la conversación al bot.'
        );
      }
    });
  }
}
