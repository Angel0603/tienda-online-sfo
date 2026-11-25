import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subscription } from 'rxjs';
import { Pedido, EstadoPedido } from '../../../../core/models/pedido.model';
import { PedidosService } from '../../../../core/services/pedidos.service';
import { SignalrService } from '../../../../core/services/signalr.service';
import { AuthService } from '../../../../core/services/auth.service';

@Component({
  selector: 'app-dashboard',
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss']
})
export class DashboardComponent implements OnInit, OnDestroy {
  pedidos: Pedido[] = [];
  cargando = true;
  nuevoPedido = false;

  /** True mientras el hub está conectado: los pedidos llegan solos. */
  enVivo = false;

  private subs: Subscription[] = [];

  private vendedorId = this.authService.getVendedorId() ?? '';

  constructor(
    private pedidosService: PedidosService,
    private signalrService: SignalrService,
    private authService: AuthService
  ) { }

  ngOnInit(): void {
    this.cargarPedidos();

    // Sin argumento: el hub saca el vendedor del token, que además impide
    // escuchar los pedidos de otro
    this.signalrService.conectar();
    this.escucharNuevosPedidos();
  }

  cargarPedidos(): void {
    this.pedidosService.getByVendedor(this.vendedorId).subscribe({
      next: (pedidos) => {
        this.pedidos = pedidos;
        this.cargando = false;
      },
      error: () => {
        this.cargando = false;
      }
    });
  }

  escucharNuevosPedidos(): void {
    this.subs.push(
      this.signalrService.conectado$.subscribe(c => this.enVivo = c)
    );

    this.subs.push(
      this.signalrService.nuevoPedido$.subscribe(pedido => {
        // Tras una reconexión puede llegar repetido, y se vería dos veces
        if (this.pedidos.some(p => p.id === pedido.id)) return;

        this.pedidos = [pedido, ...this.pedidos];
        this.nuevoPedido = true;
        setTimeout(() => this.nuevoPedido = false, 5000);
      })
    );
  }

  onEstadoCambiado(evento: { id: string, estado: EstadoPedido }): void {
    this.pedidosService.actualizarEstado(evento.id, evento.estado).subscribe({
      next: (pedidoActualizado) => {
        const index = this.pedidos.findIndex(p => p.id === evento.id);
        if (index !== -1) this.pedidos[index] = pedidoActualizado;
      }
    });
  }

  get pedidosPendientes(): number {
    return this.pedidos.filter(p => p.estado === 'pendiente').length;
  }

  get pedidosEntregados(): number {
    return this.pedidos.filter(p => p.estado === 'entregado').length;
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
    // La conexión se deja abierta: sirve para toda la sesión del vendedor
  }
}