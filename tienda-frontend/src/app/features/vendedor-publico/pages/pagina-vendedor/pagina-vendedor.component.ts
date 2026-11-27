import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { Subscription } from 'rxjs';
import { VendedorPublicoService } from '../../../../core/services/vendedor-publico.service';
import { VendedorPagina } from '../../../../core/models/vendedor-pagina.model';
import {
  HorarioDia,
  Local,
  NOMBRES_DIA,
  ORDEN_SEMANA
} from '../../../../core/models/perfil.model';
import { Miga } from '../../../../shared/components/migas/migas.component';

interface LineaHorario {
  etiqueta: string;
  texto: string;
  aviso: string;
  cerrado: boolean;
}

@Component({
  selector: 'app-pagina-vendedor',
  templateUrl: './pagina-vendedor.component.html',
  styleUrls: ['./pagina-vendedor.component.scss']
})
export class PaginaVendedorComponent implements OnInit, OnDestroy {
  vendedor: VendedorPagina | null = null;
  cargando = true;
  noExiste = false;

  /** Local cuyo mapa se está mostrando. */
  localEnMapa: Local | null = null;

  private subs: Subscription[] = [];

  constructor(
    private ruta: ActivatedRoute,
    private router: Router,
    private servicio: VendedorPublicoService,
    private sanitizer: DomSanitizer
  ) { }

  ngOnInit(): void {
    // paramMap y no snapshot: si alguien navega de un vendedor a otro sin
    // recargar, la página se tiene que volver a armar
    this.subs.push(
      this.ruta.paramMap.subscribe(params => {
        const slug = params.get('slug');
        if (!slug) {
          this.noExiste = true;
          this.cargando = false;
          return;
        }
        this.cargar(slug);
      })
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }

  private cargar(slug: string): void {
    this.cargando = true;
    this.noExiste = false;
    this.vendedor = null;

    this.subs.push(
      this.servicio.getPorSlug(slug).subscribe({
        next: (v) => {
          this.vendedor = v;
          this.localEnMapa = (v.locales || []).find(l => this.tieneMapa(l)) || null;
          this.cargando = false;
        },
        error: () => {
          this.noExiste = true;
          this.cargando = false;
        }
      })
    );
  }

  get migas(): Miga[] {
    return [
      { texto: 'Inicio', enlace: '/' },
      { texto: 'Catálogo', enlace: '/catalogo' },
      { texto: this.vendedor?.nombre ?? 'Tienda' }
    ];
  }

  // ── Horarios ──────────────────────────────────

  /**
   * Los días en renglones legibles, juntando los seguidos con el mismo horario.
   * Es la misma regla que usa el bot, para que la página y WhatsApp no se
   * contradigan.
   */
  lineas(horarios: HorarioDia[] | undefined): LineaHorario[] {
    const porDia = new Map<number, HorarioDia>();
    (horarios || []).forEach(h => porDia.set(h.dia, h));

    const salida: LineaHorario[] = [];
    let grupo: number[] = [];
    let firma: string | null = null;

    const cerrar = () => {
      if (!grupo.length) return;

      const d = porDia.get(grupo[0]);
      const etiqueta = grupo.length === 1
        ? NOMBRES_DIA[grupo[0]]
        : `${NOMBRES_DIA[grupo[0]]} a ${NOMBRES_DIA[grupo[grupo.length - 1]]}`;

      salida.push({
        etiqueta,
        texto: d?.abierto ? this.rango(d) : 'Cerrado',
        aviso: d?.aviso || '',
        cerrado: !d?.abierto
      });
    };

    for (const n of ORDEN_SEMANA) {
      const d = porDia.get(n);
      const actual = `${d?.abierto}|${d?.abre}|${d?.cierra}|${d?.aviso}`;

      if (actual === firma) {
        grupo.push(n);
      } else {
        cerrar();
        grupo = [n];
        firma = actual;
      }
    }
    cerrar();

    return salida;
  }

  private rango(d: HorarioDia): string {
    const a = this.hora(d.abre);
    const c = this.hora(d.cierra);
    if (a && c) return `${a} a ${c}`;
    return a || c || 'Horario por confirmar';
  }

  /** "09:00" → "9:00 am". Nadie en el municipio lee horarios de 24 horas. */
  hora(texto: string): string {
    const crudo = (texto || '').trim();
    if (!crudo) return '';

    const partes = crudo.split(':');
    const h = Number(partes[0]);
    const m = Number(partes[1] ?? 0);
    if (isNaN(h) || isNaN(m)) return crudo;

    const sufijo = h < 12 ? 'am' : 'pm';
    const h12 = h % 12 || 12;
    return `${h12}:${String(m).padStart(2, '0')} ${sufijo}`;
  }

  get hayHorarioDeEntrega(): boolean {
    return (this.vendedor?.horariosEntrega || []).some(d => d.abierto);
  }

  get localesConHorario(): Local[] {
    return (this.vendedor?.locales || [])
      .filter(l => (l.horarios || []).some(h => h.abierto));
  }

  // ── Mapa ──────────────────────────────────────

  tieneMapa(l: Local): boolean {
    return l.latitud != null && l.longitud != null;
  }

  get algunLocalConMapa(): boolean {
    return (this.vendedor?.locales || []).some(l => this.tieneMapa(l));
  }

  verEnMapa(l: Local): void {
    if (this.tieneMapa(l)) this.localEnMapa = l;
  }

  /**
   * El mapa va en un iframe de Google con output=embed: no necesita llave de
   * API, así que no hay nada que exponer ni que pagar.
   */
  get urlMapa(): SafeResourceUrl | null {
    const l = this.localEnMapa;
    if (!l || !this.tieneMapa(l)) return null;

    const url = `https://www.google.com/maps?q=${l.latitud},${l.longitud}&z=16&output=embed`;
    return this.sanitizer.bypassSecurityTrustResourceUrl(url);
  }

  enlaceMapa(l: Local): string {
    return `https://www.google.com/maps/search/?api=1&query=${l.latitud},${l.longitud}`;
  }

  // ── Acciones ──────────────────────────────────

  get enlaceWhatsapp(): string {
    if (!this.vendedor) return '';

    // El texto evita las palabras "pedido" y "carrito": el bot las entiende
    // como que el cliente trae un código de la tienda, y al no encontrarlo
    // respondía con un error en el primer mensaje de la conversación.
    // Un saludo simple lo lleva a presentarse y mandar el catálogo.
    const texto = encodeURIComponent('Hola, vi su página en línea.');

    return `https://wa.me/${this.vendedor.whatsappNumero}?text=${texto}`;
  }

  /** Manda al catálogo filtrado por este vendedor. */
  verProductos(): void {
    if (!this.vendedor) return;

    // El id va en la URL para que el enlace se pueda compartir y para que el
    // catálogo pueda ofrecer quitar el filtro
    this.router.navigate(['/catalogo'], {
      queryParams: { vendedorId: this.vendedor.id }
    });
  }
}
