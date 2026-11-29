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
  comoLlegarUrl: string | null;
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

  /** Teléfono que se está bloqueando o desbloqueando ahora mismo. */
  bloqueandoTelefono = '';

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

    // El cliente corrigió su entrega: se reemplaza en su sitio, sin moverlo de
    // la lista ni volver a cargar. Que el aviso salte importa: el vendedor pudo
    // tener ese pedido ya anotado para salir a repartir.
    this.subs.push(
      this.signalr.pedidoActualizado$.subscribe(pedido => {
        const i = this.pedidos.findIndex(p => p.id === pedido.id);
        if (i < 0) return;

        this.pedidos[i] = this.aVista(pedido);
        this.pedidos = [...this.pedidos];

        this.notificaciones.advertencia(
          `El pedido #${pedido.numeroPedido} cambió sus datos de entrega.`
        );
      })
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

  /**
   * Prepara lo que la tarjeta necesita del pedido: el texto de la dirección y
   * los dos enlaces de mapa.
   *
   * El punto vive en latitud/longitud desde que el pedido lo guarda aparte. Los
   * pedidos de antes lo traen dentro del texto, en un enlace de Google, así que
   * de ahí se recupera: son las mismas coordenadas, solo que escondidas.
   *
   * Sin punto queda la búsqueda por el texto escrito, que en un municipio sin
   * nomenclatura acierta a medias. Por eso el botón dice "Buscar" y no "Abrir":
   * el vendedor tiene que saber que ese resultado puede estar equivocado.
   */
  /**
   * Deja de atender a ese número, o vuelve a atenderlo.
   *
   * El bloqueo es del número y no del pedido, así que al terminar se marcan de
   * una vez todas sus tarjetas: ver una bloqueada junto a otra del mismo señor
   * que no lo está sería desconcertante, y haría dudar de si funcionó.
   */
  async alternarBloqueo(p: PedidoVista): Promise<void> {
    if (this.bloqueandoTelefono) return;

    const quien = p.clienteNombre || 'este cliente';
    const telefono = p.clienteTelefono;

    const confirmado = p.clienteBloqueado
      ? await this.notificaciones.confirmarAccion(
          `¿Volver a atender a ${quien}?`,
          'El bot le responderá otra vez y podrá hacerte pedidos. ' +
          'Tarda hasta un minuto en surtir efecto.')
      : await this.notificaciones.confirmarAccion(
          `¿Dejar de atender a ${quien}?`,
          `El bot no volverá a contestarle al ${telefono} y no podrá hacerte ` +
          'más pedidos. Solo afecta a tu tienda, y se puede deshacer desde aquí mismo.');

    if (!confirmado) return;

    const bloqueando = !p.clienteBloqueado;

    const peticion = bloqueando
      ? this.pedidosService.bloquearYAvisar(p.id, telefono)
      : this.pedidosService.desbloquear(telefono);

    this.bloqueandoTelefono = telefono;

    peticion.subscribe({
      next: () => {
        this.bloqueandoTelefono = '';

        for (const otro of this.pedidos) {
          if (otro.clienteTelefono === telefono) otro.clienteBloqueado = bloqueando;
        }
        this.pedidos = [...this.pedidos];

        this.notificaciones.exito(bloqueando
          ? `Ya no le tomaremos pedidos a ${quien}.`
          : `${quien} vuelve a poder hacer pedidos.`);
      },
      error: (err) => {
        this.bloqueandoTelefono = '';
        this.notificaciones.error(
          err?.error?.message ??
          (bloqueando ? 'No se pudo bloquear a este cliente.'
                      : 'No se pudo desbloquear a este cliente.')
        );
      }
    });
  }

  private aVista(p: Pedido): PedidoVista {
    const original = (p.direccionEntrega ?? '').trim();
    const enlace = original.match(/https?:\/\/[^\s<>"]+/i);

    let texto = original;

    if (enlace) {
      texto = original
        .replace(enlace[0], '')
        .replace(/\s*[—-]?\s*Mapa:\s*$/i, '')
        .replace(/[\s,;:—-]+$/, '')
        .trim();
    }

    const punto = this.puntoDe(p, enlace?.[0]);

    let mapaUrl: string | null = null;
    let comoLlegarUrl: string | null = null;

    if (punto) {
      mapaUrl = `https://www.google.com/maps/search/?api=1&query=${punto}`;
      comoLlegarUrl = `https://www.google.com/maps/dir/?api=1&destination=${punto}`;
    } else if (texto) {
      const q = encodeURIComponent(texto);
      mapaUrl = `https://www.google.com/maps/search/?api=1&query=${q}`;
      comoLlegarUrl = `https://www.google.com/maps/dir/?api=1&destination=${q}`;
    }

    return {
      ...p,
      direccionTexto: texto || (punto ? 'Ubicación compartida' : 'Sin dirección'),
      mapaUrl,
      comoLlegarUrl,
      tieneCoordenadas: !!punto
    };
  }

  /** "lat,lng" del pedido, o del enlace viejo si venía dentro del texto. */
  private puntoDe(p: Pedido, enlaceViejo?: string): string | null {
    if (p.latitud != null && p.longitud != null) {
      return `${p.latitud},${p.longitud}`;
    }

    const coords = enlaceViejo?.match(/[?&]q=(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)/);

    return coords ? `${coords[1]},${coords[2]}` : null;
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

  /** Abre la navegación hacia el domicilio, que es lo que se usa al repartir. */
  comoLlegar(pedido: PedidoVista): void {
    if (pedido.comoLlegarUrl) window.open(pedido.comoLlegarUrl, '_blank', 'noopener');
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