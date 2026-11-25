import { Component, OnDestroy, OnInit } from '@angular/core';
import { Subscription } from 'rxjs';
import { Pedido, EstadoPedido } from '../../../../core/models/pedido.model';
import { PedidosService } from '../../../../core/services/pedidos.service';
import { AuthService } from '../../../../core/services/auth.service';
import { SignalrService } from '../../../../core/services/signalr.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

type Filtro = 'todos' | EstadoPedido;

interface PedidoVista extends Pedido {
  direccionTexto: string;
  mapaUrl: string | null;
  tieneCoordenadas: boolean;
}

@Component({
  selector: 'app-lista-pedidos',
  templateUrl: './lista-pedidos.component.html',
  styleUrls: ['./lista-pedidos.component.scss']
})
export class ListaPedidosComponent implements OnInit, OnDestroy {
  pedidos: PedidoVista[] = [];
  cargando = true;
  error = false;

  /** True mientras el hub está conectado, para mostrarlo en la pantalla. */
  enVivo = false;

  filtro: Filtro = 'todos';
  busqueda = '';
  limite = 20;
  actualizandoId = '';

  pedidoAviso: PedidoVista | null = null;
  textoAviso = '';
  enviandoAviso = false;
  readonly maxAviso = 500;

  readonly estados: { valor: EstadoPedido; etiqueta: string }[] = [
    { valor: 'pendiente', etiqueta: 'Pendiente' },
    { valor: 'confirmado', etiqueta: 'Confirmado' },
    { valor: 'en_camino', etiqueta: 'En camino' },
    { valor: 'entregado', etiqueta: 'Entregado' },
    { valor: 'cancelado', etiqueta: 'Cancelado' }
  ];

  readonly plantillas = [
    {
      titulo: 'Recoger en tienda',
      texto: 'No podremos hacer la entrega a domicilio de tu pedido. ¿Te parece bien pasar a recogerlo a la tienda? Respóndenos por este medio para ponernos de acuerdo.'
    },
    {
      titulo: 'Cancelación',
      texto: 'Lamentablemente tuvimos que cancelar tu pedido porque uno de los productos no está disponible. Te pedimos una disculpa por las molestias.'
    },
    {
      titulo: 'Retraso',
      texto: 'Tu pedido se va a retrasar un poco. Gracias por tu paciencia, te avisaremos en cuanto salga a entrega.'
    },
    {
      titulo: 'Producto agotado',
      texto: 'Uno de los productos de tu pedido se agotó. ¿Quieres que lo cambiemos por otro o prefieres quitarlo del pedido?'
    }
  ];

  private subs: Subscription[] = [];

  constructor(
    private pedidosService: PedidosService,
    private authService: AuthService,
    private signalr: SignalrService,
    private notificaciones: NotificacionesService
  ) { }

  ngOnInit(): void {
    this.cargar();
    this.escucharPedidosNuevos();
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
    // La conexión no se cierra aquí: sirve para toda la sesión del vendedor,
    // y cerrarla al salir de esta pantalla obligaría a reconectar al volver
  }

  private escucharPedidosNuevos(): void {
    this.signalr.conectar();

    this.subs.push(
      this.signalr.conectado$.subscribe(c => this.enVivo = c)
    );

    this.subs.push(
      this.signalr.nuevoPedido$.subscribe(pedido => {
        // Puede llegar repetido tras una reconexión: se comprueba antes de
        // agregarlo, o el vendedor vería el mismo pedido dos veces
        if (this.pedidos.some(p => p.id === pedido.id)) return;

        this.pedidos = [this.aVista(pedido), ...this.pedidos]
          .sort((a, b) => b.numeroPedido - a.numeroPedido);

        this.notificaciones.exito(
          `Nuevo pedido #${pedido.numeroPedido} de ${pedido.clienteNombre || 'un cliente'}.`
        );
      })
    );
  }

  cargar(): void {
    const vendedorId = this.authService.getVendedorId() ?? '';
    this.cargando = true;
    this.error = false;

    this.pedidosService.getByVendedor(vendedorId).subscribe({
      next: (pedidos) => {
        this.pedidos = pedidos
          .map(p => this.aVista(p))
          .sort((a, b) => b.numeroPedido - a.numeroPedido);
        this.cargando = false;
      },
      error: () => {
        this.cargando = false;
        this.error = true;
      }
    });
  }

  // ── Dirección y mapa ─────────────────────────────────────
  private aVista(p: Pedido): PedidoVista {
    const original = p.direccionEntrega ?? '';
    const enlace = original.match(/https?:\/\/[^\s<>"]+/i);

    let url: string | null = null;
    let texto = original;

    if (enlace) {
      url = enlace[0].replace(/[.,;:!?)\]'»]+$/, '');
      texto = original
        .replace(enlace[0], '')
        .replace(/\s*[—-]?\s*Mapa:\s*$/i, '')
        .replace(/[\s,;:—-]+$/, '')
        .trim();
    } else if (original.trim()) {
      url = `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(original.trim())}`;
    }

    return {
      ...p,
      direccionTexto: texto || (enlace ? 'Ubicación compartida' : 'Sin dirección'),
      mapaUrl: url,
      tieneCoordenadas: !!enlace   // aquí significa "hay enlace exacto"
    };
  }

  // ── Filtros ──────────────────────────────────────────────
  get filtrados(): PedidoVista[] {
    const q = this.busqueda.trim().toLowerCase();
    return this.pedidos.filter(p => {
      if (this.filtro !== 'todos' && p.estado !== this.filtro) return false;
      if (!q) return true;
      return String(p.numeroPedido).includes(q)
        || (p.clienteNombre ?? '').toLowerCase().includes(q)
        || (p.clienteTelefono ?? '').includes(q);
    });
  }

  get visibles(): PedidoVista[] {
    return this.filtrados.slice(0, this.limite);
  }

  contar(filtro: Filtro): number {
    return filtro === 'todos'
      ? this.pedidos.length
      : this.pedidos.filter(p => p.estado === filtro).length;
  }

  setFiltro(filtro: Filtro): void {
    this.filtro = filtro;
    this.limite = 20;
  }

  verMas(): void {
    this.limite += 20;
  }

  etiqueta(estado: EstadoPedido): string {
    return this.estados.find(e => e.valor === estado)?.etiqueta ?? estado;
  }

  // ── Acciones ─────────────────────────────────────────────
  cambiarEstado(pedido: PedidoVista, nuevo: EstadoPedido): void {
    if (nuevo === pedido.estado) return;
    const anterior = pedido.estado;
    this.actualizandoId = pedido.id;

    this.pedidosService.actualizarEstado(pedido.id, nuevo).subscribe({
      next: () => {
        pedido.estado = nuevo;
        this.actualizandoId = '';
        this.notificaciones.exito(`Pedido #${pedido.numeroPedido}: ${this.etiqueta(nuevo)}.`);
      },
      error: () => {
        pedido.estado = anterior;
        this.actualizandoId = '';
        this.notificaciones.error('No se pudo cambiar el estado del pedido.');
      }
    });
  }

  abrirMapa(pedido: PedidoVista): void {
    if (pedido.mapaUrl) window.open(pedido.mapaUrl, '_blank', 'noopener');
  }

  whatsappUrl(pedido: PedidoVista): string {
    const tel = (pedido.clienteTelefono ?? '').replace(/\D/g, '');
    return `https://wa.me/${tel}`;
  }

  abrirAviso(pedido: PedidoVista): void {
    this.pedidoAviso = pedido;
    this.textoAviso = '';
  }

  contarAvisos(pedido: PedidoVista): number {
    return pedido.avisos?.length ?? 0;
  }

  cerrarAviso(): void {
    if (this.enviandoAviso) return;
    this.pedidoAviso = null;
    this.textoAviso = '';
  }

  usarPlantilla(texto: string): void {
    this.textoAviso = texto;
  }

  enviarAviso(): void {
    const pedido = this.pedidoAviso;
    const mensaje = this.textoAviso.trim();
    if (!pedido || this.enviandoAviso) return;

    if (mensaje.length < 3) {
      this.notificaciones.advertencia('Escribe el mensaje que quieres enviar al cliente.');
      return;
    }

    this.enviandoAviso = true;
    this.pedidosService.enviarAviso(pedido.id, mensaje).subscribe({
      next: ({ aviso, enviado }) => {
        pedido.avisos = [aviso, ...(pedido.avisos ?? [])];
        this.enviandoAviso = false;
        this.pedidoAviso = null;
        this.textoAviso = '';
        if (enviado) {
          this.notificaciones.exito(`Aviso enviado al cliente del pedido #${pedido.numeroPedido}.`);
        } else {
          this.notificaciones.advertencia(
            'El aviso se guardó, pero no se pudo enviar por WhatsApp. Revisa que el bot esté en línea.'
          );
        }
      },
      error: () => {
        this.enviandoAviso = false;
        this.notificaciones.error('No se pudo enviar el aviso. Intenta de nuevo.');
      }
    });
  }

  trackById(_: number, p: PedidoVista): string {
    return p.id;
  }
}