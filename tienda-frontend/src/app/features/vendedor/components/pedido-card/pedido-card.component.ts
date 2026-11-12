import { Component, Input, Output, EventEmitter } from '@angular/core';
import { Pedido, EstadoPedido } from '../../../../core/models/pedido.model';

@Component({
  selector: 'app-pedido-card',
  templateUrl: './pedido-card.component.html',
  styleUrls: ['./pedido-card.component.scss']
})
export class PedidoCardComponent {
  @Input() pedido!: Pedido;
  @Output() estadoCambiado = new EventEmitter<{ id: string, estado: EstadoPedido }>();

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

  cambiarEstado(event: Event): void {
    const select = event.target as HTMLSelectElement;
    this.estadoCambiado.emit({
      id: this.pedido.id,
      estado: select.value as EstadoPedido
    });
  }
}