import { Component, Input, OnInit, OnDestroy } from '@angular/core';
import { Subscription } from 'rxjs';
import { Producto } from '../../../../core/models/producto.model';
import { CarritoService } from '../../../../core/services/carrito.service';
import { VendedoresService } from '../../../../core/services/vendedores.service';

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
    private vendedoresService: VendedoresService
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

  incrementar(): void {
    this.cantidad++;
  }

  decrementar(): void {
    if (this.cantidad > 1) this.cantidad--;
  }

  /** True cuando la cantidad elegida ya alcanza el precio de mayoreo. */
  get esMayoreo(): boolean {
    return this.producto.cantidadMayoreo > 0
      && this.cantidad >= this.producto.cantidadMayoreo;
  }

  agregarAlCarrito(): void {
    // Misma regla que CarritoService: sin cantidad mínima no hay mayoreo.
    // Antes, un producto con precio de mayoreo y cantidadMayoreo en 0 cumplía
    // la condición desde la primera pieza y se vendía siempre a precio de mayoreo.
    const precio = this.esMayoreo
      ? this.producto.precioMayoreo
      : this.producto.precioMenudeo;

    this.carritoService.agregar({
      id: this.producto.id,
      nombre: this.producto.nombre,
      precio,
      precioMenudeo: this.producto.precioMenudeo,
      precioMayoreo: this.producto.precioMayoreo,
      cantidadMayoreo: this.producto.cantidadMayoreo,
      cantidad: this.cantidad,
      imagenUrl: this.producto.imagenUrl,
      // Con varios vendedores, el carrito se agrupa por este campo
      vendedorId: this.producto.vendedorId
    });

    this.cantidad = 1;
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
  }
}
