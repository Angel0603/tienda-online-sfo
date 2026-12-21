import { ChangeDetectionStrategy, Component, Input } from '@angular/core';

/**
 * Los iconos de la tienda.
 *
 * ── Por qué sustituyen a los emojis ─────────────────────────────────────────
 *
 * 🏪 📍 📞 🚚 se dibujan distinto en cada sistema: en Android son de Google, en
 * iPhone de Apple, en Windows otra cosa. Varios salen a color cuando el resto
 * de la interfaz es monocroma, ninguno hereda el color del texto, y su tamaño
 * no sigue la escala tipográfica. No se puede diseñar con algo cuyo aspecto no
 * controlas.
 *
 * Estos heredan el color con `currentColor` y el tamaño se pide en píxeles.
 *
 * ── Por qué no una fuente de iconos ─────────────────────────────────────────
 *
 * La fuente de Material Symbols completa pesa 295 KB porque trae más de 3,800
 * iconos; aquí se usan cuarenta. Dibujados en línea no hay petición, no hay
 * parpadeo mientras llega, y entran al paquete principal.
 *
 * ── Por qué un `ngSwitch` y no `innerHTML` ──────────────────────────────────
 *
 * Meter el SVG con `innerHTML` obliga a desactivar el saneado de Angular, y el
 * SVG tiene su propio espacio de nombres, que `innerHTML` no siempre respeta.
 * Con el `ngSwitch` las figuras son plantilla de verdad: Angular las compila y
 * solo pinta la que corresponde.
 *
 * ── Cómo se usan ────────────────────────────────────────────────────────────
 *
 *   <app-icono nombre="basura"></app-icono>
 *   <app-icono nombre="telefono" [tamano]="16"></app-icono>
 *   <app-icono nombre="cerrar" etiqueta="Quitar del carrito"></app-icono>
 *
 * Sin `etiqueta`, el icono queda oculto para los lectores de pantalla: es lo
 * correcto cuando al lado hay un texto que ya dice lo mismo. Con `etiqueta`,
 * se anuncia — para los botones que son solo el icono.
 */

export type NombreIcono =
  // básicos
  | 'buscar'
  | 'cerrar'
  | 'mas'
  | 'menos'
  | 'check'
  | 'check-circulo'
  | 'alerta'
  | 'punto'
  // flechas
  | 'flecha-arriba'
  | 'flecha-abajo'
  | 'flecha-izquierda'
  | 'flecha-derecha'
  // acciones
  | 'basura'
  | 'lapiz'
  | 'guardar'
  | 'copiar'
  | 'enlace'
  | 'recargar'
  | 'prohibido'
  | 'ojo'
  | 'ojo-cerrado'
  | 'qr'
  | 'filtros'
  | 'camara'
  | 'tijeras'
  | 'carpeta-editar'
  | 'mas-circulo'
  | 'buscar-categoria'
  // formas de pago
  | 'efectivo'
  | 'transferencia'
  | 'tarjeta'
  // tienda y pedidos
  | 'carrito'
  | 'tienda'
  | 'caja'
  | 'camion'
  | 'moto'
  | 'megafono'
  | 'campana'
  | 'reloj'
  | 'reloj-arena'
  | 'carpetas'
  | 'bot'
  | 'usuario'
  | 'imagen'
  | 'whatsapp'
  // contacto y ubicación
  | 'telefono'
  | 'pin'
  | 'chincheta'
  | 'mapa'
  | 'brujula'
  | 'user';

@Component({
  selector: 'app-icono',
  template: `
    <svg
      [style.width.px]="tamano"
      [style.height.px]="tamano"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      [attr.stroke-width]="grosor"
      stroke-linecap="round"
      stroke-linejoin="round"
      [attr.role]="etiqueta ? 'img' : null"
      [attr.aria-label]="etiqueta || null"
      [attr.aria-hidden]="etiqueta ? null : 'true'"
      focusable="false"
    >
      <ng-container [ngSwitch]="nombre">
        <ng-container *ngSwitchCase="'buscar'">
          <circle cx="11" cy="11" r="7" />
          <path d="M16.2 16.2L21 21" />
        </ng-container>

        <ng-container *ngSwitchCase="'cerrar'">
          <path d="M6.5 6.5L17.5 17.5" />
          <path d="M17.5 6.5L6.5 17.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'mas'">
          <path d="M12 5.5V18.5" />
          <path d="M5.5 12H18.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'menos'">
          <path d="M5.5 12H18.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'check'">
          <path d="M5 12.5L9.8 17.3L19 7" />
        </ng-container>

        <ng-container *ngSwitchCase="'check-circulo'">
          <circle cx="12" cy="12" r="8.5" />
          <path d="M8.2 12.3L10.9 15L15.8 9.4" />
        </ng-container>

        <ng-container *ngSwitchCase="'alerta'">
          <circle cx="12" cy="12" r="8.5" />
          <path d="M12 7.6V12.9" />
          <!-- El punto va como círculo relleno: un trazo de largo cero no se
               pinta en todos los navegadores. -->
          <circle
            cx="12"
            cy="16.3"
            r="0.95"
            fill="currentColor"
            stroke="none"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'punto'">
          <circle cx="12" cy="12" r="2.6" fill="currentColor" stroke="none" />
        </ng-container>

        <ng-container *ngSwitchCase="'flecha-arriba'">
          <path d="M5.5 14.5L12 8L18.5 14.5" />
        </ng-container>
        <ng-container *ngSwitchCase="'flecha-abajo'">
          <path d="M5.5 9.5L12 16L18.5 9.5" />
        </ng-container>
        <ng-container *ngSwitchCase="'flecha-izquierda'">
          <path d="M14.5 5.5L8 12L14.5 18.5" />
        </ng-container>
        <ng-container *ngSwitchCase="'flecha-derecha'">
          <path d="M9.5 5.5L16 12L9.5 18.5" />
        </ng-container>

        <!-- Bote de basura -->
        <ng-container *ngSwitchCase="'basura'">
          <path d="M4 6.5H20" />
          <path
            d="M9.5 6.5V5a1.5 1.5 0 0 1 1.5-1.5h2a1.5 1.5 0 0 1 1.5 1.5v1.5"
          />
          <path
            d="M6.3 6.5l.85 12.9a1.6 1.6 0 0 0 1.6 1.1h6.5a1.6 1.6 0 0 0 1.6-1.1l.85-12.9"
          />
          <path d="M10.3 10.5v6" />
          <path d="M13.7 10.5v6" />
        </ng-container>

        <!-- Lápiz: editar -->
        <ng-container *ngSwitchCase="'lapiz'">
          <path d="M4.5 19.5h3.6L19 9a2 2 0 0 0-2.8-2.8L5.7 16.7l-1.2 2.8Z" />
          <path d="M14.9 7.5l2.6 2.6" />
        </ng-container>

        <ng-container *ngSwitchCase="'guardar'">
          <path
            d="M5 4.5h10.6L19.5 8.4V18a1.5 1.5 0 0 1-1.5 1.5H5A1.5 1.5 0 0 1 3.5 18V6A1.5 1.5 0 0 1 5 4.5Z"
          />
          <path d="M7.5 4.5v5h7v-5" />
          <path d="M7.5 19.5v-5h9v5" />
        </ng-container>

        <ng-container *ngSwitchCase="'copiar'">
          <rect x="9" y="9" width="11" height="11" rx="2.2" />
          <path
            d="M6.5 15H5.5A1.5 1.5 0 0 1 4 13.5V5.5A1.5 1.5 0 0 1 5.5 4h8A1.5 1.5 0 0 1 15 5.5v1"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'enlace'">
          <path
            d="M10 13.6a4.2 4.2 0 0 0 6 0l2.6-2.6a4.2 4.2 0 1 0-6-6l-1.3 1.3"
          />
          <path
            d="M14 10.4a4.2 4.2 0 0 0-6 0L5.4 13a4.2 4.2 0 1 0 6 6l1.3-1.3"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'recargar'">
          <path d="M20.3 12a8.3 8.3 0 1 1-2.7-6.1" />
          <path d="M20.8 4v4.6h-4.6" />
        </ng-container>

        <ng-container *ngSwitchCase="'prohibido'">
          <circle cx="12" cy="12" r="8.5" />
          <path d="M6 6L18 18" />
        </ng-container>

        <ng-container *ngSwitchCase="'ojo'">
          <path
            d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12Z"
          />
          <circle cx="12" cy="12" r="3" />
        </ng-container>

        <ng-container *ngSwitchCase="'ojo-cerrado'">
          <path d="M4 4L20 20" />
          <path d="M9.7 9.8a3 3 0 0 0 4.3 4.3" />
          <path
            d="M6.4 6.6C4 8.3 2.5 12 2.5 12s3.5 6.5 9.5 6.5c1.5 0 2.9-.4 4.1-1"
          />
          <path
            d="M19.1 15.1c1.5-1.5 2.4-3.1 2.4-3.1S18 5.5 12 5.5c-.7 0-1.3.1-1.9.2"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'qr'">
          <rect x="3.5" y="3.5" width="6.5" height="6.5" rx="1.3" />
          <rect x="14" y="3.5" width="6.5" height="6.5" rx="1.3" />
          <rect x="3.5" y="14" width="6.5" height="6.5" rx="1.3" />
          <path d="M14 14h3.2v3.2H14z" />
          <path d="M20.5 14v3.2" />
          <path d="M17.2 20.5h3.3" />
        </ng-container>

        <ng-container *ngSwitchCase="'filtros'">
          <path d="M3 7.5H9" />
          <path d="M13 7.5H21" />
          <circle cx="11" cy="7.5" r="2" />
          <path d="M3 16.5H15" />
          <path d="M19 16.5H21" />
          <circle cx="17" cy="16.5" r="2" />
        </ng-container>

        <ng-container *ngSwitchCase="'camara'">
          <path d="M3.5 8.6h3.2l1.6-2.5h7.4l1.6 2.5h3.2V19H3.5z" />
          <circle cx="12" cy="13.4" r="3.5" />
        </ng-container>

        <!-- Tijeras: quitar el fondo de una foto -->
        <ng-container *ngSwitchCase="'tijeras'">
          <circle cx="6.5" cy="18" r="2.6" />
          <circle cx="6.5" cy="6" r="2.6" />
          <path d="M8.7 7.7L19 18" />
          <path d="M8.7 16.3L19 6" />
        </ng-container>

        <ng-container *ngSwitchCase="'carrito'">
          <path d="M2.5 4.5H5l2.6 10.7h11L21 7.8H6.1" />
          <circle cx="9.6" cy="19" r="1.5" />
          <circle cx="17.4" cy="19" r="1.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'tienda'">
          <path d="M3 9.2L5.1 4.5H18.9L21 9.2" />
          <path d="M4.6 9.2V19.5H19.4V9.2" />
          <path d="M9.6 19.5V14H14.4V19.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'caja'">
          <path d="M3.5 7.8L12 3.5L20.5 7.8V16.2L12 20.5L3.5 16.2Z" />
          <path d="M3.5 7.8L12 12.1L20.5 7.8" />
          <path d="M12 12.1V20.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'camion'">
          <path d="M2.5 6.5h11v11h-11z" />
          <path d="M13.5 10h3.6l3.4 3.6v3.9h-7z" />
          <circle cx="7" cy="18.4" r="1.8" />
          <circle cx="17" cy="18.4" r="1.8" />
        </ng-container>

        <!-- Moto: entrega a domicilio -->
        <ng-container *ngSwitchCase="'moto'">
          <circle cx="5.5" cy="17.5" r="3" />
          <circle cx="18.5" cy="17.5" r="3" />
          <path d="M8.5 17.5h5.6l2.6-6h-4.2l-1.6-3H8" />
          <path d="M14.5 4.5h3" />
        </ng-container>

        <!-- Megáfono: avisar al cliente -->
        <ng-container *ngSwitchCase="'megafono'">
          <path d="M3.5 10v4h3l5.5 4.2V5.8L6.5 10h-3Z" />
          <path d="M16 9.6a4 4 0 0 1 0 4.8" />
          <path d="M18.6 7a7.3 7.3 0 0 1 0 10" />
        </ng-container>

        <ng-container *ngSwitchCase="'campana'">
          <path d="M18 9.5a6 6 0 1 0-12 0c0 5-2 6.5-2 6.5h16s-2-1.5-2-6.5" />
          <path d="M13.8 19.5a2.1 2.1 0 0 1-3.6 0" />
        </ng-container>

        <ng-container *ngSwitchCase="'reloj'">
          <circle cx="12" cy="12" r="8.5" />
          <path d="M12 7.2V12l3.2 2" />
        </ng-container>

        <!-- Reloj de arena: en espera -->
        <ng-container *ngSwitchCase="'reloj-arena'">
          <path d="M7 3.5h10" />
          <path d="M7 20.5h10" />
          <path d="M8 3.5c0 4.2 8 4.2 8 8.5s-8 4.3-8 8.5" />
          <path d="M16 3.5c0 4.2-8 4.2-8 8.5s8 4.3 8 8.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'carpetas'">
          <path
            d="M3.5 7.6A1.6 1.6 0 0 1 5.1 6h3.3l1.7 2h7.8A1.6 1.6 0 0 1 19.5 9.6v8A1.6 1.6 0 0 1 17.9 19H5.1a1.6 1.6 0 0 1-1.6-1.4Z"
          />
        </ng-container>

        <!-- Estos dos vienen de Material Symbols y son de relleno, no de
             trazo: llevan fill y stroke propios para no heredar los del
             elemento de arriba. Por eso tampoco les afecta [grosor]. -->
        <ng-container *ngSwitchCase="'carpeta-editar'">
          <path
            fill="currentColor"
            stroke="none"
            d="M4 18V6zm0 2q-.825 0-1.412-.587T2 18V6q0-.825.588-1.412T4 4h5.175q.4 0 .763.15t.637.425L12 6h8q.825 0 1.413.588T22 8v2q0 .425-.288.713T21 11t-.712-.288T20 10V8h-8.825l-2-2H4v12h7q.425 0 .713.288T12 19t-.288.713T11 20zm10 1v-1.65q0-.2.075-.387t.225-.338l5.225-5.2q.225-.225.5-.325t.55-.1q.3 0 .575.113t.5.337l.925.925q.2.225.313.5t.112.55t-.1.563t-.325.512l-5.2 5.2q-.15.15-.337.225T16.65 22H15q-.425 0-.712-.287T14 21m7.5-5.575l-.925-.925zm-6 5.075h.95l3.025-3.05l-.45-.475l-.475-.45l-3.05 3.025zm3.525-3.525l-.475-.45l.925.925z"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'mas-circulo'">
          <path
            fill="currentColor"
            stroke="none"
            d="M11 13v3q0 .425.288.713T12 17t.713-.288T13 16v-3h3q.425 0 .713-.288T17 12t-.288-.712T16 11h-3V8q0-.425-.288-.712T12 7t-.712.288T11 8v3H8q-.425 0-.712.288T7 12t.288.713T8 13zm1 9q-2.075 0-3.9-.788t-3.175-2.137T2.788 15.9T2 12t.788-3.9t2.137-3.175T8.1 2.788T12 2t3.9.788t3.175 2.137T21.213 8.1T22 12t-.788 3.9t-2.137 3.175t-3.175 2.138T12 22m0-2q3.35 0 5.675-2.325T20 12t-2.325-5.675T12 4T6.325 6.325T4 12t2.325 5.675T12 20m0-8"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'buscar-categoria'">
          <path
            fill="currentColor"
            stroke="none"
            d="M3 20.5q-.425 0-.712-.288T2 19.5v-6q0-.425.288-.712T3 12.5h6q.425 0 .713.288T10 13.5v6q0 .425-.288.713T9 20.5zm1-2h4v-4H4zM14.725 10h-7.45q-.575 0-.862-.513t.012-1.012L10.15 2.4q.3-.5.85-.5t.85.5l3.725 6.075q.3.5.013 1.013t-.863.512M9.05 8h3.9L11 4.85zm11.825 14.25l-1.95-1.95q-.525.35-1.137.525T16.5 21q-1.875 0-3.187-1.312T12 16.5t1.313-3.187T16.5 12t3.188 1.313T21 16.5q0 .65-.175 1.263t-.5 1.137l1.95 1.95q.275.275.275.7t-.275.7t-.7.275t-.7-.275m-2.6-3.975Q19 17.55 19 16.5t-.725-1.775T16.5 14t-1.775.725T14 16.5t.725 1.775T16.5 19t1.775-.725M11 8"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'efectivo'">
          <rect x="2.5" y="6.5" width="19" height="11" rx="2" />
          <circle cx="12" cy="12" r="2.6" />
          <path d="M6 10v4" />
          <path d="M18 10v4" />
        </ng-container>

        <ng-container *ngSwitchCase="'transferencia'">
          <path d="M4 9h13" />
          <path d="M14 6l3 3-3 3" />
          <path d="M20 15H7" />
          <path d="M10 12l-3 3 3 3" />
        </ng-container>

        <ng-container *ngSwitchCase="'tarjeta'">
          <rect x="2.5" y="5.5" width="19" height="13" rx="2.5" />
          <path d="M2.5 9.8h19" />
          <path d="M6 14.6h3.5" />
        </ng-container>

        <ng-container *ngSwitchCase="'bot'">
          <rect x="4" y="7.5" width="16" height="12" rx="3" />
          <circle
            cx="9.2"
            cy="13.2"
            r="1.15"
            fill="currentColor"
            stroke="none"
          />
          <circle
            cx="14.8"
            cy="13.2"
            r="1.15"
            fill="currentColor"
            stroke="none"
          />
          <path d="M12 7.5V4.8" />
          <circle cx="12" cy="3.6" r="1.1" />
          <path d="M4 12.5H2.3" />
          <path d="M21.7 12.5H20" />
        </ng-container>

        <ng-container *ngSwitchCase="'usuario'">
          <circle cx="12" cy="8" r="3.8" />
          <path d="M4.8 20c0-3.7 3.3-5.7 7.2-5.7s7.2 2 7.2 5.7" />
        </ng-container>

        <ng-container *ngSwitchCase="'imagen'">
          <rect x="3" y="4.5" width="18" height="15" rx="2.5" />
          <circle cx="8.8" cy="10" r="1.6" />
          <path d="M3.4 17.2L9 12.2L13.4 16L16.6 13.4L20.6 17" />
        </ng-container>

        <ng-container *ngSwitchCase="'whatsapp'">
          <path
            fill="currentColor"
            stroke="none"
            d="M19.05 4.91A9.82 9.82 0 0 0 12.04 2c-5.46 0-9.91 4.45-9.91 9.91c0 1.75.46 3.45 1.32 4.95L2.05 22l5.25-1.38c1.45.79 3.08 1.21 4.74 1.21c5.46 0 9.91-4.45 9.91-9.91c0-2.65-1.03-5.14-2.9-7.01m-7.01 15.24c-1.48 0-2.93-.4-4.2-1.15l-.3-.18l-3.12.82l.83-3.04l-.2-.31a8.26 8.26 0 0 1-1.26-4.38c0-4.54 3.7-8.24 8.24-8.24c2.2 0 4.27.86 5.82 2.42a8.18 8.18 0 0 1 2.41 5.83c.02 4.54-3.68 8.23-8.22 8.23m4.52-6.16c-.25-.12-1.47-.72-1.69-.81c-.23-.08-.39-.12-.56.12c-.17.25-.64.81-.78.97c-.14.17-.29.19-.54.06c-.25-.12-1.05-.39-1.99-1.23c-.74-.66-1.23-1.47-1.38-1.72c-.14-.25-.02-.38.11-.51c.11-.11.25-.29.37-.43s.17-.25.25-.41c.08-.17.04-.31-.02-.43s-.56-1.34-.76-1.84c-.2-.48-.41-.42-.56-.43h-.48c-.17 0-.43.06-.66.31c-.22.25-.86.85-.86 2.07s.89 2.4 1.01 2.56c.12.17 1.75 2.67 4.23 3.74c.59.26 1.05.41 1.41.52c.59.19 1.13.16 1.56.1c.48-.07 1.47-.6 1.67-1.18c.21-.58.21-1.07.14-1.18s-.22-.16-.47-.28"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'user'">
          <circle cx="12" cy="9" r="3" />
          <circle cx="12" cy="12" r="10" />
          <path
            fill="none"
            stroke="currentColor"
            stroke-linecap="round"
            stroke-width="1.5"
            d="M17.9691 20C17.81 17.1085 16.9247 15 11.9999 15C7.07521 15 6.18991 17.1085 6.03076 20"
          />
        </ng-container>

        <ng-container *ngSwitchCase="'telefono'">
          <path
            d="M6.4 3.5h3.1l1.5 3.9-2 1.3a12.3 12.3 0 0 0 5.3 5.3l1.3-2 3.9 1.5v3.1a1.6 1.6 0 0 1-1.7 1.6C10.4 17.7 6.3 13.6 4.8 5.2A1.6 1.6 0 0 1 6.4 3.5Z"
          />
        </ng-container>

        <!-- Pin de mapa: ubicación -->
        <ng-container *ngSwitchCase="'pin'">
          <path
            d="M12 21.3s6.8-5.9 6.8-10.8a6.8 6.8 0 1 0-13.6 0c0 4.9 6.8 10.8 6.8 10.8Z"
          />
          <circle cx="12" cy="10.3" r="2.6" />
        </ng-container>

        <!-- Chincheta: la referencia del domicilio -->
        <ng-container *ngSwitchCase="'chincheta'">
          <path d="M9 3.5h6l-.6 5.3 3.2 2.9v1.5H6.4v-1.5l3.2-2.9L9 3.5Z" />
          <path d="M12 13.2v7.3" />
        </ng-container>

        <ng-container *ngSwitchCase="'mapa'">
          <path
            d="M9 4.5L3.5 6.8v12.7L9 17.2l6 2.3 5.5-2.3V4.5L15 6.8 9 4.5Z"
          />
          <path d="M9 4.5v12.7" />
          <path d="M15 6.8v12.7" />
        </ng-container>

        <!-- Brújula: cómo llegar -->
        <ng-container *ngSwitchCase="'brujula'">
          <circle cx="12" cy="12" r="8.5" />
          <path d="M15.4 8.6l-1.9 4.9-4.9 1.9 1.9-4.9 4.9-1.9Z" />
        </ng-container>
      </ng-container>
    </svg>
  `,
  styles: [
    `
      :host {
        display: inline-flex;
        align-items: center;
        justify-content: center;

        /* Sin esto el icono se aplasta cuando va dentro de una fila flexible
         junto a un texto largo. Pasa siempre en los botones. */
        flex: 0 0 auto;
      }

      svg {
        display: block;
      }
    `,
  ],
  // Se pinta muchas veces por pantalla y ninguno cambia después de crearse.
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconoComponent {
  @Input({ required: true }) nombre!: NombreIcono;

  /** Lado del icono en píxeles. 18 va bien junto a texto de 15 px. */
  @Input() tamano = 18;

  /** Grosor del trazo. 1.75 a 18-20 px; a 32 px o más conviene bajarlo a 1.5. */
  @Input() grosor = 1.75;

  /**
   * Lo que anuncia un lector de pantalla.
   *
   * Se pone solo cuando el icono es la única pista de lo que hace el control.
   * Si al lado hay un texto que ya lo dice, dejarlo vacío es lo correcto: si
   * no, el lector lee la misma cosa dos veces.
   */
  @Input() etiqueta = '';
}
