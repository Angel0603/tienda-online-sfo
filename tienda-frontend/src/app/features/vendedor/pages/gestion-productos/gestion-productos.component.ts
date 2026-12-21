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

  /** El mismo tope que en productos con variantes: las dos pantallas deben dar lo mismo. */
  readonly maxFotos = 6;

  /**
   * Categorías elegidas para el producto. El selector las administra; aquí solo
   * se guardan para armar la petición y para mostrarlas al editar.
   */
  categoriasElegidas: CategoriaConRuta[] = [];

  /** El catálogo completo, para resolver las categorías de un producto al editarlo. */
  private catalogo: CategoriaConRuta[] = [];

  /**
   * Lo que se sabe de cada foto subida en esta sesión.
   *
   * Va aparte de form.imagenes porque esa lista solo guarda URLs, que es lo
   * único que viaja al backend. Para quitar el fondo hace falta el archivo
   * original, y para no dejar basura en Cloudinary hacen falta los tokens de
   * borrado: nada de eso tiene por qué guardarse en el producto.
   */
  private fotos: EstadoFoto[] = [];

  guardando = false;

  private subs: Subscription[] = [];
  private subCatalogo?: Subscription;

  /** No se puede guardar mientras una foto está subiendo o procesándose. */
  get imagenOcupada(): boolean {
    return this.fotos.some(f => f.subiendo || f.procesando);
  }

  get subiendo(): number {
    return this.fotos.filter(f => f.subiendo).length;
  }

  form: Partial<Producto> & { categoriaIds?: string[] } = this.formularioVacio();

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

  // ── Galería ─────────────────────────────────

  /** Las fotos del producto, en orden. La primera es la portada. */
  get galeria(): string[] {
    return this.form.imagenes ?? [];
  }

  puedeAgregarFoto(): boolean {
    return this.galeria.length < this.maxFotos;
  }

  onImagenSeleccionada(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!input.files?.length) return;

    // Varias de una vez: el vendedor suele tener las fotos juntas en su galería
    const archivos = Array.from(input.files).slice(
      0, this.maxFotos - this.galeria.length
    );
    input.value = '';   // permite volver a elegir las mismas

    archivos.forEach(archivo => this.subirUna(archivo));
  }

  private subirUna(archivo: File): void {
    const foto = nuevaFoto();
    foto.archivo = archivo;
    foto.subiendo = true;
    this.fotos.push(foto);

    this.subs.push(
      this.cloudinaryService.subirImagen(archivo).subscribe({
        next: (res) => {
          foto.urlOriginal = res.url;
          foto.tokenOriginal = res.deleteToken;
          foto.url = res.url;
          foto.subiendo = false;
          this.ponerGaleria([...this.galeria, res.url]);
        },
        error: () => {
          this.fotos = this.fotos.filter(f => f !== foto);
          this.notificaciones.error('No se pudo subir una foto. Vuelve a intentarlo.');
        }
      })
    );
  }

  quitarFoto(url: string): void {
    this.ponerGaleria(this.galeria.filter(u => u !== url));

    // Si se subió en esta sesión y no se ha guardado, se borra de Cloudinary
    const foto = this.fotos.find(f => f.url === url);
    if (foto) {
      this.descartarFoto(foto, null);
      this.fotos = this.fotos.filter(f => f !== foto);
    }
  }

  esPrincipal(url: string): boolean {
    return this.galeria[0] === url;
  }

  /**
   * Pone una foto como portada moviéndola al frente.
   *
   * La portada es la que se ve en el catálogo y en el carrito, así que el
   * vendedor necesita poder elegirla sin volver a subirlas en otro orden.
   */
  hacerPrincipal(url: string): void {
    this.ponerGaleria([url, ...this.galeria.filter(u => u !== url)]);
  }

  /** El estado de una foto, si se subió en esta sesión. */
  private estadoDe(url: string): EstadoFoto | undefined {
    return this.fotos.find(f => f.url === url || f.urlOriginal === url
                             || f.urlSinFondo === url);
  }

  /** Solo se puede sobre una foto recién subida: hace falta el archivo original. */
  puedeQuitarFondo(url: string): boolean {
    const foto = this.estadoDe(url);
    return !!foto?.archivo && !foto.sinFondo && !foto.procesando;
  }

  procesandoFoto(url: string): boolean {
    return !!this.estadoDe(url)?.procesando;
  }

  sinFondoFoto(url: string): boolean {
    return !!this.estadoDe(url)?.sinFondo;
  }

  quitarFondo(url: string): void {
    const foto = this.estadoDe(url);
    if (!foto?.archivo || foto.procesando || foto.sinFondo) return;

    // Si ya se procesó antes, se reutiliza sin gastar otra petición
    if (foto.urlSinFondo) {
      this.cambiarUrl(foto, foto.urlSinFondo, true);
      return;
    }

    foto.procesando = true;

    this.subs.push(
      this.imagenesService.quitarFondo(foto.archivo).pipe(
        switchMap(png => this.cloudinaryService.subirImagen(png))
      ).subscribe({
        next: (res) => {
          foto.urlSinFondo = res.url;
          foto.tokenSinFondo = res.deleteToken;
          foto.procesando = false;
          this.cambiarUrl(foto, res.url, true);
        },
        error: () => {
          foto.procesando = false;
          this.notificaciones.advertencia(
            'No se pudo quitar el fondo. Intenta en un momento o usa la foto original.'
          );
        }
      })
    );
  }

  restaurarOriginal(url: string): void {
    const foto = this.estadoDe(url);
    if (!foto?.urlOriginal || foto.procesando) return;

    this.cambiarUrl(foto, foto.urlOriginal, false);
  }

  /** Cambia la foto en su lugar, sin alterar el orden de la galería. */
  private cambiarUrl(foto: EstadoFoto, nueva: string, sinFondo: boolean): void {
    const galeria = [...this.galeria];
    const posicion = galeria.indexOf(foto.url);

    if (posicion >= 0) galeria[posicion] = nueva;
    else galeria.push(nueva);

    foto.url = nueva;
    foto.sinFondo = sinFondo;
    this.ponerGaleria(galeria);
  }

  /**
   * Guarda la galería y mantiene en pie dos cosas que dependen de ella.
   *
   * imagenUrl es la portada, y es lo que siguen usando el catálogo, el carrito
   * y el bot: tiene que ser siempre la primera de la lista.
   *
   * sinFondo describe a esa portada. Si la portada no se subió en esta sesión
   * —se está editando un producto viejo— no hay forma de saberlo mirándola: un
   * PNG transparente puede no estar recortado y un recorte guardado en JPG ya
   * no lo parece. En ese caso se respeta lo que ya estaba guardado, y la
   * casilla de la pantalla deja corregirlo a mano.
   */
  private ponerGaleria(urls: string[]): void {
    this.form.imagenes = urls;
    this.form.imagenUrl = urls[0] ?? '';

    const estado = urls.length ? this.estadoDe(urls[0]) : undefined;
    if (estado) this.form.sinFondo = estado.sinFondo;
  }

  /**
   * Borra en Cloudinary las versiones de una foto que no se usaron.
   *
   * De cada una se suben dos como mucho: la original y la del fondo quitado.
   * Solo una queda en el producto; la otra no la referencia nadie.
   */
  private descartarFoto(foto: EstadoFoto, conservar: 'original' | 'sinFondo' | null): void {
    const tokens = [
      conservar !== 'original' ? foto.tokenOriginal : '',
      conservar !== 'sinFondo' ? foto.tokenSinFondo : ''
    ].filter(t => !!t);

    // Mejor esfuerzo: si el token ya venció, no hay nada que hacer
    tokens.forEach(t =>
      this.cloudinaryService.borrarPorToken(t).subscribe({ error: () => { } })
    );
  }

  private descartarSubidas(conservar: 'usadas' | null): void {
    this.fotos.forEach(foto => {
      const enUso = conservar === 'usadas' && this.galeria.includes(foto.url);
      if (!enUso) {
        this.descartarFoto(foto, null);
        return;
      }
      this.descartarFoto(foto, foto.sinFondo ? 'sinFondo' : 'original');
    });
  }

  private limpiarFotos(descartar = true): void {
    if (descartar) this.descartarSubidas(null);
    this.subs.forEach(s => s.unsubscribe());
    this.subs = [];
    this.fotos = [];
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

  private formularioVacio(): Partial<Producto> & { categoriaIds?: string[] } {
    return {
      nombre: '',
      descripcion: '',
      imagenUrl: '',
      imagenes: [],
      sinFondo: false,
      precioMenudeo: 0,
      precioMayoreo: 0,
      cantidadMayoreo: 0,
      disponible: true,
      // Null y no 0: null significa "sin inventario", 0 significa "agotado"
      existencias: null,
      categoriaIds: []
    };
  }

  abrirFormulario(): void {
    this.limpiarFotos();
    this.categoriasElegidas = [];
    this.mostrarFormulario = true;
    this.editando = false;
    this.form = this.formularioVacio();
  }

  editar(producto: Producto): void {
    this.limpiarFotos();
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = producto.id;

    // Un producto guardado antes de las galerías trae solo imagenUrl: se toma
    // como una galería de una sola foto para no tratarlo como caso aparte.
    const galeria = producto.imagenes?.length
      ? [...producto.imagenes]
      : (producto.imagenUrl ? [producto.imagenUrl] : []);

    this.form = {
      ...producto,
      imagenes: galeria,
      imagenUrl: galeria[0] ?? '',
      sinFondo: !!producto.sinFondo,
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
        // Las que quedaron en la galería se conservan; las otras versiones
        // subidas de esas mismas fotos ya no las referencia nadie
        this.descartarSubidas('usadas');
        this.limpiarFotos(false);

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
    this.limpiarFotos();
    this.categoriasElegidas = [];
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
    this.form = this.formularioVacio();
  }

  ngOnDestroy(): void {
    this.limpiarFotos();
    this.subCatalogo?.unsubscribe();
  }
}

/** Lo que se sabe de una foto mientras se edita el producto. */
interface EstadoFoto {
  /** La URL que esta foto tiene ahora mismo en la galería. */
  url: string;

  archivo: File | null;
  urlOriginal: string;
  urlSinFondo: string;
  tokenOriginal: string;
  tokenSinFondo: string;
  sinFondo: boolean;
  subiendo: boolean;
  procesando: boolean;
}

function nuevaFoto(): EstadoFoto {
  return {
    url: '',
    archivo: null,
    urlOriginal: '',
    urlSinFondo: '',
    tokenOriginal: '',
    tokenSinFondo: '',
    sinFondo: false,
    subiendo: false,
    procesando: false
  };
}
