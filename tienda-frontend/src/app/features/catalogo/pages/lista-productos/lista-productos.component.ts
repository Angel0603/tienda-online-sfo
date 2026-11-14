import { Component, HostListener, OnInit } from '@angular/core';
import { Producto } from '../../../../core/models/producto.model';
import { ProductosService, ProductosPaginados } from '../../../../core/services/productos.service';
import { Categoria } from '../../../../core/models/categoria.model';
import { CategoriasService } from '../../../../core/services/categorias.service';

@Component({
  selector: 'app-lista-productos',
  templateUrl: './lista-productos.component.html',
  styleUrls: ['./lista-productos.component.scss']
})
export class ListaProductosComponent implements OnInit {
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

  cargando = true;
  error = '';

  // Paginación
  paginaActual = 1;
  porPagina = 20;
  total = 0;
  totalPaginas = 1;

  // Caché: la clave lleva el filtro y la página
  private cache = new Map<string, ProductosPaginados>();

  constructor(
    private productosService: ProductosService,
    private categoriasService: CategoriasService
  ) {}

  ngOnInit(): void {
    this.cargarCategorias();
    // El catálogo arranca sin filtros: antes se elegía la primera categoría
    // automáticamente y los productos sin categoría no se veían nunca.
    this.cargar();
  }

  cargarCategorias(): void {
    this.categoriasService.getArbol().subscribe({
      next: (arbol) => this.principales = arbol,
      error: () => this.principales = []
    });
  }

  // ── Menú ──────────────────────────────────────

  alternarMenu(): void {
    this.menuAbierto = !this.menuAbierto;
    // Se abre mostrando la primera categoría, para que el panel derecho no
    // aparezca vacío en pantallas grandes.
    if (this.menuAbierto && !this.principalEnFoco) {
      this.principalEnFoco = this.principales[0] ?? null;
    }
  }

  cerrarMenu(): void {
    this.menuAbierto = false;
  }

  @HostListener('document:keydown.escape')
  alPresionarEscape(): void {
    this.cerrarMenu();
  }

  /** En escritorio basta pasar el cursor; en móvil hace falta tocar. */
  enfocar(principal: Categoria): void {
    this.principalEnFoco = principal;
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
    this.aplicarFiltro(undefined);
  }

  get hayFiltros(): boolean {
    return !!this.categoriaSeleccionada;
  }

  estaFiltrada(id: string): boolean {
    return this.categoriaSeleccionada === id;
  }

  /** "Herramientas › Herramientas Eléctricas", para el encabezado. */
  get nombreFiltro(): string {
    const id = this.categoriaSeleccionada;
    if (!id) return '';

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
    const clave = `${this.categoriaSeleccionada ?? 'all'}_${this.paginaActual}`;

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
      this.categoriaSeleccionada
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
