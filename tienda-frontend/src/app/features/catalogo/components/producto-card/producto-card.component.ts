import { Component, Input } from '@angular/core';
import { Producto } from '../../../../core/models/producto.model';
import { CarritoService } from '../../../../core/services/carrito.service';

@Component({
  selector: 'app-producto-card',
  templateUrl: './producto-card.component.html',
  styleUrls: ['./producto-card.component.scss']
})
export class ProductoCardComponent {
  @Input() producto!: Producto;
  cantidad = 1;

  constructor(private carritoService: CarritoService) { }

  incrementar(): void {
    this.cantidad++;
  }

  decrementar(): void {
    if (this.cantidad > 1) this.cantidad--;
  }

  agregarAlCarrito(): void {
    // Misma regla que CarritoService: sin cantidad mínima no hay mayoreo.
    // Antes, un producto con precio de mayoreo y cantidadMayoreo en 0 cumplía
    // la condición desde la primera pieza y se vendía siempre a precio de mayoreo.
    const precio = this.producto.cantidadMayoreo > 0
      && this.cantidad >= this.producto.cantidadMayoreo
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
}
