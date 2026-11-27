import {
  Component, ElementRef, EventEmitter, HostListener, Input, OnDestroy, OnInit, Output
} from '@angular/core';
import { Router } from '@angular/router';
import { Subject, Subscription } from 'rxjs';
import { debounceTime, distinctUntilChanged, switchMap } from 'rxjs/operators';
import {
  ProductosService, SugerenciaProducto
} from '../../../../core/services/productos.service';

/**
 * Buscador del catálogo.
 *
 * Mientras el cliente escribe, muestra debajo los productos que de verdad
 * existen; no adivina ni inventa categorías. Si lo que escribió no coincide con
 * nada pero se parece a algo, ofrece la corrección en lugar de dejarlo en un
 * "no hay resultados", que es donde la gente se va.
 */
@Component({
  selector: 'app-buscador',
  templateUrl: './buscador.component.html',
  styleUrls: ['./buscador.component.scss']
})
export class BuscadorComponent implements OnInit, OnDestroy {
  /** Para buscar solo dentro de un vendedor cuando el catálogo está filtrado. */
  @Input() vendedorId?: string;

  /** El texto con el que arranca, tomado de la URL. */
  @Input() set inicial(valor: string | undefined) {
    if (valor !== undefined && valor !== this.texto) this.texto = valor;
  }

  /** Se emite al confirmar la búsqueda, para que el catálogo filtre. */
  @Output() buscar = new EventEmitter<string>();

  texto = '';
  productos: SugerenciaProducto[] = [];
  correccion: string | null = null;

  abierto = false;
  cargando = false;

  /** Cuál de las sugerencias está resaltada con las flechas del teclado. */
  activo = -1;

  private tecleo = new Subject<string>();
  private subs: Subscription[] = [];

  constructor(
    private productosService: ProductosService,
    private router: Router,
    private elemento: ElementRef<HTMLElement>
  ) { }

  ngOnInit(): void {
    this.subs.push(
      this.tecleo.pipe(
        // Un cuarto de segundo: suficiente para no pedir en cada tecla, poco
        // para que la lista se sienta inmediata
        debounceTime(250),
        distinctUntilChanged(),
        switchMap(q => {
          this.cargando = true;
          return this.productosService.getSugerencias(q, this.vendedorId);
        })
      ).subscribe({
        next: (res) => {
          this.productos = res.productos ?? [];
          this.correccion = res.sugerencia;
          this.cargando = false;
          this.activo = -1;
          this.abierto = true;
        },
        error: () => {
          this.productos = [];
          this.correccion = null;
          this.cargando = false;
        }
      })
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }

  // ── Escribir ──────────────────────────────────

  alEscribir(): void {
    const q = this.texto.trim();

    if (q.length < 2) {
      this.productos = [];
      this.correccion = null;
      this.abierto = false;
      return;
    }

    this.tecleo.next(q);
  }

  limpiar(): void {
    this.texto = '';
    this.productos = [];
    this.correccion = null;
    this.abierto = false;
    this.buscar.emit('');
  }

  // ── Elegir ────────────────────────────────────

  /** Enter sin nada resaltado: filtra el catálogo con lo escrito. */
  confirmar(): void {
    if (this.activo >= 0 && this.productos[this.activo]) {
      this.irAProducto(this.productos[this.activo]);
      return;
    }

    this.abierto = false;
    this.buscar.emit(this.texto.trim());
  }

  irAProducto(p: SugerenciaProducto): void {
    this.abierto = false;
    this.router.navigate(['/catalogo', p.id]);
  }

  usarCorreccion(): void {
    if (!this.correccion) return;

    this.texto = this.correccion;
    this.correccion = null;
    this.alEscribir();
  }

  // ── Teclado ───────────────────────────────────

  alBajar(evento: Event): void {
    if (!this.productos.length) return;

    evento.preventDefault();   // que no mueva el cursor dentro del campo
    this.activo = (this.activo + 1) % this.productos.length;
  }

  alSubir(evento: Event): void {
    if (!this.productos.length) return;

    evento.preventDefault();
    this.activo = this.activo <= 0 ? this.productos.length - 1 : this.activo - 1;
  }

  alEscapar(): void {
    this.abierto = false;
    this.activo = -1;
  }

  // ── Cerrar al tocar fuera ─────────────────────

  @HostListener('document:click', ['$event'])
  alTocarFuera(evento: MouseEvent): void {
    if (!this.elemento.nativeElement.contains(evento.target as Node)) {
      this.abierto = false;
    }
  }

  get hayAlgoQueMostrar(): boolean {
    return this.abierto && (this.productos.length > 0 || !!this.correccion || this.cargando);
  }

  /** Para que no se repita el texto del producto si ya trae la variante. */
  nombreCorto(p: SugerenciaProducto): string {
    return p.nombre;
  }
}
