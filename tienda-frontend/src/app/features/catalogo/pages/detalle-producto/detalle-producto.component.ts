import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { Producto } from '../../../../core/models/producto.model';
import { DetalleProducto, OpcionGrupo } from '../../../../core/models/detalle-producto.model';
import { ProductosService } from '../../../../core/services/productos.service';
import { CarritoService } from '../../../../core/services/carrito.service';
import { VendedoresService, DatosVendedor } from '../../../../core/services/vendedores.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { Miga } from '../../../../shared/components/migas/migas.component';

@Component({
  selector: 'app-detalle-producto',
  templateUrl: './detalle-producto.component.html',
  styleUrls: ['./detalle-producto.component.scss']
})
export class DetalleProductoComponent implements OnInit, OnDestroy {
  detalle: DetalleProducto | null = null;
  producto: Producto | null = null;

  cargando = true;
  noExiste = false;

  cantidad = 1;
  nombreVendedor = '';

  /** El vendedor de este producto: su nombre, si reparte y su mínimo. */
  vendedor: DatosVendedor | null = null;

  /** Qué foto de la presentación actual se está viendo en grande. */
  fotoActual = 0;

  private subs: Subscription[] = [];

  constructor(
    private productosService: ProductosService,
    private carritoService: CarritoService,
    private vendedoresService: VendedoresService,
    private notificaciones: NotificacionesService,
    private ruta: ActivatedRoute,
    private router: Router
  ) { }

  ngOnInit(): void {
    // Por suscripción: al cambiar de color se navega a otro id sin recrear el
    // componente, y hay que volver a cargar
    this.subs.push(
      this.ruta.paramMap.subscribe(params => {
        const id = params.get('id');
        if (!id) {
          this.noExiste = true;
          this.cargando = false;
          return;
        }

        // Cambiar de color navega a otro id, pero esa presentación ya vino en
        // la misma respuesta: se cambia en el acto, sin volver a pedir nada y
        // sin dejar la pantalla en blanco. Antes parpadeaba entera.
        const hermano = this.detalle?.presentaciones.find(p => p.id === id);
        if (hermano) {
          this.producto = hermano;
          this.detalle = { ...this.detalle!, producto: hermano };
          this.cantidad = 1;
          // Cada color tiene sus propias fotos: se empieza por la principal
          this.fotoActual = 0;
          return;
        }

        this.cargar(id);
      })
    );

    this.subs.push(
      this.vendedoresService.getMapa().subscribe({
        next: (mapa) => this.resolverVendedor(mapa),
        error: () => { this.vendedor = null; this.nombreVendedor = ''; }
      })
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }

  private cargar(id: string): void {
    this.cargando = true;
    this.noExiste = false;
    this.cantidad = 1;
    this.fotoActual = 0;

    this.subs.push(
      this.productosService.getDetalle(id).subscribe({
        next: (d) => {
          this.detalle = d;
          this.producto = d.producto;
          this.cargando = false;

          this.subs.push(
            this.vendedoresService.getMapa().subscribe({
              next: (mapa) => this.resolverVendedor(mapa)
            })
          );
        },
        error: () => {
          this.noExiste = true;
          this.cargando = false;
        }
      })
    );
  }

  private resolverVendedor(mapa: Map<string, DatosVendedor>): void {
    this.vendedor = this.producto
      ? mapa.get(this.producto.vendedorId) ?? null
      : null;

    this.nombreVendedor = this.vendedor?.nombre ?? '';
  }

  /**
   * Inicio / Catálogo / Nombre del producto.
   *
   * Con el vendedor en medio cuando se sabe: el cliente llegó por él y el
   * enlace conserva el filtro, así vuelve a sus productos y no a todos.
   */
  get migas(): Miga[] {
    const migas: Miga[] = [
      { texto: 'Inicio', enlace: '/' },
      { texto: 'Catálogo', enlace: '/catalogo' }
    ];

    if (this.nombreVendedor && this.producto) {
      migas.push({
        texto: this.nombreVendedor,
        enlace: '/catalogo',
        params: { vendedorId: this.producto.vendedorId }
      });
    }

    migas.push({ texto: this.producto?.nombre ?? 'Producto' });

    return migas;
  }

  // ── Selector de presentaciones ────────────────

  get opciones(): OpcionGrupo[] {
    return this.detalle?.opciones ?? [];
  }

  /** El valor que tiene el producto actual para esa opción. */
  valorActual(opcion: string): string {
    return this.producto?.atributos
      ?.find(a => a.nombre.toLowerCase() === opcion.toLowerCase())?.valor ?? '';
  }

  estaElegido(opcion: string, valor: string): boolean {
    return this.valorActual(opcion).toLowerCase() === valor.toLowerCase();
  }

  /**
   * La presentación que resulta de cambiar una opción, dejando las demás como
   * están: de "Rojo · M" al tocar "G" se busca "Rojo · G".
   *
   * Si esa combinación no existe (hay rojo en M pero no en G), se cae a la
   * primera que tenga ese valor. Es preferible llevar al cliente a algo que sí
   * se vende que dejar el botón muerto sin explicación.
   */
  private buscarPresentacion(opcion: string, valor: string): Producto | null {
    const presentaciones = this.detalle?.presentaciones ?? [];

    const coincide = (p: Producto, nombre: string, v: string) =>
      (p.atributos ?? []).some(a =>
        a.nombre.toLowerCase() === nombre.toLowerCase()
        && a.valor.toLowerCase() === v.toLowerCase());

    const resto = this.opciones
      .filter(o => o.nombre.toLowerCase() !== opcion.toLowerCase())
      .map(o => ({ nombre: o.nombre, valor: this.valorActual(o.nombre) }))
      .filter(o => !!o.valor);

    const exacta = presentaciones.find(p =>
      coincide(p, opcion, valor) && resto.every(o => coincide(p, o.nombre, o.valor)));

    if (exacta) return exacta;

    return presentaciones.find(p => coincide(p, opcion, valor)) ?? null;
  }

  /** True si no hay ninguna presentación con ese valor que se pueda pedir. */
  agotado(opcion: string, valor: string): boolean {
    const presentacion = this.buscarPresentacion(opcion, valor);
    if (!presentacion) return true;

    return !presentacion.disponible || presentacion.existencias === 0;
  }

  elegir(opcion: string, valor: string): void {
    if (this.estaElegido(opcion, valor)) return;

    const presentacion = this.buscarPresentacion(opcion, valor);
    if (!presentacion) return;

    // Navegar y no solo cambiar la variable: así el enlace de esta presentación
    // se puede compartir y el botón de atrás funciona
    this.router.navigate(['/catalogo', presentacion.id]);
  }

  get presentaciones(): Producto[] {
    return this.detalle?.presentaciones ?? [];
  }

  /**
   * Las fotos de la presentación que se está viendo.
   *
   * Solo las suyas: enseñar las de los otros colores en la misma tira haría
   * creer que el producto elegido viene así. Para ver otro color está el
   * selector de arriba.
   */
  get fotos(): string[] {
    if (!this.producto) return [];

    const galeria = (this.producto.imagenes ?? []).filter(u => !!u);
    if (galeria.length) return galeria;

    // Productos de antes de la galería: su única foto
    return this.producto.imagenUrl ? [this.producto.imagenUrl] : [];
  }

  get foto(): string {
    return this.fotos[this.fotoActual] ?? this.producto?.imagenUrl ?? '';
  }

  verFoto(indice: number): void {
    if (indice >= 0 && indice < this.fotos.length) this.fotoActual = indice;
  }

  // ── Precio y carrito ──────────────────────────

  /**
   * True cuando ya alcanza el precio de mayoreo.
   *
   * Suma las piezas del mismo producto que ya van en el carrito, de cualquier
   * color, más las que se están por agregar.
   */
  get esMayoreo(): boolean {
    if (!this.producto || this.producto.cantidadMayoreo <= 0) return false;

    const enCarrito = this.carritoService.piezasDeGrupo(this.producto.grupoId);

    return this.cantidad + enCarrito >= this.producto.cantidadMayoreo;
  }

  get precio(): number {
    if (!this.producto) return 0;

    return this.esMayoreo ? this.producto.precioMayoreo : this.producto.precioMenudeo;
  }

  /** Cuántas piezas más caben, contando lo que ya está en el carrito. */
  get restante(): number | null {
    if (!this.producto) return 0;

    const existencias = this.producto.existencias;
    if (existencias == null) return null;

    return Math.max(0, existencias - this.carritoService.cantidadDe(this.producto.id));
  }

  get enElTope(): boolean {
    const r = this.restante;
    return r != null && this.cantidad >= r;
  }

  get todoEnCarrito(): boolean {
    return this.restante === 0;
  }

  // ── Lo que queda y lo que falta ───────────────

  /**
   * Las piezas de esta presentación que el cliente todavía puede pedir.
   *
   * Null cuando el producto no lleva inventario, que es lo normal en una
   * tienda chica: el vendedor marca a mano lo que se le acabó.
   */
  get disponibles(): number | null {
    return this.restante;
  }

  /** Cuántas de estas ya se llevó al carrito. Sirve para explicar la resta. */
  get enCarrito(): number {
    return this.producto ? this.carritoService.cantidadDe(this.producto.id) : 0;
  }

  /**
   * Lo que el cliente lleva de este vendedor, de todos sus productos.
   *
   * Es por vendedor y no por producto porque el mínimo lo es: cada vendedor
   * entrega por su cuenta, y un carrito con dos tiendas son dos pedidos.
   */
  get llevaDeEsteVendedor(): number {
    return this.producto
      ? this.carritoService.subtotalDe(this.producto.vendedorId)
      : 0;
  }

  /**
   * El mínimo a domicilio de este vendedor, o null si no aplica.
   *
   * Null también cuando el vendedor no reparte: a quien solo entrega en su
   * local no le falta nada para nada.
   */
  get minimoDomicilio(): number | null {
    if (!this.vendedor?.haceEntregas) return null;
    return this.vendedor.pedidoMinimo ?? null;
  }

  /** Lo que falta para alcanzarlo. 0 si ya se alcanzó o no hay mínimo. */
  get faltaParaMinimo(): number {
    const minimo = this.minimoDomicilio;
    if (!minimo) return 0;

    return Math.max(0, minimo - this.llevaDeEsteVendedor);
  }

  incrementar(): void {
    if (this.enElTope) return;
    this.cantidad++;
  }

  decrementar(): void {
    if (this.cantidad > 1) this.cantidad--;
  }

  agregarAlCarrito(): void {
    if (!this.producto) return;

    const resultado = this.carritoService.agregar({
      id: this.producto.id,
      nombre: this.producto.nombre,
      precio: this.precio,
      precioMenudeo: this.producto.precioMenudeo,
      precioMayoreo: this.producto.precioMayoreo,
      cantidadMayoreo: this.producto.cantidadMayoreo,
      cantidad: this.cantidad,
      imagenUrl: this.producto.imagenUrl,
      vendedorId: this.producto.vendedorId,
      grupoId: this.producto.grupoId,
      existencias: this.producto.existencias
    });

    if (resultado.topado) {
      this.notificaciones.advertencia(
        `Solo quedan ${this.producto.existencias} de «${this.producto.nombre}». ` +
        'Eso es lo que quedó en tu carrito.'
      );
    } else {
      this.notificaciones.exito(`${this.producto.nombre} está en tu carrito.`);
    }

    this.cantidad = 1;
  }

  volver(): void {
    this.router.navigate(['/catalogo']);
  }
}
