import { Component, Input, Output, EventEmitter, OnDestroy, OnInit } from '@angular/core';
import { Subscription } from 'rxjs';
import { Pedido, EstadoPedido } from '../../../../core/models/pedido.model';
import { PedidosService } from '../../../../core/services/pedidos.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-pedido-card',
  templateUrl: './pedido-card.component.html',
  styleUrls: ['./pedido-card.component.scss']
})
export class PedidoCardComponent implements OnInit, OnDestroy {
  @Input() pedido!: Pedido;
  @Output() estadoCambiado = new EventEmitter<{ id: string, estado: EstadoPedido }>();

  /**
   * Se bloqueó o se desbloqueó a este número.
   *
   * Lo escucha la lista para marcar de una vez todas las tarjetas del mismo
   * cliente: el bloqueo es del número, no de un pedido, y ver una tarjeta
   * bloqueada junto a otra del mismo señor que no lo está es desconcertante.
   */
  @Output() bloqueoCambiado = new EventEmitter<{ telefono: string; bloqueado: boolean }>();

  reactivando = false;
  bloqueando = false;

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

  private subs: Subscription[] = [];

  constructor(
    private pedidosService: PedidosService,
    private notificaciones: NotificacionesService
  ) {}

  ngOnInit(): void {
    // Cualquiera puede bloquear a este cliente desde otra tarjeta o desde otra
    // pantalla: lo que se bloquea es el número, así que esta se entera por el
    // servicio y no por su padre, que puede no estar escuchando.
    this.subs.push(
      this.pedidosService.bloqueoCambiado$.subscribe(({ telefono, bloqueado }) => {
        if (telefono === this.pedido?.clienteTelefono) {
          this.pedido.clienteBloqueado = bloqueado;
        }
      })
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }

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

  /**
   * Deja de atender a este cliente, o vuelve a atenderlo.
   *
   * Es la salida manual a los límites automáticos: el tope de pedidos abiertos
   * y la caducidad frenan el daño, pero no al que insiste. Aquí el vendedor,
   * que es quien sabe lo que está pasando, corta por lo sano.
   *
   * El mismo botón deshace, porque es donde el vendedor va a buscarlo: se
   * arrepintió viendo la tarjeta en la que bloqueó.
   */
  async alternarBloqueo(): Promise<void> {
    if (this.bloqueando) return;

    const quien = this.pedido.clienteNombre || 'este cliente';
    const telefono = this.pedido.clienteTelefono;

    const confirmado = this.pedido.clienteBloqueado
      ? await this.notificaciones.confirmarAccion(
          `¿Volver a atender a ${quien}?`,
          `El bot le responderá otra vez y podrá hacerte pedidos. ` +
          'Tarda hasta un minuto en surtir efecto.')
      : await this.notificaciones.confirmarAccion(
          `¿Dejar de atender a ${quien}?`,
          `El bot no volverá a contestarle al ${telefono} y no podrá hacerte ` +
          'más pedidos. Solo afecta a tu tienda, y se puede deshacer desde aquí mismo.');

    if (!confirmado) return;

    const bloqueando = !this.pedido.clienteBloqueado;

    const peticion = bloqueando
      ? this.pedidosService.bloquearYAvisar(this.pedido.id, telefono)
      : this.pedidosService.desbloquear(telefono);

    this.bloqueando = true;
    peticion.subscribe({
      next: () => {
        // La marca la pone la suscripción del servicio, que alcanza también a
        // las demás tarjetas de este mismo número
        this.bloqueando = false;
        this.bloqueoCambiado.emit({ telefono, bloqueado: bloqueando });
        this.notificaciones.exito(bloqueando
          ? `Ya no le tomaremos pedidos a ${quien}.`
          : `${quien} vuelve a poder hacer pedidos.`);
      },
      error: (err) => {
        this.bloqueando = false;
        this.notificaciones.error(
          err?.error?.message ??
          (bloqueando ? 'No se pudo bloquear a este cliente.'
                      : 'No se pudo desbloquear a este cliente.')
        );
      }
    });
  }
}

