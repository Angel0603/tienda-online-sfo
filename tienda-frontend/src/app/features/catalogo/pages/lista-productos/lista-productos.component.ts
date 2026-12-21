import { Component, HostListener, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { Producto } from '../../../../core/models/producto.model';
import { ProductosService, ProductosPaginados } from '../../../../core/services/productos.service';
import { Categoria } from '../../../../core/models/categoria.model';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { VendedoresService } from '../../../../core/services/vendedores.service';
import { Miga } from '../../../../shared/components/migas/migas.component';

@Component({
  selector: 'app-lista-productos',
  templateUrl: './lista-productos.component.html',
  styleUrls: ['./lista-productos.component.scss']
})
export class ListaProductosComponent implements OnInit, OnDestroy {
  productos: Producto[] = [];

  /** Las 31 categorías principales, con sus subcategorías dentro. */
  principales: Categoria[] = [];

  // ── Menú de categorías ────────────────────────
  // Dos paneles: la lista de principales a la izquierda y, al pasar por una,
  // sus subcategorías a la derecha. En móvil el mismo estado sirve para
  // navegar por pasos, porque dos paneles lado a lado no caben.

  menuAbierto = false;

  /** La principal cuyas subcategorías se están mostrando. */
  principalEnFoco: Categoria | null = null;

  /** Lo que de verdad está filtrando el catálogo. */
  categoriaSeleccionada: string | undefined;

  /**
   * Vendedor por el que se está filtrando, tomado de ?vendedorId= en la URL.
   *
   * Viene de la página pública de un vendedor, para que su botón "Ver el
   * catálogo" lleve a SUS productos y no a los de todos. Va en la URL y no en
   * una variable para que el enlace se pueda compartir tal cual.
   */
  vendedorId: string | undefined;

  /** Su nombre, para poder decir de quién son los productos que se ven. */
  nombreVendedor = '';

  /**
   * Texto buscado, tomado de ?q= en la URL.
   *
   * En la URL como el vendedor, por lo mismo: el resultado de una búsqueda se
   * puede compartir y el botón de atrás funciona.
   */
  busqueda = '';

  /**
   * La ruta donde está el cliente. Cuando se filtra por un vendedor se agrega
   * su escalón, que es la única forma de que entienda por qué no ve todo.
   */
  get migas(): Miga[] {
    const migas: Miga[] = [{ texto: 'Inicio', enlace: '/' }];

    if (this.vendedorId) {
      migas.push({ texto: 'Catálogo', enlace: '/catalogo' });
      migas.push({ texto: this.nombreVendedor || 'Vendedor' });
    } else {
      migas.push({ texto: 'Catálogo' });
    }

    if (this.busqueda) migas.push({ texto: `"${this.busqueda}"` });

    return migas;
  }

  cargando = true;
  error = '';

  // Paginación
  paginaActual = 1;
  porPagina = 20;
  total = 0;
  totalPaginas = 1;

  // Caché: la clave lleva el filtro y la página
  private cache = new Map<string, ProductosPaginados>();

  private subs: Subscription[] = [];

  /** La primera emisión de queryParamMap siempre tiene que cargar, aunque no traiga filtro. */
  private cargadoAlgunaVez = false;

  constructor(
    private productosService: ProductosService,
    private categoriasService: CategoriasService,
    private vendedoresService: VendedoresService,
    private ruta: ActivatedRoute,
    private router: Router
  ) {}

  ngOnInit(): void {
    this.cargarCategorias();

    // Por suscripción y no por snapshot: si el cliente quita el filtro, la URL
    // cambia sin recrear el componente y hay que volver a cargar.
    this.subs.push(
      this.ruta.queryParamMap.subscribe(params => {
        const id = params.get('vendedorId') || undefined;
        const q = params.get('q') || '';

        // Sin lo de cargadoAlgunaVez, entrar al catálogo sin filtro se saldría
        // aquí (undefined === undefined) y no cargaría ningún producto
        if (this.cargadoAlgunaVez && id === this.vendedorId && q === this.busqueda) return;
        this.cargadoAlgunaVez = true;

        this.vendedorId = id;
        this.busqueda = q;
        this.paginaActual = 1;
        this.resolverNombreVendedor();

        // El catálogo arranca sin filtro de categoría: antes se elegía la
        // primera automáticamente y los productos sin categoría no se veían.
        this.cargar();
      })
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }

  private resolverNombreVendedor(): void {
    this.nombreVendedor = '';
    if (!this.vendedorId) return;

    this.subs.push(
      this.vendedoresService.getActivos().subscribe({
        next: (vendedores) => {
          const v = vendedores.find(x => x.id === this.vendedorId);
          // Sin nombre el aviso igual sirve: dice que hay un filtro puesto
          this.nombreVendedor = v?.nombre || '';
        },
        error: () => this.nombreVendedor = ''
      })
    );
  }

  /**
   * Lo que mande el buscador va a la URL, no a una variable.
   *
   * Así la búsqueda se puede compartir, el botón de atrás la deshace y la
   * suscripción de arriba se encarga de recargar.
   */
  alBuscar(texto: string): void {
    this.router.navigate([], {
      relativeTo: this.ruta,
      queryParams: { q: texto || null },
      queryParamsHandling: 'merge'
    });
  }

  limpiarBusqueda(): void {
    this.alBuscar('');
  }

  /** Quita el filtro de vendedor cambiando la URL, no el estado. */
  verTodosLosVendedores(): void {
    this.router.navigate([], {
      relativeTo: this.ruta,
      queryParams: { vendedorId: null },
      queryParamsHandling: 'merge'
    });
  }

  cargarCategorias(): void {
    this.categoriasService.getArbol().subscribe({
      next: (arbol) => this.principales = arbol,
      error: () => this.principales = []
    });
  }

  // ── Menú ──────────────────────────────────────

  private get esEscritorio(): boolean {
    return window.matchMedia('(min-width: 861px)').matches;
  }

  alternarMenu(): void {
    this.menuAbierto = !this.menuAbierto;

    if (this.menuAbierto && !this.principalEnFoco && this.esEscritorio) {
      this.principalEnFoco = this.principales[0] ?? null;
    }
  }

  cerrarMenu(): void {
    this.menuAbierto = false;
    // Se olvida dónde estaba: si no, al volver a abrirlo en móvil aparecería
    // otra vez dentro de la última categoría que se tocó.
    this.principalEnFoco = null;
  }

  @HostListener('document:keydown.escape')
  alPresionarEscape(): void {
    this.cerrarMenu();
  }

  /** En escritorio basta pasar el cursor; en móvil hace falta tocar. */
  enfocar(principal: Categoria): void {
    this.principalEnFoco = principal;
  }

  enfocarConMouse(principal: Categoria): void {
    if (!window.matchMedia('(hover: hover)').matches) { return; }
    this.enfocar(principal);
  }

  /** Vuelve a la lista de principales. Solo se ve en móvil. */
  volverAPrincipales(): void {
    this.principalEnFoco = null;
  }

  get subcategoriasEnFoco(): Categoria[] {
    return this.principalEnFoco?.subcategorias ?? [];
  }

  // ── Filtros ───────────────────────────────────

  elegirPrincipal(principal: Categoria): void {
    this.aplicarFiltro(principal.id);
  }

  elegirSubcategoria(sub: Categoria): void {
    this.aplicarFiltro(sub.id);
  }

  private aplicarFiltro(categoriaId: string | undefined): void {
    this.categoriaSeleccionada = categoriaId;
    this.paginaActual = 1;
    this.cerrarMenu();
    this.cargar();
  }

  limpiarFiltros(): void {
    if (!this.hayFiltros) return;

    this.principalEnFoco = null;

    // Con búsqueda, la recarga la dispara el cambio de URL. Sin ella, navegar
    // no cambiaría nada y el filtro de categoría no se aplicaría.
    if (this.busqueda) {
      this.categoriaSeleccionada = undefined;
      this.alBuscar('');
      return;
    }

    this.aplicarFiltro(undefined);
  }

  get hayFiltros(): boolean {
    return !!this.categoriaSeleccionada || !!this.busqueda;
  }

  estaFiltrada(id: string): boolean {
    return this.categoriaSeleccionada === id;
  }

  /** "Herramientas › Herramientas Eléctricas", para el encabezado. */
  get nombreFiltro(): string {
    const id = this.categoriaSeleccionada;

    // La búsqueda también es un filtro, y conviene poder quitarla desde el
    // mismo lugar que los demás
    if (!id) return this.busqueda ? `"${this.busqueda}"` : '';

    const principal = this.principales.find(p => p.id === id);
    if (principal) return principal.nombre;

    for (const p of this.principales) {
      const sub = p.subcategorias?.find(s => s.id === id);
      if (sub) return `${p.nombre} › ${sub.nombre}`;
    }

    return '';
  }

  // ── Datos ─────────────────────────────────────

  cargar(): void {
    // El vendedor va en la clave: sin él, cambiar de filtro mostraría los
    // productos cacheados del anterior
    const clave = `${this.vendedorId ?? 'todos'}_${this.categoriaSeleccionada ?? 'all'}`
      + `_${this.busqueda || 'sin-busqueda'}_${this.paginaActual}`;

    // Si ya está en caché usar directamente sin petición
    if (this.cache.has(clave)) {
      const cached = this.cache.get(clave)!;
      this.productos = cached.datos;
      this.total = cached.total;
      this.totalPaginas = cached.totalPaginas;
      this.cargando = false;
      return;
    }

    // Si no está en caché hacer petición al servidor
    this.cargando = true;
    this.error = '';
    this.productosService.getAll(
      this.paginaActual,
      this.porPagina,
      this.categoriaSeleccionada,
      this.vendedorId,
      this.busqueda || undefined
    ).subscribe({
      next: (res: ProductosPaginados) => {
        this.cache.set(clave, res);
        this.productos = res.datos;
        this.total = res.total;
        this.totalPaginas = res.totalPaginas;
        this.cargando = false;
      },
      error: () => {
        this.error = 'No se pudieron cargar los productos. Intenta más tarde.';
        this.cargando = false;
      }
    });
  }

  cambiarPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.cargar();
  }
}
