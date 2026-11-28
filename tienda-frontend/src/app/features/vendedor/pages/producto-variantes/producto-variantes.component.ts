import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription, switchMap } from 'rxjs';
import { VariantesService } from '../../../../core/services/variantes.service';
import { CloudinaryService } from '../../../../core/services/cloudinary.service';
import { ImagenesService } from '../../../../core/services/imagenes.service';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { CategoriaConRuta } from '../../../../core/models/categoria.model';
import { Variante, varianteVacia } from '../../../../core/models/variantes.model';
import { Miga } from '../../../../shared/components/migas/migas.component';

/**
 * Alta y edición de un producto con todas sus presentaciones en una pantalla.
 *
 * El vendedor escribe el nombre una vez ("Audífonos TWS"), dice en qué cambian
 * ("Color"), y abajo agrega una fila por presentación con su foto, su precio y
 * su inventario. El backend arma los nombres: "Audífonos TWS — Rojo".
 *
 * Un producto sin variantes es el mismo formulario con una sola fila y sin la
 * sección de atributos: el caso simple no debe costar más que antes.
 */
@Component({
  selector: 'app-producto-variantes',
  templateUrl: './producto-variantes.component.html',
  styleUrls: ['./producto-variantes.component.scss']
})
export class ProductoVariantesComponent implements OnInit, OnDestroy {
  grupoId: string | null = null;

  nombre = '';
  descripcion = '';
  categoriasElegidas: CategoriaConRuta[] = [];

  /**
   * En qué cambian las presentaciones: "Color", "Talla", "Peso".
   *
   * Se escriben una vez para todo el producto y no en cada fila. Pedirle al
   * vendedor que teclee "Color" cinco veces es la clase de trabajo que hace que
   * termine capturando cinco productos sueltos.
   */
  atributos: string[] = [];

  /** Los valores de cada presentación, en el mismo orden que `atributos`. */
  variantes: Variante[] = [varianteVacia()];
  valores: string[][] = [[]];

  cargando = false;
  guardando = false;

  /**
   * Qué presentaciones están desplegadas.
   *
   * Con cinco colores abiertos, el botón de guardar queda a tres pantallas de
   * distancia. Plegadas, el producto entero se ve de un vistazo y se abre solo
   * la que se va a tocar. Se permiten varias abiertas a la vez: comparar dos
   * precios es justo lo que uno hace aquí.
   */
  abiertas = new Set<number>();

  /**
   * El estado de CADA foto de cada presentación.
   *
   * Es una lista por presentación porque ahora puede tener varias. De cada una
   * se guarda el archivo original: quitar el fondo se hace sobre él, y el
   * vendedor puede arrepentirse sin volver a buscar la foto en su teléfono.
   */
  fotos: EstadoFoto[][] = [[]];

  readonly maxFotos = 6;

  private catalogo: CategoriaConRuta[] = [];
  private subs: Subscription[] = [];

  constructor(
    private variantesService: VariantesService,
    private cloudinary: CloudinaryService,
    private imagenes: ImagenesService,
    private categoriasService: CategoriasService,
    private notificaciones: NotificacionesService,
    private ruta: ActivatedRoute,
    private router: Router
  ) { }

  ngOnInit(): void {
    this.subs.push(
      this.categoriasService.getPlanas().subscribe({
        next: (planas) => {
          this.catalogo = planas;
          this.resolverCategorias();
        }
      })
    );

    const grupo = this.ruta.snapshot.queryParamMap.get('grupo');
    if (grupo) this.cargar(grupo);
  }

  ngOnDestroy(): void {
    // Lo subido y no guardado se va con la pantalla
    this.fotos.forEach((_, i) => this.descartarSubidas(i, null));
    this.subs.forEach(s => s.unsubscribe());
  }

  get migas(): Miga[] {
    return [
      { texto: 'Panel', enlace: '/vendedor' },
      { texto: 'Mis productos', enlace: '/vendedor/productos' },
      { texto: this.grupoId ? (this.nombre || 'Editar producto') : 'Nuevo producto' }
    ];
  }

  // ── Carga ─────────────────────────────────────

  private cargar(grupoId: string): void {
    this.cargando = true;

    this.subs.push(
      this.variantesService.getGrupo(grupoId).subscribe({
        next: (g) => {
          this.grupoId = g.grupoId;
          this.nombre = g.nombre;
          this.descripcion = g.descripcion;
          // Los productos de antes de este campo llegan sin él
          this.variantes = (g.variantes.length ? g.variantes : [varianteVacia()])
            .map(v => ({ ...v, sinFondo: !!v.sinFondo }));

          // Los nombres de atributo salen de la primera presentación: todas
          // comparten los mismos, porque así se capturaron
          this.atributos = (this.variantes[0]?.atributos ?? []).map(a => a.nombre);

          this.valores = this.variantes.map(v =>
            this.atributos.map(n =>
              v.atributos.find(a => a.nombre.toLowerCase() === n.toLowerCase())?.valor ?? ''
            )
          );

          this.fotos = this.variantes.map(() => []);

          // Al editar, todas plegadas: se viene a cambiar una cosa concreta
          this.abiertas.clear();

          this.categoriaIdsCargados = g.categoriaIds ?? [];
          this.resolverCategorias();
          this.cargando = false;
        },
        error: () => {
          this.cargando = false;
          this.notificaciones.error('No se pudo cargar el producto.');
          this.router.navigate(['/vendedor/productos']);
        }
      })
    );
  }

  private categoriaIdsCargados: string[] = [];

  /** Las categorías llegan como ids; el selector necesita su ruta completa. */
  private resolverCategorias(): void {
    if (!this.catalogo.length || !this.categoriaIdsCargados.length) return;

    const ids = new Set(this.categoriaIdsCargados);
    this.categoriasElegidas = this.catalogo.filter(c => ids.has(c.id));
  }

  alCambiarCategorias(categorias: CategoriaConRuta[]): void {
    this.categoriasElegidas = categorias;
  }

  /**
   * Sin esto, escribir en "¿En qué cambian?" perdía el foco en cada letra.
   *
   * El *ngFor recorre textos, no objetos: al cambiar el valor, Angular cree que
   * es otro elemento, destruye el input y crea uno nuevo. Por el índice, la
   * fila se queda en su lugar.
   */
  porIndice(indice: number): number {
    return indice;
  }

  // ── Atributos ─────────────────────────────────

  get tieneVariantes(): boolean {
    return this.atributos.length > 0 || this.variantes.length > 1;
  }

  agregarAtributo(): void {
    // Dos bastan para casi todo: color y talla, medida y material. Con más, la
    // pantalla se vuelve una hoja de cálculo.
    if (this.atributos.length >= 2) return;

    this.atributos.push('');
    this.valores.forEach(v => v.push(''));
  }

  quitarAtributo(indice: number): void {
    this.atributos.splice(indice, 1);
    this.valores.forEach(v => v.splice(indice, 1));
  }

  // ── Presentaciones ────────────────────────────

  agregarVariante(): void {
    const anterior = this.variantes[this.variantes.length - 1];

    // Se copian precio e inventario de la anterior: entre colores del mismo
    // producto casi siempre son iguales, y así solo se cambia lo que difiere
    const nueva = varianteVacia();
    if (anterior) {
      nueva.precioMenudeo = anterior.precioMenudeo;
      nueva.precioMayoreo = anterior.precioMayoreo;
      nueva.cantidadMayoreo = anterior.cantidadMayoreo;
    }

    this.variantes.push(nueva);
    this.valores.push(this.atributos.map(() => ''));
    this.fotos.push([]);

    // La recién agregada se abre sola: se acaba de crear vacía y hay que
    // llenarla ahora mismo
    this.abiertas.add(this.variantes.length - 1);

    if (this.atributos.length === 0) this.agregarAtributo();
  }

  quitarVariante(indice: number): void {
    if (this.variantes.length === 1) return;

    // Lo que se haya subido para esa presentación ya no lo usa nadie
    this.descartarSubidas(indice, null);

    this.variantes.splice(indice, 1);
    this.valores.splice(indice, 1);
    this.fotos.splice(indice, 1);

    // Las abiertas se identifican por posición, así que al quitar una de en
    // medio las de abajo se recorren: sin esto quedaría abierta la vecina
    const movidas = new Set<number>();
    this.abiertas.forEach(i => {
      if (i < indice) movidas.add(i);
      else if (i > indice) movidas.add(i - 1);
    });
    this.abiertas = movidas;
  }

  // ── Acordeón ──────────────────────────────────

  estaAbierta(indice: number): boolean {
    return this.abiertas.has(indice);
  }

  alternar(indice: number): void {
    if (!this.abiertas.delete(indice)) this.abiertas.add(indice);
  }

  /**
   * Lo que se ve de una presentación plegada.
   *
   * Tiene que bastar para saber si está lista sin abrirla: qué es, a cuánto y
   * cuántas quedan. Si falta algo, lo dice en su lugar.
   */
  resumen(indice: number): string {
    const v = this.variantes[indice];
    if (!v) return '';

    const partes: string[] = [];

    const precio = Number(v.precioMenudeo) || 0;
    partes.push(precio > 0 ? `$${precio}` : 'sin precio');

    const fotos = this.fotosDe(indice).length;
    partes.push(fotos === 0 ? 'sin fotos' : `${fotos} foto${fotos === 1 ? '' : 's'}`);

    if (v.existencias != null) partes.push(`${v.existencias} en existencia`);
    if (!v.disponible) partes.push('no se pide');

    return partes.join(' · ');
  }

  /** True si a esta presentación le falta algo para poder guardarse. */
  leFalta(indice: number): boolean {
    const v = this.variantes[indice];
    if (!v) return false;

    if (!v.precioMenudeo || v.precioMenudeo <= 0) return true;

    if (this.tieneVariantes) {
      return this.atributos.some((_, j) => !(this.valores[indice]?.[j] ?? '').trim());
    }

    return false;
  }

  /** Lo que el cliente va a ver como nombre de esa presentación. */
  nombreFinal(indice: number): string {
    const partes = (this.valores[indice] ?? []).filter(v => v.trim());
    const base = this.nombre.trim() || 'Tu producto';

    return partes.length ? `${base} — ${partes.join(' · ')}` : base;
  }

  // ── Imágenes ──────────────────────────────────

  /** Las fotos de una presentación, para pintarlas en orden. */
  fotosDe(indice: number): string[] {
    return this.variantes[indice]?.imagenes ?? [];
  }

  puedeAgregarFoto(indice: number): boolean {
    return this.fotosDe(indice).length < this.maxFotos;
  }

  subirImagen(event: Event, indice: number): void {
    const input = event.target as HTMLInputElement;
    if (!input.files?.length) return;

    // Varias de una vez: el vendedor suele tener las fotos juntas en su galería
    const archivos = Array.from(input.files).slice(
      0, this.maxFotos - this.fotosDe(indice).length
    );
    input.value = '';   // permite volver a elegir las mismas

    archivos.forEach(archivo => this.subirUna(archivo, indice));
  }

  private subirUna(archivo: File, indice: number): void {
    const foto = nuevaFoto();
    foto.archivo = archivo;
    foto.subiendo = true;
    this.fotos[indice].push(foto);

    this.subs.push(
      this.cloudinary.subirImagen(archivo).subscribe({
        next: (res) => {
          foto.urlOriginal = res.url;
          foto.tokenOriginal = res.deleteToken;
          foto.url = res.url;
          foto.subiendo = false;
          this.variantes[indice].imagenes = [...this.fotosDe(indice), res.url];
          this.recalcularSinFondo(indice);
        },
        error: () => {
          this.fotos[indice] = this.fotos[indice].filter(f => f !== foto);
          this.notificaciones.error('No se pudo subir una foto. Vuelve a intentarlo.');
        }
      })
    );
  }

  /** Cuántas se están subiendo ahora mismo en esa presentación. */
  subiendoEn(indice: number): number {
    return this.fotos[indice]?.filter(f => f.subiendo).length ?? 0;
  }

  quitarFoto(indice: number, url: string): void {
    this.variantes[indice].imagenes = this.fotosDe(indice).filter(u => u !== url);

    // Si se subió en esta sesión y no se ha guardado, se borra de Cloudinary
    const foto = this.fotos[indice]?.find(f => f.url === url);
    if (foto) {
      this.descartarFoto(foto, null);
      this.fotos[indice] = this.fotos[indice].filter(f => f !== foto);
    }

    this.recalcularSinFondo(indice);
  }

  esPrincipal(indice: number, url: string): boolean {
    return this.fotosDe(indice)[0] === url;
  }

  /**
   * Pone una foto como principal moviéndola al frente.
   *
   * La principal es la que se ve en el catálogo y en el carrito, así que el
   * vendedor necesita poder elegirla sin volver a subirlas en otro orden.
   */
  hacerPrincipal(indice: number, url: string): void {
    const resto = this.fotosDe(indice).filter(u => u !== url);
    this.variantes[indice].imagenes = [url, ...resto];
    this.recalcularSinFondo(indice);
  }

  /** El estado de una foto, si se subió en esta sesión. */
  private estadoDe(indice: number, url: string): EstadoFoto | undefined {
    return this.fotos[indice]?.find(f => f.url === url || f.urlOriginal === url
                                      || f.urlSinFondo === url);
  }

  /** Solo se puede sobre una foto recién subida: hace falta el archivo original. */
  puedeQuitarFondo(indice: number, url: string): boolean {
    const foto = this.estadoDe(indice, url);
    return !!foto?.archivo && !foto.sinFondo && !foto.procesando;
  }

  procesandoFoto(indice: number, url: string): boolean {
    return !!this.estadoDe(indice, url)?.procesando;
  }

  sinFondoFoto(indice: number, url: string): boolean {
    return !!this.estadoDe(indice, url)?.sinFondo;
  }

  quitarFondo(indice: number, url: string): void {
    const foto = this.estadoDe(indice, url);
    if (!foto?.archivo || foto.procesando || foto.sinFondo) return;

    // Si ya se procesó antes, se reutiliza sin gastar otra petición
    if (foto.urlSinFondo) {
      this.cambiarUrl(indice, foto, foto.urlSinFondo, true);
      return;
    }

    foto.procesando = true;

    this.subs.push(
      this.imagenes.quitarFondo(foto.archivo).pipe(
        switchMap(png => this.cloudinary.subirImagen(png))
      ).subscribe({
        next: (res) => {
          foto.urlSinFondo = res.url;
          foto.tokenSinFondo = res.deleteToken;
          foto.procesando = false;
          this.cambiarUrl(indice, foto, res.url, true);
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

  restaurarOriginal(indice: number, url: string): void {
    const foto = this.estadoDe(indice, url);
    if (!foto?.urlOriginal || foto.procesando) return;

    this.cambiarUrl(indice, foto, foto.urlOriginal, false);
  }

  /** Cambia la foto en su lugar, sin alterar el orden de la galería. */
  private cambiarUrl(indice: number, foto: EstadoFoto, nueva: string, sinFondo: boolean): void {
    const galeria = [...this.fotosDe(indice)];
    const posicion = galeria.indexOf(foto.url);

    if (posicion >= 0) galeria[posicion] = nueva;
    else galeria.push(nueva);

    foto.url = nueva;
    foto.sinFondo = sinFondo;
    this.variantes[indice].imagenes = galeria;
    this.recalcularSinFondo(indice);
  }

  /**
   * Marca la presentación segun la foto de portada, que es la que se ve en el
   * catálogo.
   *
   * Si esa foto no se subió en esta sesión —se está editando un producto
   * viejo— no hay forma de saberlo mirándola: un PNG transparente puede no
   * estar recortado y un recorte guardado en JPG ya no lo parece. En ese caso
   * se respeta lo que ya estaba guardado, y la casilla de la pantalla deja
   * corregirlo.
   */
  private recalcularSinFondo(indice: number): void {
    const portada = this.fotosDe(indice)[0];
    if (!portada) return;

    const estado = this.estadoDe(indice, portada);
    if (estado) this.variantes[indice].sinFondo = estado.sinFondo;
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
      this.cloudinary.borrarPorToken(t).subscribe({ error: () => { } })
    );
  }

  private descartarSubidas(indice: number, conservar: 'usadas' | null): void {
    (this.fotos[indice] ?? []).forEach(foto => {
      const enUso = conservar === 'usadas' && this.fotosDe(indice).includes(foto.url);
      if (!enUso) {
        this.descartarFoto(foto, null);
        return;
      }
      this.descartarFoto(foto, foto.sinFondo ? 'sinFondo' : 'original');
    });
  }

  // ── Guardado ──────────────────────────────────

  guardar(): void {
    if (this.guardando) return;

    const problema = this.revisar();
    if (problema) {
      // Se abren las que están incompletas: el aviso dice "a la presentación 2
      // le falta el color", y plegada no se ve dónde escribirlo
      this.variantes.forEach((_, i) => {
        if (this.leFalta(i)) this.abiertas.add(i);
      });

      this.notificaciones.advertencia(problema);
      return;
    }

    this.guardando = true;

    const variantes: Variante[] = this.variantes.map((v, i) => ({
      ...v,
      atributos: this.atributos
        .map((nombre, j) => ({ nombre: nombre.trim(), valor: (this.valores[i]?.[j] ?? '').trim() }))
        .filter(a => a.nombre && a.valor)
    }));

    this.subs.push(
      this.variantesService.guardar({
        grupoId: this.grupoId,
        nombre: this.nombre.trim(),
        descripcion: this.descripcion.trim(),
        categoriaIds: this.categoriasElegidas.map(c => c.id),
        variantes
      }).subscribe({
        next: () => {
          this.guardando = false;

          // De cada foto quedó guardada una versión: la otra sobra
          this.fotos.forEach((_, i) => this.descartarSubidas(i, 'usadas'));
          this.fotos = this.variantes.map(() => []);

          this.notificaciones.exito(
            this.grupoId ? 'Producto actualizado.' : 'Producto agregado con sus presentaciones.'
          );
          this.router.navigate(['/vendedor/productos']);
        },
        error: (e) => {
          this.guardando = false;
          // El backend explica en palabras qué está mal (presentaciones
          // repetidas, alguna sin color), y ese texto sirve más que un genérico
          this.notificaciones.error(e?.error?.message || 'No se pudo guardar el producto.');
        }
      })
    );
  }

  /** Lo que impide guardar, en palabras. Null si todo bien. */
  private revisar(): string | null {
    if (!this.nombre.trim()) return 'Escribe el nombre del producto.';

    if (this.variantes.some(v => !v.precioMenudeo || v.precioMenudeo <= 0))
      return 'Cada presentación necesita su precio.';

    if (this.atributos.some(a => !a.trim()))
      return 'Ponle nombre a cada cosa que cambia, por ejemplo "Color".';

    if (this.variantes.length > 1) {
      if (this.atributos.length === 0)
        return 'Di en qué cambian las presentaciones, por ejemplo "Color".';

      for (let i = 0; i < this.variantes.length; i++) {
        if (this.atributos.some((_, j) => !(this.valores[i]?.[j] ?? '').trim()))
          return `A la presentación ${i + 1} le falta el ${this.atributos[0] || 'valor'}.`;
      }

      const vistos = new Set<string>();
      for (const fila of this.valores) {
        const clave = fila.map(v => v.trim().toLowerCase()).join('|');
        if (vistos.has(clave)) return 'Hay dos presentaciones iguales.';
        vistos.add(clave);
      }
    }

    return null;
  }

  cancelar(): void {
    this.router.navigate(['/vendedor/productos']);
  }
}

/** Lo que se sabe de la foto de una presentación mientras se edita. */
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
