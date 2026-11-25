import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subscription, switchMap } from 'rxjs';
import { Producto } from '../../../../core/models/producto.model';
import { ProductosService, ProductosPaginados } from '../../../../core/services/productos.service';
import { AuthService } from '../../../../core/services/auth.service';
import { CloudinaryService } from '../../../../core/services/cloudinary.service';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { CategoriaConRuta } from '../../../../core/models/categoria.model';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { ImagenesService } from '../../../../core/services/imagenes.service';

@Component({
  selector: 'app-gestion-productos',
  templateUrl: './gestion-productos.component.html',
  styleUrls: ['./gestion-productos.component.scss']
})
export class GestionProductosComponent implements OnInit, OnDestroy {
  productos: Producto[] = [];
  cargando = true;
  mostrarFormulario = false;
  editando = false;
  editandoId = '';

  // Paginación
  paginaActual = 1;
  porPagina = 20;
  totalPaginas = 1;
  total = 0;

  /**
   * Categorías elegidas para el producto. El selector las administra; aquí solo
   * se guardan para armar la petición y para mostrarlas al editar.
   */
  categoriasElegidas: CategoriaConRuta[] = [];

  /** El catálogo completo, para resolver las categorías de un producto al editarlo. */
  private catalogo: CategoriaConRuta[] = [];

  // Manejo de imagen
  archivoOriginal: File | null = null;
  vistaPreviaUrl = '';
  sinFondo = false;
  subiendoOriginal = false;
  procesandoFondo = false;
  guardando = false;

  private blobSinFondo: Blob | null = null;
  private urlOriginalCloud = '';
  private urlSinFondoCloud = '';
  private tokenOriginal = '';
  private tokenSinFondo = '';
  private subOriginal?: Subscription;
  private subFondo?: Subscription;
  private subCatalogo?: Subscription;

  get imagenOcupada(): boolean {
    return this.subiendoOriginal || this.procesandoFondo;
  }

  form: Partial<Producto> & { categoriaIds?: string[] } = {
    nombre: '',
    descripcion: '',
    imagenUrl: '',
    precioMenudeo: 0,
    precioMayoreo: 0,
    cantidadMayoreo: 0,
    disponible: true,
    existencias: null,
    categoriaIds: []
  };

  constructor(
    private productosService: ProductosService,
    private authService: AuthService,
    private cloudinaryService: CloudinaryService,
    private categoriasService: CategoriasService,
    private notificaciones: NotificacionesService,
    private imagenesService: ImagenesService,
  ) { }

  ngOnInit(): void {
    this.cargar();

    // El catálogo va cacheado en el servicio, así que esta suscripción no
    // dispara una segunda petición aunque el selector también lo pida.
    this.subCatalogo = this.categoriasService.getPlanas().subscribe({
      next: (planas) => this.catalogo = planas
    });
  }

  /** Lo emite el selector cada vez que se agrega o quita una categoría. */
  alCambiarCategorias(categorias: CategoriaConRuta[]): void {
    this.categoriasElegidas = categorias;
    this.form.categoriaIds = categorias.map(c => c.id);
  }

  // ── Productos ─────────────────────────────────

  cargar(): void {
    const vendedorId = this.authService.getVendedorId() ?? '';
    this.cargando = true;
    this.productosService.getByVendedor(vendedorId, this.paginaActual, this.porPagina).subscribe({
      next: (res: ProductosPaginados) => {
        this.productos = res.datos;
        this.total = res.total;
        this.totalPaginas = res.totalPaginas;
        this.cargando = false;
      },
      error: () => this.cargando = false
    });
  }

  // ── Imagen ──────────────────────────────────

  onImagenSeleccionada(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!input.files || input.files.length === 0) return;

    const archivo = input.files[0];
    input.value = ''; // permite volver a elegir la misma foto

    this.limpiarImagen();
    this.archivoOriginal = archivo;
    this.mostrarVistaPrevia(archivo);

    // Sube el original en segundo plano, sin bloquear el formulario
    this.subiendoOriginal = true;
    this.subOriginal = this.cloudinaryService.subirImagen(archivo).subscribe({
      next: (res) => {
        this.urlOriginalCloud = res.url;
        this.tokenOriginal = res.deleteToken;
        this.subiendoOriginal = false;
        if (!this.sinFondo) this.form.imagenUrl = res.url;
      },
      error: () => {
        this.limpiarImagen();
        this.notificaciones.error('No se pudo subir la imagen. Vuelve a seleccionarla.');
      }
    });
  }

  quitarFondo(): void {
    if (!this.archivoOriginal || this.procesandoFondo || this.sinFondo) return;

    // Si ya se procesó antes, se reutiliza sin gastar otra petición
    if (this.blobSinFondo && this.urlSinFondoCloud) {
      this.aplicarSinFondo();
      return;
    }

    this.procesandoFondo = true;
    this.subFondo = this.imagenesService.quitarFondo(this.archivoOriginal).pipe(
      switchMap(png => {
        this.blobSinFondo = png;
        return this.cloudinaryService.subirImagen(png);
      })
    ).subscribe({
      next: (res) => {
        this.urlSinFondoCloud = res.url;
        this.tokenSinFondo = res.deleteToken;
        this.procesandoFondo = false;
        this.aplicarSinFondo();
      },
      error: () => {
        this.procesandoFondo = false;
        this.blobSinFondo = null;
        this.notificaciones.advertencia(
          'No se pudo quitar el fondo. Intenta de nuevo en un momento o usa la foto original.'
        );
      }
    });
  }

  restaurarOriginal(): void {
    if (!this.archivoOriginal || this.procesandoFondo) return;
    this.sinFondo = false;
    this.mostrarVistaPrevia(this.archivoOriginal);
    if (this.urlOriginalCloud) this.form.imagenUrl = this.urlOriginalCloud;
  }

  private aplicarSinFondo(): void {
    if (!this.blobSinFondo) return;
    this.sinFondo = true;
    this.mostrarVistaPrevia(this.blobSinFondo);
    this.form.imagenUrl = this.urlSinFondoCloud;
  }

  private mostrarVistaPrevia(blob: Blob): void {
    if (this.vistaPreviaUrl) URL.revokeObjectURL(this.vistaPreviaUrl);
    this.vistaPreviaUrl = URL.createObjectURL(blob);
  }

  private borrarSubidas(conservar: 'original' | 'sinFondo' | null): void {
    const tokens = [
      conservar !== 'original' ? this.tokenOriginal : '',
      conservar !== 'sinFondo' ? this.tokenSinFondo : ''
    ].filter(t => !!t);

    // Mejor esfuerzo: si el token ya venció, se ignora el error
    tokens.forEach(t =>
      this.cloudinaryService.borrarPorToken(t).subscribe({ error: () => { } })
    );
  }

  private limpiarImagen(descartar = true): void {
    if (descartar) this.borrarSubidas(null);

    this.subOriginal?.unsubscribe();
    this.subFondo?.unsubscribe();
    if (this.vistaPreviaUrl) URL.revokeObjectURL(this.vistaPreviaUrl);
    this.vistaPreviaUrl = '';
    this.archivoOriginal = null;
    this.blobSinFondo = null;
    this.urlOriginalCloud = '';
    this.urlSinFondoCloud = '';
    this.tokenOriginal = '';
    this.tokenSinFondo = '';
    this.sinFondo = false;
    this.subiendoOriginal = false;
    this.procesandoFondo = false;
  }

  // ── Paginación ──────────────────────────────

  cambiarPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.cargar();
  }

  cambiarPorPagina(event: Event): void {
    const select = event.target as HTMLSelectElement;
    this.porPagina = parseInt(select.value);
    this.paginaActual = 1;
    this.cargar();
  }

  // ── Formulario ──────────────────────────────

  abrirFormulario(): void {
    this.limpiarImagen();
    this.categoriasElegidas = [];
    this.mostrarFormulario = true;
    this.editando = false;
    this.form = {
      nombre: '',
      descripcion: '',
      imagenUrl: '',
      precioMenudeo: 0,
      precioMayoreo: 0,
      cantidadMayoreo: 0,
      disponible: true,
      // Null y no 0: null significa "sin inventario", 0 significa "agotado"
      existencias: null,
      categoriaIds: []
    };
  }

  editar(producto: Producto): void {
    this.limpiarImagen();
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = producto.id;
    this.form = {
      ...producto,
      categoriaIds: producto.categorias?.map(c => c.id) ?? []
    };

    // Las categorías del producto vienen sin la ruta: se resuelve contra el
    // catálogo para poder mostrarlas agrupadas bajo su categoría principal.
    const ids = new Set(this.form.categoriaIds);
    this.categoriasElegidas = this.catalogo.filter(c => ids.has(c.id));
  }

  guardar(): void {
    if (!this.form.nombre || !this.form.precioMenudeo) {
      this.notificaciones.advertencia('Por favor completa el nombre y precio del producto.');
      return;
    }
    if (this.imagenOcupada || this.guardando) return;

    this.guardando = true;

    const peticion$ = this.editando
      ? this.productosService.update(this.editandoId, this.form)
      : this.productosService.create(this.form);

    peticion$.subscribe({
      next: () => {
        // Borra la imagen que no se usó y limpia sin descartar la elegida
        this.borrarSubidas(this.sinFondo ? 'sinFondo' : 'original');
        this.limpiarImagen(false);

        this.notificaciones.exito(
          this.editando ? 'Producto actualizado correctamente.' : 'Producto agregado correctamente.'
        );
        this.guardando = false;
        this.cargar();
        this.cancelar();
      },
      error: () => {
        this.guardando = false;
        this.notificaciones.error('No se pudo guardar el producto.');
      }
    });
  }

  async eliminar(id: string, nombre: string): Promise<void> {
    const confirmado = await this.notificaciones.confirmarEliminar(nombre);
    if (!confirmado) return;

    this.productosService.delete(id).subscribe({
      next: () => {
        this.notificaciones.exito('Producto eliminado correctamente.');
        this.cargar();
      },
      error: () => this.notificaciones.error('No se pudo eliminar el producto.')
    });
  }

  cancelar(): void {
    this.limpiarImagen();
    this.categoriasElegidas = [];
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
  }

  ngOnDestroy(): void {
    this.limpiarImagen();
    this.subCatalogo?.unsubscribe();
  }
}
