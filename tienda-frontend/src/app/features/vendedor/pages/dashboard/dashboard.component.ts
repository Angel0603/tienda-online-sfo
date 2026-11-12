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
  private signalrSub?: Subscription;

  // Por ahora usamos un vendedorId de prueba
  // cuando hagamos auth esto vendrá del token
  private vendedorId = this.authService.getVendedorId() ?? '';
  constructor(
    private pedidosService: PedidosService,
    private signalrService: SignalrService,
    private authService: AuthService
  ) { }

  ngOnInit(): void {
    this.cargarPedidos();
    this.signalrService.conectar(this.vendedorId);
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
    this.signalrSub = this.signalrService.nuevoPedido$.subscribe(pedido => {
      if (pedido) {
        this.pedidos.unshift(pedido);
        this.nuevoPedido = true;
        setTimeout(() => this.nuevoPedido = false, 5000);
      }
    });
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
    this.signalrSub?.unsubscribe();
  }
}