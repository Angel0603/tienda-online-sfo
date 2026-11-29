import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';
import { DatosVendedor } from './vendedores.service';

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

  /**
   * Grupo del producto, cuando se vende en varias presentaciones.
   *
   * Sirve para el mayoreo: las piezas se cuentan sumando los colores del mismo
   * producto, no por color.
   */
  grupoId?: string | null;

  /**
   * Piezas que había cuando se agregó, o null si el producto no lleva
   * inventario.
   *
   * Sirve para no dejar pedir de más. Es una foto del momento: el backend
   * vuelve a revisar al crear el pedido, porque entre que el cliente llena el
   * carrito y escribe por WhatsApp, otro pudo llevarse las últimas.
   */
  existencias?: number | null;
}

/** Los productos de un vendedor dentro del carrito. Cada grupo es un pedido aparte. */
export interface GrupoCarrito {
  vendedorId: string;
  nombre: string;
  whatsappNumero: string;
  items: ProductoCarrito[];
  subtotal: number;

  /** Monto mínimo de este vendedor para llevarlo a domicilio, o null. */
  pedidoMinimo: number | null;

  /**
   * Lo que falta para alcanzar ese mínimo. 0 cuando ya se alcanzó o cuando no
   * hay mínimo que alcanzar.
   */
  faltaParaMinimo: number;
}

/** Lo que se necesita saber de un producto para revisar si el carrito sigue al día. */
export interface DatosCatalogo {
  disponible: boolean;
  precioMenudeo: number;
  precioMayoreo: number;
  cantidadMayoreo: number;
  existencias?: number | null;
}

/** Qué cambió al sincronizar, para poder decírselo al cliente. */
export interface CambiosCarrito {
  quitados: string[];
  ajustados: string[];
  precios: string[];
}

const CLAVE = 'carrito-sfo';

/**
 * Cuánto se conserva un carrito guardado.
 *
 * 48 horas, igual que el carrito temporal del backend: un carrito más viejo
 * que eso ya no se puede convertir en pedido, y revivirlo solo confundiría.
 */
const VIDA_MS = 48 * 60 * 60 * 1000;

@Injectable({
  providedIn: 'root'
})
export class CarritoService {
  private items = new BehaviorSubject<ProductoCarrito[]>(leerGuardado());
  private total = new BehaviorSubject<number>(0);

  items$ = this.items.asObservable();
  totalItems$ = this.total.asObservable();

  constructor() {
    // El total se calcula sobre lo que se haya recuperado del navegador
    this.actualizarTotal();
  }

  /**
   * Publica el carrito y lo guarda en el navegador.
   *
   * Todo cambio pasa por aquí: si alguno se saltara este paso, el carrito
   * guardado y el de la pantalla dirían cosas distintas.
   */
  private emitir(items: ProductoCarrito[]): void {
    this.items.next(items);
    this.actualizarTotal();
    guardar(items);
  }

  /**
   * Agrega al carrito, sin pasarse de las existencias.
   *
   * Devuelve cuánto quedó y si hubo que recortar, para que la pantalla lo pueda
   * decir en vez de cambiar el número en silencio.
   */
  agregar(producto: ProductoCarrito): { cantidad: number; topado: boolean } {
    const actuales = this.items.getValue();
    const existente = actuales.find(p => p.id === producto.id);
    const tope = producto.existencias;

    if (existente) {
      const pedida = existente.cantidad + producto.cantidad;
      const final = this.topar(pedida, tope);

      existente.cantidad = final;
      existente.existencias = tope;
      existente.precio = this.calcularPrecio(
        existente, producto.precioMenudeo, producto.precioMayoreo, producto.cantidadMayoreo
      );
      this.recalcularGrupo(existente.grupoId);
      this.emitir([...actuales]);

      return { cantidad: final, topado: final < pedida };
    }

    const final = this.topar(producto.cantidad, tope);
    const nuevo = { ...producto, cantidad: final };

    // Se mete a la lista antes de calcular, porque su propio precio depende de
    // cuántas piezas suma el grupo contándolo a él
    this.items.next([...actuales, nuevo]);
    nuevo.precio = this.calcularPrecio(
      nuevo, producto.precioMenudeo, producto.precioMayoreo, producto.cantidadMayoreo
    );
    this.recalcularGrupo(nuevo.grupoId);

    this.emitir(this.items.getValue());

    return { cantidad: final, topado: final < producto.cantidad };
  }

  /**
   * El carrito tal como está ahora, sin suscribirse.
   *
   * Evita el truco de suscribirse y desuscribirse de inmediato para leer un
   * valor, que funciona pero se lee como un error.
   */
  actuales(): ProductoCarrito[] {
    return this.items.getValue();
  }

  /** Cuántas piezas de este producto ya están en el carrito. */
  cantidadDe(id: string): number {
    return this.items.getValue().find(p => p.id === id)?.cantidad ?? 0;
  }

  /** La cantidad pedida, recortada a lo que hay. Sin inventario, no se recorta. */
  private topar(cantidad: number, existencias?: number | null): number {
    if (existencias == null) return Math.max(1, cantidad);
    return Math.max(1, Math.min(cantidad, existencias));
  }

  eliminar(id: string): void {
    const quitado = this.items.getValue().find(p => p.id === id);

    this.items.next(this.items.getValue().filter(p => p.id !== id));

    // Quitar un color puede dejar al resto por debajo del mayoreo
    this.recalcularGrupo(quitado?.grupoId);

    this.emitir(this.items.getValue());
  }

  actualizarCantidad(id: string, cantidad: number, precioMenudeo?: number,
                     precioMayoreo?: number, cantidadMayoreo?: number): void {
    const actuales = this.items.getValue();
    const producto = actuales.find(p => p.id === id);
    if (producto) {
      // También aquí: los botones + y − del carrito pasan por este método
      producto.cantidad = this.topar(cantidad, producto.existencias);
      if (precioMenudeo !== undefined && precioMayoreo !== undefined && cantidadMayoreo !== undefined) {
        producto.precio = this.calcularPrecio(producto, precioMenudeo, precioMayoreo, cantidadMayoreo);
      }

      // Cambiar la cantidad de un color puede sacar o meter en mayoreo a sus
      // hermanos, así que se repasan todos
      this.recalcularGrupo(producto.grupoId);
      this.emitir([...actuales]);
    }
  }

  /**
   * El precio que toca según las piezas que se llevan.
   *
   * Las piezas se cuentan por grupo: tres audífonos del mismo modelo son tres,
   * aunque uno sea morado y dos verdes. Contarlo por color obligaría al cliente
   * a llevarse tres iguales para que le hicieran precio, que no es como se
   * vende en el mostrador.
   */
  private calcularPrecio(item: ProductoCarrito, precioMenudeo: number,
                         precioMayoreo: number, cantidadMayoreo: number): number {
    return cantidadMayoreo > 0 && this.piezasDelGrupo(item) >= cantidadMayoreo
      ? precioMayoreo
      : precioMenudeo;
  }

  /**
   * Piezas de un grupo que ya están en el carrito.
   *
   * La usan el catálogo y el detalle para saber si, con lo que el cliente va a
   * agregar, ya alcanza el mayoreo.
   */
  piezasDeGrupo(grupoId: string | null | undefined): number {
    if (!grupoId) return 0;

    return this.items.getValue()
      .filter(p => p.grupoId === grupoId)
      .reduce((suma, p) => suma + p.cantidad, 0);
  }

  /** Piezas que suma el producto contando todas sus presentaciones. */
  piezasDelGrupo(item: ProductoCarrito): number {
    if (!item.grupoId) return item.cantidad;

    return this.items.getValue()
      .filter(p => p.grupoId === item.grupoId)
      .reduce((suma, p) => suma + p.cantidad, 0);
  }

  /**
   * Vuelve a poner el precio a todos los productos del grupo.
   *
   * Hace falta porque agregar un color puede cambiarle el precio a los otros:
   * si con dos morados no había mayoreo y entra uno verde, los tres bajan.
   */
  private recalcularGrupo(grupoId: string | null | undefined): void {
    if (!grupoId) return;

    const actuales = this.items.getValue();

    actuales
      .filter(p => p.grupoId === grupoId)
      .forEach(p => {
        p.precio = this.calcularPrecio(p, p.precioMenudeo, p.precioMayoreo, p.cantidadMayoreo);
      });
  }

  vaciar(): void {
    this.emitir([]);
  }

  /** Quita del carrito los productos de un vendedor, cuando su pedido ya se cerró. */
  vaciarVendedor(vendedorId: string): void {
    this.emitir(this.items.getValue().filter(p => p.vendedorId !== vendedorId));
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
  agrupar(vendedores: Map<string, DatosVendedor>): GrupoCarrito[] {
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
          subtotal: 0,
          // El mínimo solo cuenta si el vendedor reparte: al que solo entrega
          // en su local no le falta nada para nada
          pedidoMinimo: datos?.haceEntregas ? (datos.pedidoMinimo ?? null) : null,
          faltaParaMinimo: 0
        };
        grupos.set(item.vendedorId, grupo);
      }
      grupo.items.push(item);
      grupo.subtotal += item.precio * item.cantidad;
    }

    // Lo que falta se calcula al final, cuando el subtotal ya está completo
    for (const grupo of grupos.values()) {
      grupo.faltaParaMinimo = grupo.pedidoMinimo
        ? Math.max(0, grupo.pedidoMinimo - grupo.subtotal)
        : 0;
    }

    return [...grupos.values()].sort((a, b) => a.nombre.localeCompare(b.nombre));
  }

  /**
   * Lo que el cliente lleva de un vendedor, sin agrupar todo el carrito.
   *
   * Lo usa el detalle de un producto para decir cuánto falta para el mínimo de
   * ese vendedor: ahí no hay grupos, solo un producto y su tienda.
   */
  subtotalDe(vendedorId: string): number {
    return this.items.getValue()
      .filter(i => i.vendedorId === vendedorId)
      .reduce((suma, i) => suma + i.precio * i.cantidad, 0);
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

  /**
   * Pone el carrito al día con el catálogo.
   *
   * Un carrito recuperado del navegador puede tener días: los precios pudieron
   * cambiar, un producto pudo agotarse o dejar de venderse. Mostrarlo tal cual
   * sería prometerle al cliente algo que ya no es cierto, y el backend lo
   * rechazaría al final, después de toda la conversación en WhatsApp.
   *
   * Solo toca los productos que vienen en el mapa. Los que no se pudieron
   * consultar se dejan como están: ante un fallo de red es mejor conservar el
   * carrito que vaciarlo.
   */
  sincronizar(catalogo: Map<string, DatosCatalogo>): CambiosCarrito {
    const cambios: CambiosCarrito = { quitados: [], ajustados: [], precios: [] };

    const resultado: ProductoCarrito[] = [];

    for (const item of this.items.getValue()) {
      const datos = catalogo.get(item.id);

      // No se pudo consultar: se deja igual
      if (!datos) {
        resultado.push(item);
        continue;
      }

      if (!datos.disponible || datos.existencias === 0) {
        cambios.quitados.push(item.nombre);
        continue;
      }

      const actualizado: ProductoCarrito = {
        ...item,
        precioMenudeo: datos.precioMenudeo,
        precioMayoreo: datos.precioMayoreo,
        cantidadMayoreo: datos.cantidadMayoreo,
        existencias: datos.existencias
      };

      if (datos.existencias != null && actualizado.cantidad > datos.existencias) {
        actualizado.cantidad = datos.existencias;
        cambios.ajustados.push(`${item.nombre} (quedan ${datos.existencias})`);
      }

      const precioNuevo = this.calcularPrecio(
        actualizado, datos.precioMenudeo, datos.precioMayoreo, datos.cantidadMayoreo
      );

      if (precioNuevo !== item.precio) cambios.precios.push(item.nombre);
      actualizado.precio = precioNuevo;

      resultado.push(actualizado);
    }

    this.emitir(resultado);

    return cambios;
  }

  private actualizarTotal(): void {
    const total = this.items.getValue()
      .reduce((acc, p) => acc + p.cantidad, 0);
    this.total.next(total);
  }
}

// ── Guardado en el navegador ────────────────────────────────────────────────

interface CarritoGuardado {
  guardadoEn: number;
  items: ProductoCarrito[];
}

/**
 * Lee el carrito guardado, si no ha caducado.
 *
 * Todo va dentro de try/catch: el almacenamiento del navegador puede estar
 * bloqueado (modo privado, permisos), lleno, o traer datos de una versión
 * anterior de la app. Ninguno de esos casos debe impedir que la tienda abra.
 */
function leerGuardado(): ProductoCarrito[] {
  try {
    const crudo = localStorage.getItem(CLAVE);
    if (!crudo) return [];

    const guardado = JSON.parse(crudo) as CarritoGuardado;

    if (!guardado?.items?.length || !Array.isArray(guardado.items)) return [];

    if (Date.now() - (guardado.guardadoEn ?? 0) > VIDA_MS) {
      localStorage.removeItem(CLAVE);
      return [];
    }

    // Se exige lo mínimo para que el carrito funcione: un id, un vendedor y
    // una cantidad. Así un formato viejo no rompe la pantalla.
    return guardado.items.filter(i =>
      i && typeof i.id === 'string' && typeof i.vendedorId === 'string'
      && typeof i.cantidad === 'number' && i.cantidad > 0
    );
  } catch {
    return [];
  }
}

function guardar(items: ProductoCarrito[]): void {
  try {
    if (items.length === 0) {
      localStorage.removeItem(CLAVE);
      return;
    }

    const guardado: CarritoGuardado = { guardadoEn: Date.now(), items };
    localStorage.setItem(CLAVE, JSON.stringify(guardado));
  } catch {
    // Sin almacenamiento el carrito sigue funcionando, solo no sobrevive a
    // una recarga: es justo como estaba antes de esto
  }
}
