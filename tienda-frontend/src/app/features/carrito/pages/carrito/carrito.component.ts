import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subscription } from 'rxjs';
import { CarritoService, ProductoCarrito, GrupoCarrito } from '../../../../core/services/carrito.service';
import { CarritoTemporalService } from '../../../../core/services/carrito-temporal.service';
import { VendedoresService } from '../../../../core/services/vendedores.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-carrito',
  templateUrl: './carrito.component.html',
  styleUrls: ['./carrito.component.scss']
})
export class CarritoComponent implements OnInit, OnDestroy {
  /**
   * El carrito mostrado por vendedor. Un carrito puede tener productos de varios
   * vendedores y cada uno entrega por su cuenta, así que cada grupo se convierte
   * en un pedido aparte, con su propio chat de WhatsApp.
   */
  grupos: GrupoCarrito[] = [];
  total = 0;

  /** vendedorId del grupo que se está enviando, para deshabilitar solo ese botón. */
  enviandoDe = '';

  /**
   * Código del carrito ya guardado. Se guarda una sola vez: el mismo código sirve
   * para todos los vendedores, y así el cliente no se confunde con varios.
   */
  private codigo = '';

  /** Vendedores a los que ya se les abrió el chat con este código. */
  pedidos = new Set<string>();

  private vendedores = new Map<string, { nombre: string; whatsappNumero: string }>();
  private subs: Subscription[] = [];

  constructor(
    private carritoService: CarritoService,
    private carritoTemporalService: CarritoTemporalService,
    private vendedoresService: VendedoresService,
    private notificaciones: NotificacionesService
  ) {}

  ngOnInit(): void {
    // Primero los vendedores (nombre y número), luego se agrupa cada vez que el
    // carrito cambia. Si falla, el carrito se muestra igual pero sin botón.
    this.subs.push(
      this.vendedoresService.getMapa().subscribe({
        next: (mapa) => {
          this.vendedores = mapa;
          this.recalcular();
        },
        error: () => {
          this.notificaciones.error('No se pudo cargar la información de los vendedores.');
          this.recalcular();
        }
      })
    );

    this.subs.push(
      this.carritoService.items$.subscribe(() => this.recalcular())
    );
  }

  private recalcular(): void {
    this.grupos = this.carritoService.agrupar(this.vendedores);
    this.total = this.carritoService.calcularTotal();
  }

  get vacio(): boolean {
    return this.grupos.length === 0;
  }

  get variosVendedores(): boolean {
    return this.grupos.length > 1;
  }

  incrementar(item: ProductoCarrito): void {
    this.carritoService.actualizarCantidad(
      item.id,
      item.cantidad + 1,
      item.precioMenudeo,
      item.precioMayoreo,
      item.cantidadMayoreo
    );
  }

  decrementar(item: ProductoCarrito): void {
    if (item.cantidad > 1) {
      this.carritoService.actualizarCantidad(
        item.id,
        item.cantidad - 1,
        item.precioMenudeo,
        item.precioMayoreo,
        item.cantidadMayoreo
      );
    }
  }

  eliminar(id: string): void {
    this.carritoService.eliminar(id);
  }

  async vaciar(): Promise<void> {
    const confirmado = await this.notificaciones.confirmarAccion(
      '¿Vaciar el carrito?',
      'Se quitarán todos los productos, de todos los vendedores.'
    );
    if (!confirmado) return;

    this.carritoService.vaciar();
    this.codigo = '';
    this.pedidos.clear();
  }

  yaPedido(grupo: GrupoCarrito): boolean {
    return this.pedidos.has(grupo.vendedorId);
  }

  textoBoton(grupo: GrupoCarrito): string {
    if (this.enviandoDe === grupo.vendedorId) return 'Preparando pedido...';
    if (this.yaPedido(grupo)) return '✓ Chat abierto — abrir de nuevo';
    return `📲 Pedir a ${grupo.nombre}`;
  }

  /**
   * Abre el chat del vendedor con sus productos y el código del carrito.
   *
   * El carrito se guarda una sola vez, en el primer grupo que se pide; los demás
   * reutilizan el mismo código. El carrito no se vacía al abrir el chat, porque
   * el cliente todavía tiene que pedirles a los otros vendedores.
   */
  pedirPorWhatsapp(grupo: GrupoCarrito): void {
    if (this.enviandoDe) return;

    if (!grupo.whatsappNumero) {
      this.notificaciones.advertencia(
        `${grupo.nombre} no tiene un número de WhatsApp registrado. Intenta más tarde.`
      );
      return;
    }

    // Ya hay código: no se vuelve a guardar el carrito
    if (this.codigo) {
      this.abrirChat(grupo);
      return;
    }

    let items: ProductoCarrito[] = [];
    this.carritoService.items$.subscribe(i => items = i).unsubscribe();
    if (items.length === 0) return;

    this.enviandoDe = grupo.vendedorId;

    this.carritoTemporalService.guardar(items, this.total).subscribe({
      next: (res) => {
        this.codigo = res.codigo;
        this.enviandoDe = '';
        this.abrirChat(grupo);
      },
      error: () => {
        this.enviandoDe = '';
        this.notificaciones.error('No se pudo procesar el pedido. Intenta de nuevo.');
      }
    });
  }

  private abrirChat(grupo: GrupoCarrito): void {
    const url = this.carritoService.generarMensajeWhatsapp(grupo, this.codigo);
    if (!url) {
      this.notificaciones.error('No se pudo armar el enlace de WhatsApp.');
      return;
    }

    this.pedidos.add(grupo.vendedorId);
    window.open(url, '_blank');
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }
}
