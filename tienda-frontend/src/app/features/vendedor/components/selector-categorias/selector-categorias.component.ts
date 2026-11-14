import { Component, EventEmitter, Input, OnInit, Output } from '@angular/core';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { Categoria, CategoriaConRuta } from '../../../../core/models/categoria.model';

/**
 * Selector de categorías pensado para quien no usa seguido este tipo de
 * sistemas.
 *
 * La idea de fondo: un campo de búsqueda vacío obliga a adivinar qué escribir.
 * Aquí se muestran las categorías y la persona va eligiendo, que es mucho más
 * fácil que recordar. El buscador queda como atajo para quien ya sabe lo que
 * quiere, no como única puerta.
 *
 * Dos pasos: categorías principales, y dentro, sus subcategorías.
 */
@Component({
  selector: 'app-selector-categorias',
  templateUrl: './selector-categorias.component.html',
  styleUrls: ['./selector-categorias.component.scss']
})
export class SelectorCategoriasComponent implements OnInit {
  /** Lo ya elegido. El componente padre manda y recibe esta lista. */
  @Input() seleccionadas: CategoriaConRuta[] = [];
  @Output() seleccionadasChange = new EventEmitter<CategoriaConRuta[]>();

  abierto = false;
  cargando = true;

  /** 'principales' o las subcategorías de la que se abrió. */
  vista: 'principales' | 'subcategorias' = 'principales';
  principalAbierta: Categoria | null = null;

  principales: Categoria[] = [];
  private catalogo: CategoriaConRuta[] = [];
  private catalogoNormalizado: { cat: CategoriaConRuta; texto: string }[] = [];

  busqueda = '';
  resultados: CategoriaConRuta[] = [];

  /**
   * Las últimas que usó esta persona, guardadas en su navegador.
   *
   * Un vendedor sube muchos productos parecidos: tenerlas a un toque le ahorra
   * recorrer el catálogo cada vez. Es una comodidad, así que si el navegador no
   * deja guardar, simplemente no aparecen.
   */
  recientes: CategoriaConRuta[] = [];
  private readonly CLAVE_RECIENTES = 'categorias-recientes';

  constructor(private categoriasService: CategoriasService) {}

  ngOnInit(): void {
    this.categoriasService.getArbol().subscribe({
      next: (arbol) => {
        this.principales = arbol;
        this.cargando = false;
      },
      error: () => this.cargando = false
    });

    this.categoriasService.getPlanas().subscribe({
      next: (planas) => {
        this.catalogo = planas;
        this.catalogoNormalizado = planas.map(cat => ({
          cat,
          texto: this.normalizar(`${cat.nombre} ${cat.padre}`)
        }));
        this.cargarRecientes();
      }
    });
  }

  // ── Abrir y cerrar ────────────────────────────

  abrir(): void {
    this.abierto = true;
    this.vista = 'principales';
    this.principalAbierta = null;
    this.busqueda = '';
    this.resultados = [];
  }

  cerrar(): void {
    this.abierto = false;
  }

  volver(): void {
    this.vista = 'principales';
    this.principalAbierta = null;
  }

  // ── Navegación ────────────────────────────────

  abrirPrincipal(principal: Categoria): void {
    // Una categoría sin subcategorías se elige directamente: no tiene sentido
    // abrir una pantalla vacía.
    if (!principal.subcategorias || principal.subcategorias.length === 0) {
      this.elegirPrincipalCompleta(principal);
      return;
    }

    this.principalAbierta = principal;
    this.vista = 'subcategorias';
  }

  get subcategoriasVisibles(): Categoria[] {
    return this.principalAbierta?.subcategorias ?? [];
  }

  /** Cuántas de las subcategorías de una principal ya están elegidas. */
  cuantasElegidas(principal: Categoria): number {
    const ids = new Set(this.seleccionadas.map(s => s.id));
    const propias = (principal.subcategorias ?? []).filter(s => ids.has(s.id)).length;
    return propias + (ids.has(principal.id) ? 1 : 0);
  }

  estaElegida(id: string): boolean {
    return this.seleccionadas.some(s => s.id === id);
  }

  // ── Elegir ────────────────────────────────────

  elegirSubcategoria(sub: Categoria): void {
    if (!this.principalAbierta) return;

    this.alternar({
      id: sub.id,
      nombre: sub.nombre,
      padre: this.principalAbierta.nombre,
      padreId: this.principalAbierta.id,
      ruta: `${this.principalAbierta.nombre} › ${sub.nombre}`,
      esPrincipal: false
    });
  }

  /** Para el producto que no encaja en ninguna subcategoría concreta. */
  elegirPrincipalCompleta(principal: Categoria): void {
    this.alternar({
      id: principal.id,
      nombre: principal.nombre,
      padre: '',
      padreId: principal.id,
      ruta: principal.nombre,
      esPrincipal: true
    });
  }

  elegirResultado(resultado: CategoriaConRuta): void {
    this.alternar(resultado);
  }

  /**
   * Un toque agrega, otro quita. Más simple que distinguir entre agregar y
   * borrar con botones distintos, y perdona el toque accidental.
   */
  private alternar(categoria: CategoriaConRuta): void {
    const ya = this.seleccionadas.some(s => s.id === categoria.id);

    this.seleccionadas = ya
      ? this.seleccionadas.filter(s => s.id !== categoria.id)
      : [...this.seleccionadas, categoria];

    if (!ya) this.guardarReciente(categoria);

    this.seleccionadasChange.emit(this.seleccionadas);
  }

  quitar(id: string): void {
    this.seleccionadas = this.seleccionadas.filter(s => s.id !== id);
    this.seleccionadasChange.emit(this.seleccionadas);
  }

  // ── Buscador ──────────────────────────────────

  alBuscar(): void {
    const q = this.normalizar(this.busqueda.trim());

    if (q.length < 2) {
      this.resultados = [];
      return;
    }

    this.resultados = this.catalogoNormalizado
      .filter(e => e.texto.includes(q))
      .sort((a, b) => {
        const empiezaA = this.normalizar(a.cat.nombre).startsWith(q) ? 0 : 1;
        const empiezaB = this.normalizar(b.cat.nombre).startsWith(q) ? 0 : 1;
        if (empiezaA !== empiezaB) return empiezaA - empiezaB;
        return a.cat.nombre.length - b.cat.nombre.length;
      })
      .slice(0, 12)
      .map(e => e.cat);
  }

  limpiarBusqueda(): void {
    this.busqueda = '';
    this.resultados = [];
  }

  /** Minúsculas y sin acentos: "electricas" encuentra "Eléctricas". */
  private normalizar(texto: string): string {
    return texto.toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '');
  }

  // ── Recientes ─────────────────────────────────

  private cargarRecientes(): void {
    try {
      const guardado = localStorage.getItem(this.CLAVE_RECIENTES);
      if (!guardado) return;

      const ids: string[] = JSON.parse(guardado);
      // Se resuelven contra el catálogo actual: si una categoría se desactivó
      // o cambió de nombre, no se muestra algo que ya no existe.
      this.recientes = ids
        .map(id => this.catalogo.find(c => c.id === id))
        .filter((c): c is CategoriaConRuta => !!c)
        .slice(0, 6);
    } catch {
      this.recientes = [];
    }
  }

  private guardarReciente(categoria: CategoriaConRuta): void {
    this.recientes = [
      categoria,
      ...this.recientes.filter(r => r.id !== categoria.id)
    ].slice(0, 6);

    try {
      localStorage.setItem(
        this.CLAVE_RECIENTES,
        JSON.stringify(this.recientes.map(r => r.id))
      );
    } catch {
      // El navegador no deja guardar: las recientes se pierden al recargar y ya
    }
  }

  // ── Resumen para el padre ─────────────────────

  get gruposElegidos(): { padre: string; items: CategoriaConRuta[] }[] {
    const grupos = new Map<string, { padre: string; items: CategoriaConRuta[] }>();

    for (const cat of this.seleccionadas) {
      let grupo = grupos.get(cat.padreId);
      if (!grupo) {
        grupo = { padre: cat.esPrincipal ? cat.nombre : cat.padre, items: [] };
        grupos.set(cat.padreId, grupo);
      }
      grupo.items.push(cat);
    }

    return [...grupos.values()];
  }
}
