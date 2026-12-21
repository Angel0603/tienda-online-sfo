import { Component, OnInit, OnDestroy } from '@angular/core';
import { Location } from '@angular/common';
import { Router } from '@angular/router';
import { Subscription, forkJoin, of } from 'rxjs';
import { catchError, map } from 'rxjs/operators';
import {
  CarritoService, ProductoCarrito, GrupoCarrito, DatosCatalogo
} from '../../../../core/services/carrito.service';
import { CarritoTemporalService } from '../../../../core/services/carrito-temporal.service';
import { ProductosService } from '../../../../core/services/productos.service';
import { VendedoresService, DatosVendedor  } from '../../../../core/services/vendedores.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { Miga } from '../../../../shared/components/migas/migas.component';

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

  /**
   * Los productos con los que se guardó ese código.
   *
   * Sirve para notar que el carrito cambió después de guardarlo: el cliente
   * puede volver al catálogo y agregar algo antes de mandar el mensaje, y el
   * bot lee del backend, no del texto que ve en pantalla.
   */
  private firmaGuardada = '';

  /** Vendedores a los que ya se les abrió el chat con este código. */
  pedidos = new Set<string>();

  private vendedores = new Map<string, DatosVendedor>();
  private subs: Subscription[] = [];

  /** True mientras se comprueba contra el catálogo al entrar. */
  revisando = false;

  readonly migas: Miga[] = [
    { texto: 'Inicio', enlace: '/' },
    { texto: 'Catálogo', enlace: '/catalogo' },
    { texto: 'Tu carrito' }
  ];

  constructor(
    private carritoService: CarritoService,
    private carritoTemporalService: CarritoTemporalService,
    private productosService: ProductosService,
    private vendedoresService: VendedoresService,
    private notificaciones: NotificacionesService,
    private location: Location,
    private router: Router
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

    this.revisarContraCatalogo();
  }

  /**
   * Comprueba el carrito contra el catálogo al entrar.
   *
   * El carrito sobrevive a recargas y puede tener días. En ese tiempo los
   * precios pudieron cambiar, un producto pudo agotarse o dejar de venderse.
   * Más vale decirlo aquí que dejar que el cliente lo descubra cuando el
   * vendedor le conteste por WhatsApp.
   */
  private revisarContraCatalogo(): void {
    const ids = [...new Set(this.carritoService.actuales().map(i => i.id))];
    if (ids.length === 0) return;

    this.revisando = true;

    const consultas = ids.map(id =>
      this.productosService.getById(id).pipe(
        map(p => ({
          id,
          datos: {
            disponible: p.disponible,
            precioMenudeo: p.precioMenudeo,
            precioMayoreo: p.precioMayoreo,
            cantidadMayoreo: p.cantidadMayoreo,
            existencias: p.existencias
          } as DatosCatalogo
        })),
        catchError((e) => {
          // 404 significa que el producto ya no existe: se quita del carrito.
          // Cualquier otro error es de red, y entonces se deja como estaba:
          // ante una falla pasajera es mejor conservar el carrito que vaciarlo.
          if (e?.status === 404) {
            return of({
              id,
              datos: {
                disponible: false, precioMenudeo: 0, precioMayoreo: 0,
                cantidadMayoreo: 0, existencias: 0
              } as DatosCatalogo
            });
          }
          return of(null);
        })
      )
    );

    this.subs.push(
      forkJoin(consultas).subscribe({
        next: (respuestas) => {
          const catalogo = new Map<string, DatosCatalogo>();
          respuestas.forEach(r => { if (r) catalogo.set(r.id, r.datos); });

          const cambios = this.carritoService.sincronizar(catalogo);
          this.revisando = false;
          this.avisarDeCambios(cambios);
        },
        error: () => this.revisando = false
      })
    );
  }

  private avisarDeCambios(
    cambios: { quitados: string[]; ajustados: string[]; precios: string[] }
  ): void {
    const lineas: string[] = [];

    if (cambios.quitados.length)
      lineas.push(`Ya no está disponible: ${cambios.quitados.join(', ')}.`);

    if (cambios.ajustados.length)
      lineas.push(`Ajustamos la cantidad de: ${cambios.ajustados.join(', ')}.`);

    if (cambios.precios.length)
      lineas.push(`Cambió el precio de: ${cambios.precios.join(', ')}.`);

    if (lineas.length === 0) return;

    this.notificaciones.advertencia(
      'Tu carrito tenía tiempo guardado. ' + lineas.join(' ')
    );
  }

  private recalcular(): void {
    this.grupos = this.carritoService.agrupar(this.vendedores);
    this.total = this.carritoService.calcularTotal();
  }

  /**
   * Regresa a donde venía el cliente.
   *
   * Con el botón de atrás del navegador y no con un enlace al catálogo: así
   * conserva el filtro por vendedor, la categoría y hasta dónde había bajado.
   * Mandarlo al catálogo completo le hace repetir todo el camino.
   *
   * Si llegó directo al carrito desde un enlace no hay a dónde volver, y
   * entonces sí va al catálogo.
   */
  seguirComprando(): void {
    if (history.length > 1) this.location.back();
    else this.router.navigate(['/catalogo']);
  }

  get vacio(): boolean {
    return this.grupos.length === 0;
  }

  get variosVendedores(): boolean {
    return this.grupos.length > 1;
  }

  /** True si ya se llegó a las piezas que hay. Sin inventario, nunca. */
  enElTope(item: ProductoCarrito): boolean {
    return item.existencias != null && item.cantidad >= item.existencias;
  }

  incrementar(item: ProductoCarrito): void {
    if (this.enElTope(item)) {
      this.notificaciones.advertencia(
        `Solo quedan ${item.existencias} de «${item.nombre}».`
      );
      return;
    }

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
    this.firmaGuardada = '';
    this.pedidos.clear();
  }

  yaPedido(grupo: GrupoCarrito): boolean {
    return this.pedidos.has(grupo.vendedorId);
  }

  textoBoton(grupo: GrupoCarrito): string {
  if (this.enviandoDe === grupo.vendedorId) {
    return 'Preparando pedido...';
  }

  if (this.yaPedido(grupo)) {
    return 'Abrir conversación';
  }

  return 'Pedir por WhatsApp';
}

clasesBoton(grupo: GrupoCarrito): string {
  const base = `
    w-full flex items-center justify-center gap-2
    px-4 py-3 rounded-xl
    text-sm font-semibold
    border transition-all duration-200
    focus-visible:outline-none focus-visible:ring-2
    focus-visible:ring-offset-2 focus-visible:ring-offset-slate-900
  `;

  if (this.enviandoDe === grupo.vendedorId) {
    return base + `
      bg-amber-500/10 text-amber-300
      border-amber-400/20 cursor-wait
    `;
  }

  if (this.yaPedido(grupo)) {
    return base + `
      bg-emerald-500/10 text-emerald-300
      border-emerald-400/20
      hover:bg-emerald-500/20
      focus-visible:ring-emerald-400
    `;
  }

  return base + `
    bg-green-600 text-white
    border-green-500
    hover:bg-green-500
    shadow-sm shadow-green-900/20
    active:scale-[0.98]
    focus-visible:ring-green-400
  `;
}

  /**
   * Abre el chat del vendedor con sus productos y el código del carrito.
   *
   * El carrito se guarda en el primer grupo que se pide y los demás reutilizan
   * el mismo código. Si el cliente cambió el carrito desde entonces, antes de
   * abrir el chat se actualiza lo guardado: el bot lee del backend y si no
   * coincidiera, el pedido saldría con los productos de antes.
   *
   * El carrito no se vacía al abrir el chat, porque el cliente todavía tiene
   * que pedirles a los otros vendedores.
   */
  pedirPorWhatsapp(grupo: GrupoCarrito): void {
    if (this.enviandoDe) return;

    if (!grupo.whatsappNumero) {
      this.notificaciones.advertencia(
        `${grupo.nombre} no tiene un número de WhatsApp registrado. Intenta más tarde.`
      );
      return;
    }

    const items = this.carritoService.actuales();
    if (items.length === 0) return;

    const firma = this.firma(items);

    // El código vale mientras el carrito sea el mismo que se guardó
    if (this.codigo && firma === this.firmaGuardada) {
      this.abrirChat(grupo);
      return;
    }

    this.enviandoDe = grupo.vendedorId;

    const peticion = this.codigo
      ? this.carritoTemporalService.actualizar(this.codigo, items, this.total)
      : this.carritoTemporalService.guardar(items, this.total);

    peticion.subscribe({
      next: (res) => {
        this.codigo = res.codigo;
        this.firmaGuardada = firma;
        this.enviandoDe = '';
        this.abrirChat(grupo);
      },
      error: (e) => {
        this.enviandoDe = '';

        // 409: algún vendedor ya cerró su pedido con ese código, así que no se
        // puede reescribir. Lo nuevo se guarda aparte; el pedido que ya se hizo
        // se queda como estaba, que es lo correcto.
        if (this.codigo && e?.status === 409) {
          this.codigo = '';
          this.firmaGuardada = '';
          this.pedirPorWhatsapp(grupo);
          return;
        }

        this.notificaciones.error('No se pudo procesar el pedido. Intenta de nuevo.');
      }
    });
  }

  /** Qué productos y cuántos, sin importar el orden. */
  private firma(items: ProductoCarrito[]): string {
    return items.map(i => `${i.id}:${i.cantidad}`).sort().join('|');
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
