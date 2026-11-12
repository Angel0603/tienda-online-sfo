import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

export interface ProductoCarrito {
  id: string;
  nombre: string;
  precio: number;
  precioMenudeo: number;
  precioMayoreo: number;
  cantidadMayoreo: number;
  cantidad: number;
  imagenUrl: string;
  /** Vendedor dueño del producto. El carrito se agrupa por este campo. */
  vendedorId: string;
}

/** Los productos de un vendedor dentro del carrito. Cada grupo es un pedido aparte. */
export interface GrupoCarrito {
  vendedorId: string;
  nombre: string;
  whatsappNumero: string;
  items: ProductoCarrito[];
  subtotal: number;
}

@Injectable({
  providedIn: 'root'
})
export class CarritoService {
  private items = new BehaviorSubject<ProductoCarrito[]>([]);
  private total = new BehaviorSubject<number>(0);

  items$ = this.items.asObservable();
  totalItems$ = this.total.asObservable();

  agregar(producto: ProductoCarrito): void {
    const actuales = this.items.getValue();
    const existente = actuales.find(p => p.id === producto.id);

    if (existente) {
      existente.cantidad += producto.cantidad;
      existente.precio = this.calcularPrecio(
        existente, producto.precioMenudeo, producto.precioMayoreo, producto.cantidadMayoreo
      );
      this.items.next([...actuales]);
    } else {
      this.items.next([...actuales, producto]);
    }

    this.actualizarTotal();
  }

  eliminar(id: string): void {
    const filtrados = this.items.getValue().filter(p => p.id !== id);
    this.items.next(filtrados);
    this.actualizarTotal();
  }

  actualizarCantidad(id: string, cantidad: number, precioMenudeo?: number,
                     precioMayoreo?: number, cantidadMayoreo?: number): void {
    const actuales = this.items.getValue();
    const producto = actuales.find(p => p.id === id);
    if (producto) {
      producto.cantidad = cantidad;
      if (precioMenudeo !== undefined && precioMayoreo !== undefined && cantidadMayoreo !== undefined) {
        producto.precio = this.calcularPrecio(producto, precioMenudeo, precioMayoreo, cantidadMayoreo);
      }
      this.items.next([...actuales]);
      this.actualizarTotal();
    }
  }

  private calcularPrecio(item: ProductoCarrito, precioMenudeo: number,
                         precioMayoreo: number, cantidadMayoreo: number): number {
    return cantidadMayoreo > 0 && item.cantidad >= cantidadMayoreo ? precioMayoreo : precioMenudeo;
  }

  vaciar(): void {
    this.items.next([]);
    this.actualizarTotal();
  }

  /** Quita del carrito los productos de un vendedor, cuando su pedido ya se cerró. */
  vaciarVendedor(vendedorId: string): void {
    const restantes = this.items.getValue().filter(p => p.vendedorId !== vendedorId);
    this.items.next(restantes);
    this.actualizarTotal();
  }

  /** Total del carrito completo, de todos los vendedores. */
  calcularTotal(): number {
    return this.items.getValue().reduce((acc, p) => acc + p.precio * p.cantidad, 0);
  }

  /**
   * Agrupa el carrito por vendedor. El nombre y el número salen del mapa que
   * se pasa (lo trae VendedoresService); si un vendedor no está en el mapa, su
   * grupo queda sin número y la tienda no muestra su botón de WhatsApp.
   */
  agrupar(vendedores: Map<string, { nombre: string; whatsappNumero: string }>): GrupoCarrito[] {
    const grupos = new Map<string, GrupoCarrito>();

    for (const item of this.items.getValue()) {
      let grupo = grupos.get(item.vendedorId);
      if (!grupo) {
        const datos = vendedores.get(item.vendedorId);
        grupo = {
          vendedorId: item.vendedorId,
          nombre: datos?.nombre ?? 'Vendedor',
          whatsappNumero: datos?.whatsappNumero ?? '',
          items: [],
          subtotal: 0
        };
        grupos.set(item.vendedorId, grupo);
      }
      grupo.items.push(item);
      grupo.subtotal += item.precio * item.cantidad;
    }

    return [...grupos.values()].sort((a, b) => a.nombre.localeCompare(b.nombre));
  }

  /**
   * Enlace de WhatsApp para pedirle a UN vendedor. El mensaje lleva solo sus
   * productos y el código del carrito, que es el mismo para todos los grupos:
   * el bot de cada vendedor usa ese código y toma únicamente lo que le toca.
   */
  generarMensajeWhatsapp(grupo: GrupoCarrito, codigo: string): string {
    if (!grupo.whatsappNumero || grupo.items.length === 0) return '';

    let mensaje = 'Hola, quiero hacer un pedido:\n\n';

    grupo.items.forEach(p => {
      mensaje += `• ${p.cantidad}x ${p.nombre} — $${p.precio}\n`;
    });

    mensaje += `\n*Total: $${grupo.subtotal.toFixed(2)}*`;
    mensaje += `\n\nCódigo de pedido: *${codigo}*`;

    const numero = grupo.whatsappNumero.replace(/\D/g, '');
    // El backend guarda 10 dígitos; wa.me necesita la lada del país
    const conLada = numero.length === 10 ? `52${numero}` : numero;

    return `https://wa.me/${conLada}?text=${encodeURIComponent(mensaje)}`;
  }

  private actualizarTotal(): void {
    const total = this.items.getValue()
      .reduce((acc, p) => acc + p.cantidad, 0);
    this.total.next(total);
  }
}
