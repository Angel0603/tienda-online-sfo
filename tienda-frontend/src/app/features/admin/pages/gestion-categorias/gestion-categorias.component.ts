import { Component, OnInit } from '@angular/core';
import { Categoria } from '../../../../core/models/categoria.model';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

type Filtro = 'todas' | 'activas' | 'inactivas';

/**
 * Catálogo de categorías, solo para el administrador.
 *
 * El catálogo es compartido por todos los vendedores, así que lo que se apague
 * aquí desaparece de la tienda y del buscador de todos ellos. Por eso la
 * pantalla favorece desactivar sobre borrar: apagar es reversible y no toca los
 * productos que ya estuvieran asignados.
 *
 * La ruta está protegida por adminGuard, pero eso es solo cosmético: cada
 * endpoint del backend exige además el rol Admin en el token.
 */
@Component({
  selector: 'app-gestion-categorias',
  templateUrl: './gestion-categorias.component.html',
  styleUrls: ['./gestion-categorias.component.scss']
})
export class GestionCategoriasComponent implements OnInit {
  principales: Categoria[] = [];
  cargando = true;
  guardando = false;

  /** Las principales desplegadas. Arrancan cerradas: son 31. */
  abiertas = new Set<string>();

  busqueda = '';
  filtro: Filtro = 'todas';

  // ── Formulario ────────────────────────────────
  mostrarFormulario = false;
  editando = false;
  editandoId = '';

  /** Null cuando se crea una principal; con valor, se crea dentro de ella. */
  padreDelFormulario: Categoria | null = null;

  form = {
    nombre: '',
    descripcion: '',
    orden: 0,
    activa: true
  };

  constructor(
    private categoriasService: CategoriasService,
    private notificaciones: NotificacionesService
  ) {}

  ngOnInit(): void {
    this.cargar();
  }

  cargar(): void {
    this.cargando = true;
    this.categoriasService.getArbolAdmin().subscribe({
      next: (arbol) => {
        this.principales = arbol;
        this.cargando = false;
      },
      error: () => {
        this.cargando = false;
        this.notificaciones.error('No se pudo cargar el catálogo de categorías.');
      }
    });
  }

  // ── Conteos ───────────────────────────────────

  get totalPrincipales(): number {
    return this.principales.length;
  }

  get principalesActivas(): number {
    return this.principales.filter(p => p.activa).length;
  }

  get totalSubcategorias(): number {
    return this.principales.reduce((n, p) => n + (p.subcategorias?.length ?? 0), 0);
  }

  subcategoriasActivas(principal: Categoria): number {
    return (principal.subcategorias ?? []).filter(s => s.activa).length;
  }

  // ── Filtros ───────────────────────────────────

  private normalizar(texto: string): string {
    return texto.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '');
  }

  /**
   * Las principales que se muestran. Una principal se queda si ella misma
   * coincide, o si alguna de sus subcategorías coincide: así buscar "taladro"
   * no esconde la rama donde está.
   */
  get principalesVisibles(): Categoria[] {
    const q = this.normalizar(this.busqueda.trim());

    return this.principales.filter(p => {
      if (this.filtro === 'activas' && !p.activa && this.subcategoriasActivas(p) === 0) return false;
      if (this.filtro === 'inactivas' && p.activa && this.subcategoriasActivas(p) === (p.subcategorias?.length ?? 0)) return false;

      if (q.length < 2) return true;

      if (this.normalizar(p.nombre).includes(q)) return true;
      return (p.subcategorias ?? []).some(s => this.normalizar(s.nombre).includes(q));
    });
  }

  /** Las subcategorías visibles de una principal, con los mismos filtros. */
  subcategoriasVisibles(principal: Categoria): Categoria[] {
    const q = this.normalizar(this.busqueda.trim());
    // Si la principal coincide con la búsqueda, se muestran todas sus hijas
    const principalCoincide = q.length >= 2 && this.normalizar(principal.nombre).includes(q);

    return (principal.subcategorias ?? []).filter(s => {
      if (this.filtro === 'activas' && !s.activa) return false;
      if (this.filtro === 'inactivas' && s.activa) return false;
      if (q.length < 2 || principalCoincide) return true;
      return this.normalizar(s.nombre).includes(q);
    });
  }

  /** Con una búsqueda en curso conviene ver las ramas abiertas. */
  estaAbierta(principal: Categoria): boolean {
    return this.abiertas.has(principal.id) || this.busqueda.trim().length >= 2;
  }

  alternar(principal: Categoria): void {
    if (this.abiertas.has(principal.id)) {
      this.abiertas.delete(principal.id);
    } else {
      this.abiertas.add(principal.id);
    }
  }

  limpiarBusqueda(): void {
    this.busqueda = '';
  }

  // ── Activar y desactivar ──────────────────────

  async cambiarActiva(categoria: Categoria, esPrincipal: boolean): Promise<void> {
    const activar = !categoria.activa;

    // Apagar una principal apaga sus subcategorías: conviene avisarlo antes,
    // porque puede ser mucho más de lo que la persona cree estar tocando.
    if (!activar && esPrincipal) {
      const cuantas = categoria.subcategorias?.length ?? 0;
      const confirmado = await this.notificaciones.confirmarAccion(
        `¿Apagar «${categoria.nombre}»?`,
        cuantas > 0
          ? `También se apagarán sus ${cuantas} subcategorías. Dejará de verse en la ` +
            `tienda y los vendedores no podrán elegirla. Los productos que ya la tengan no se borran.`
          : 'Dejará de verse en la tienda y los vendedores no podrán elegirla.'
      );
      if (!confirmado) return;
    }

    this.categoriasService.cambiarActiva(categoria.id, activar).subscribe({
      next: () => {
        categoria.activa = activar;

        // El backend apaga también las hijas; aquí se refleja sin recargar
        if (esPrincipal) {
          for (const sub of categoria.subcategorias ?? []) sub.activa = activar;
        }

        this.categoriasService.olvidarCache();
        this.notificaciones.exito(
          activar ? `«${categoria.nombre}» está activa.` : `«${categoria.nombre}» quedó apagada.`
        );
      },
      error: (err) => this.notificaciones.error(
        err?.error?.message ?? 'No se pudo cambiar el estado.'
      )
    });
  }

  // ── Formulario ────────────────────────────────

  nuevaPrincipal(): void {
    this.mostrarFormulario = true;
    this.editando = false;
    this.editandoId = '';
    this.padreDelFormulario = null;
    this.form = {
      nombre: '',
      descripcion: '',
      orden: this.principales.length + 1,
      activa: true
    };
  }

  nuevaSubcategoria(principal: Categoria): void {
    this.mostrarFormulario = true;
    this.editando = false;
    this.editandoId = '';
    this.padreDelFormulario = principal;
    this.form = {
      nombre: '',
      descripcion: '',
      orden: (principal.subcategorias?.length ?? 0) + 1,
      activa: true
    };
  }

  editar(categoria: Categoria, padre: Categoria | null): void {
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = categoria.id;
    this.padreDelFormulario = padre;
    this.form = {
      nombre: categoria.nombre,
      descripcion: categoria.descripcion ?? '',
      orden: categoria.orden,
      activa: categoria.activa
    };
  }

  cancelar(): void {
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
    this.padreDelFormulario = null;
  }

  get tituloFormulario(): string {
    if (this.editando) return 'Editar categoría';
    return this.padreDelFormulario
      ? `Nueva subcategoría en ${this.padreDelFormulario.nombre}`
      : 'Nueva categoría principal';
  }

  guardar(): void {
    if (this.guardando) return;

    const nombre = this.form.nombre.trim();
    if (nombre.length < 2) {
      this.notificaciones.advertencia('El nombre debe tener al menos 2 caracteres.');
      return;
    }

    this.guardando = true;

    const datos: Partial<Categoria> = {
      nombre,
      descripcion: this.form.descripcion.trim(),
      orden: this.form.orden,
      activa: this.form.activa,
      // Al editar no se cambia de rama: el backend conserva el padre
      categoriaPadreId: this.editando ? undefined : (this.padreDelFormulario?.id ?? null)
    };

    const peticion$ = this.editando
      ? this.categoriasService.actualizar(this.editandoId, datos)
      : this.categoriasService.crear(datos);

    peticion$.subscribe({
      next: () => {
        this.guardando = false;
        this.categoriasService.olvidarCache();
        this.notificaciones.exito(
          this.editando ? 'Categoría actualizada.' : 'Categoría agregada.'
        );
        // Si se agregó dentro de una principal, se deja abierta para verla
        if (this.padreDelFormulario) this.abiertas.add(this.padreDelFormulario.id);
        this.cancelar();
        this.cargar();
      },
      error: (err) => {
        this.guardando = false;
        this.notificaciones.error(
          err?.error?.message ?? 'No se pudo guardar la categoría.'
        );
      }
    });
  }

  // ── Borrar ────────────────────────────────────

  /**
   * Borrar es la excepción: el backend lo rechaza si la categoría tiene
   * productos o subcategorías, y entonces se muestra su explicación, que dice
   * cuántos productos la están usando.
   */
  async eliminar(categoria: Categoria): Promise<void> {
    const confirmado = await this.notificaciones.confirmarEliminar(categoria.nombre);
    if (!confirmado) return;

    this.categoriasService.eliminar(categoria.id).subscribe({
      next: () => {
        this.categoriasService.olvidarCache();
        this.notificaciones.exito('Categoría eliminada.');
        this.cargar();
      },
      error: (err) => this.notificaciones.error(
        err?.error?.message ?? 'No se pudo eliminar la categoría.'
      )
    });
  }
}
