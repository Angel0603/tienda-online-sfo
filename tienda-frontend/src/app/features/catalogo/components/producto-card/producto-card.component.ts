import { Component, Input, OnInit, OnDestroy } from '@angular/core';
import { Subscription } from 'rxjs';
import { Producto } from '../../../../core/models/producto.model';
import { CarritoService } from '../../../../core/services/carrito.service';
import { VendedoresService } from '../../../../core/services/vendedores.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-producto-card',
  templateUrl: './producto-card.component.html',
  styleUrls: ['./producto-card.component.scss']
})
export class ProductoCardComponent implements OnInit, OnDestroy {
  @Input() producto!: Producto;
  cantidad = 1;

  /**
   * Nombre del vendedor dueño del producto.
   *
   * El catálogo mezcla los productos de todos, y cada vendedor entrega por su
   * cuenta: la compra se divide en un pedido por vendedor. Mostrarlo aquí evita
   * que el cliente se entere de eso hasta llegar al carrito.
   */
  nombreVendedor = '';

  private sub?: Subscription;

  constructor(
    private carritoService: CarritoService,
    private vendedoresService: VendedoresService,
    private notificaciones: NotificacionesService
  ) { }

  ngOnInit(): void {
    // La lista va cacheada en el servicio, así que esto no pega al backend
    // una vez por tarjeta.
    this.sub = this.vendedoresService.getMapa().subscribe({
      next: (mapa) => {
        this.nombreVendedor = mapa.get(this.producto?.vendedorId)?.nombre ?? '';
      },
      error: () => this.nombreVendedor = ''
    });
  }

  /**
   * Cuántas piezas más se pueden pedir, contando las que ya están en el
   * carrito. Null si el producto no lleva inventario.
   */
  get restante(): number | null {
    const existencias = this.producto?.existencias;
    if (existencias == null) return null;

    return Math.max(0, existencias - this.carritoService.cantidadDe(this.producto.id));
  }

  /** True cuando ya no se puede subir más: no tiene caso dejar tocar el +. */
  get enElTope(): boolean {
    const r = this.restante;
    return r != null && this.cantidad >= r;
  }

  /** True cuando lo que hay ya está todo en el carrito. */
  get todoEnCarrito(): boolean {
    return this.restante === 0;
  }

  incrementar(): void {
    if (this.enElTope) return;
    this.cantidad++;
  }

  decrementar(): void {
    if (this.cantidad > 1) this.cantidad--;
  }

  /**
   * True cuando ya alcanza el precio de mayoreo.
   *
   * Cuentan las piezas del mismo producto que ya van en el carrito, de
   * cualquier color, más las que se están por agregar: tres audífonos del
   * mismo modelo son tres piezas aunque sean de colores distintos.
   */
  get esMayoreo(): boolean {
    if (this.producto.cantidadMayoreo <= 0) return false;

    const enCarrito = this.carritoService.piezasDeGrupo(this.producto.grupoId);

    return this.cantidad + enCarrito >= this.producto.cantidadMayoreo;
  }

  agregarAlCarrito(): void {
    // Misma regla que CarritoService: sin cantidad mínima no hay mayoreo.
    // Antes, un producto con precio de mayoreo y cantidadMayoreo en 0 cumplía
    // la condición desde la primera pieza y se vendía siempre a precio de mayoreo.
    const precio = this.esMayoreo
      ? this.producto.precioMayoreo
      : this.producto.precioMenudeo;

    const resultado = this.carritoService.agregar({
      id: this.producto.id,
      nombre: this.producto.nombre,
      precio,
      precioMenudeo: this.producto.precioMenudeo,
      precioMayoreo: this.producto.precioMayoreo,
      cantidadMayoreo: this.producto.cantidadMayoreo,
      cantidad: this.cantidad,
      imagenUrl: this.producto.imagenUrl,
      // Con varios vendedores, el carrito se agrupa por este campo
      vendedorId: this.producto.vendedorId,
      // Para que el carrito sume las piezas de todos los colores al hacer precio
      grupoId: this.producto.grupoId,
      // Para que el carrito tampoco deje subir de aquí
      existencias: this.producto.existencias
    });

    // Si hubo que recortar se dice: cambiar el número en silencio es peor que
    // no dejar agregar
    if (resultado.topado) {
      this.notificaciones.advertencia(
        `Solo quedan ${this.producto.existencias} de «${this.producto.nombre}». ` +
        'Eso es lo que quedó en tu carrito.'
      );
    }

    this.cantidad = 1;
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }
}
