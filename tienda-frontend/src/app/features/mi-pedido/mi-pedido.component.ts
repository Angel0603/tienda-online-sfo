import { Component, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { Pedido, EstadoPedido } from '../../core/models/pedido.model';
import { filtrarTelefono, normalizarTelefonoMx } from '../../core/utils/validaciones';
import { PedidosService } from '../../core/services/pedidos.service';
import { NotificacionesService } from '../../core/services/notificaciones.service';

@Component({
  selector: 'app-mi-pedido',
  templateUrl: './mi-pedido.component.html',
  styleUrls: ['./mi-pedido.component.scss']
})
export class MiPedidoComponent implements OnInit {
  numeroPedido: number | null = null;
  ultimosDigitos = '';
  pedido: Pedido | null = null;
  cargando = false;
  error = '';

  estadoLabel: Record<EstadoPedido, string> = {
    pendiente: 'Pendiente de confirmación',
    confirmado: 'Confirmado',
    en_camino: 'En camino',
    entregado: 'Entregado',
    cancelado: 'Cancelado'
  };

  estadoIcono: Record<EstadoPedido, string> = {
    pendiente: '🕐',
    confirmado: '✅',
    en_camino: '🚚',
    entregado: '📦',
    cancelado: '❌'
  };

  pasos = [
    { estado: 'pendiente' as EstadoPedido, icono: '🕐', label: 'Recibido' },
    { estado: 'confirmado' as EstadoPedido, icono: '✅', label: 'Confirmado' },
    { estado: 'en_camino' as EstadoPedido, icono: '🚚', label: 'En camino' },
    { estado: 'entregado' as EstadoPedido, icono: '📦', label: 'Entregado' }
  ];

  ordenEstados: EstadoPedido[] = ['pendiente', 'confirmado', 'en_camino', 'entregado'];

  constructor(
    private pedidosService: PedidosService,
    private notificaciones: NotificacionesService,
    private ruta: ActivatedRoute
  ) { }

  ngOnInit(): void {
    // El enlace que manda el bot trae el código: el cliente toca y ya está,
    // sin escribir su número de pedido ni acordarse de sus cuatro dígitos
    const codigo = this.ruta.snapshot.queryParamMap.get('c');
    if (codigo) this.consultarPorCodigo(codigo);
  }

  /**
   * Abre el pedido con el código del enlace.
   *
   * Es el único camino que después permite cambiar los datos de entrega: el
   * formulario de número y dígitos es de solo lectura, porque cuatro dígitos
   * son diez mil combinaciones y aquí se está autorizando desviar una entrega.
   */
  private consultarPorCodigo(codigo: string): void {
    this.cargando = true;
    this.error = '';

    this.pedidosService.consultarPorCodigo(codigo).subscribe({
      next: (pedido) => {
        this.cargando = false;
        this.pedido = pedido;
        this.numeroPedido = pedido.numeroPedido;
      },
      error: () => {
        this.cargando = false;
        this.error = 'Ese enlace no corresponde a ningún pedido. '
          + 'Puedes buscarlo con tu número de pedido aquí abajo.';
      }
    });
  }

  /** Avisos del vendedor (del más reciente al más antiguo); lista vacía si no hay. */
  get avisos(): NonNullable<Pedido['avisos']> {
    return this.pedido?.avisos ?? [];
  }

  consultar(): void {
    if (!this.numeroPedido) {
      this.error = 'Por favor ingresa un número de pedido.';
      return;
    }

    const digitos = this.ultimosDigitos.trim();
    if (!/^\d{4}$/.test(digitos)) {
      this.error = 'Ingresa los últimos 4 dígitos del WhatsApp con el que hiciste el pedido.';
      return;
    }

    if (this.cargando) return;

    const esOtroPedido = this.pedido?.numeroPedido !== this.numeroPedido;

    // Solo se limpia la vista si se consulta un pedido distinto
    if (esOtroPedido) {
      this.pedido = null;
    }

    this.cargando = true;
    this.error = '';
    this.editando = false;
    this.avisoGuardado = false;

    this.pedidosService.consultarPorNumero(this.numeroPedido, digitos).subscribe({
      next: (nuevo) => {
        this.cargando = false;

        // Si es el mismo pedido y no cambió ni el estado ni los avisos, no se toca la vista
        if (!esOtroPedido && this.pedido && this.pedido.estado === nuevo.estado
          && (this.pedido.avisos?.length ?? 0) === (nuevo.avisos?.length ?? 0)) {
          return;
        }

        this.pedido = nuevo;
      },
      error: (err) => {
        this.cargando = false;
        this.pedido = null;
        this.error = err?.status === 429
          ? 'Demasiados intentos. Espera un minuto e inténtalo de nuevo.'
          : 'No encontramos un pedido con esos datos. Verifica el número de pedido y los últimos 4 dígitos de tu WhatsApp.';
      }
    });
  }

  // ── Cambiar los datos de entrega ─────────────────────────

  editando = false;
  guardando = false;
  errorEdicion = '';

  formEnlace = '';
  formReferencia = '';
  formAlterno = '';

  /**
   * Un vistazo rápido a si el texto puede ser un enlace de mapa.
   *
   * No intenta validarlo de verdad: quien decide es el backend, que lo sigue y
   * saca las coordenadas. Esto solo atrapa el caso de quien escribe su
   * dirección en el campo del enlace, para decírselo sin ir al servidor.
   */
  private pareceEnlaceMapa(texto: string): boolean {
    const t = texto.trim().toLowerCase();

    return /^https?:\/\//.test(t)
        && (t.includes('google.') || t.includes('goo.gl')
         || t.includes('apple.com/maps') || t.includes('waze.com'));
  }

  /** El punto que dio el navegador, si el cliente tocó "usar mi ubicación". */
  formLat: number | null = null;
  formLng: number | null = null;

  ubicando = false;
  avisoUbicacion = '';

  /** True cuando el cliente movió el pin a mano: ya no vale hablar de precisión. */
  puntoAjustado = false;

  /** Metros de error que reportó el navegador en la última lectura. */
  precisionUbicacion: number | null = null;

  /**
   * Arriba de esto la lectura no sirve para dejar un paquete en una puerta.
   * Una casa de pueblo mide menos que eso de frente.
   */
  readonly PRECISION_ACEPTABLE = 50;

  /**
   * Solo mientras el pedido no haya salido.
   *
   * Con el pedido en camino el repartidor ya va con la dirección vieja, y
   * cambiarla por debajo es peor que no dejar cambiarla: llegaría a una casa
   * y el sistema diría otra.
   */
  get puedeEditar(): boolean {
    if (!this.pedido?.codigoConsulta) return false;
    if (this.pedido.entregaEditada) return false;

    return this.pedido.estado === 'pendiente' || this.pedido.estado === 'confirmado';
  }

  /**
   * Entró escribiendo su número en vez de por el enlace.
   *
   * Puede ver su pedido, pero no cambiarlo. Se le dice dónde está el enlace en
   * lugar de esconder el botón sin explicación.
   */
  get sinEnlace(): boolean {
    return !!this.pedido && !this.pedido.codigoConsulta && !this.yaCambio;
  }

  /** Ya lo usó: se le dice, en vez de esconder el botón sin explicación. */
  get yaCambio(): boolean {
    return !!this.pedido?.entregaEditada;
  }

  /** En un pedido de recoger, la dirección es la del local y no se toca. */
  get esDomicilio(): boolean {
    return this.pedido?.tipoEntrega !== 'RecogerEnTienda';
  }

  abrirEdicion(): void {
    if (!this.pedido) return;

    this.editando = true;
    this.errorEdicion = '';

    // El enlace empieza vacío: no se puede reconstruir el que dio antes, y
    // dejar ahí la dirección escrita invitaría a editarla a mano, que es justo
    // lo que no queremos como destino de una entrega
    this.formEnlace = '';
    this.formReferencia = this.pedido.referencia ?? '';

    // El alterno no se muestra en la consulta —es un dato que alguien que
    // adivinara los cuatro dígitos no debería leer—, así que el campo empieza
    // vacío y solo se manda si el cliente escribe uno
    this.formAlterno = '';

    this.formLat = null;
    this.formLng = null;
    this.avisoUbicacion = '';
    this.precisionUbicacion = null;
    this.puntoAjustado = false;
  }

  /**
   * Filtra el campo del teléfono mientras se escribe.
   *
   * Se escribe sobre el input y no solo sobre el modelo: con `[(ngModel)]` el
   * valor queda limpio en la variable pero la letra sigue viéndose en pantalla.
   * La posición del cursor se conserva, o escribir en medio salta al final.
   */
  alEscribirAlterno(evento: Event): void {
    const input = evento.target as HTMLInputElement;
    const limpio = filtrarTelefono(input.value);

    if (limpio !== input.value) {
      const posicion = Math.max(0, (input.selectionStart ?? limpio.length)
                                   - (input.value.length - limpio.length));
      input.value = limpio;
      input.setSelectionRange(posicion, posicion);
    }

    this.formAlterno = limpio;
  }

  /**
   * Pide el punto al navegador, y se queda con la mejor lectura.
   *
   * No se toma la primera: el GPS arranca con la posición de la red —que en
   * una casa puede caer a cien metros— y se va corrigiendo en los primeros
   * segundos. Se escucha unos segundos, se guarda la lectura más precisa y se
   * corta en cuanto llega una lo bastante buena.
   *
   * En una computadora de escritorio no hay GPS y no hay nada que esperar: el
   * navegador ubica por wifi y el error es de cientos de metros. Por eso lo
   * que importa no es solo el punto, sino decirle al cliente con cuánta
   * precisión se obtuvo, y que lo vea en el mapa antes de guardar.
   */
  usarMiUbicacion(): void {
    if (this.ubicando) return;

    if (!navigator.geolocation) {
      this.avisoUbicacion = 'Tu navegador no puede compartir la ubicación. '
        + 'Escribe tu dirección o pega tu enlace de Google Maps.';
      return;
    }

    this.ubicando = true;
    this.avisoUbicacion = 'Buscando tu ubicación...';
    this.precisionUbicacion = null;
    this.puntoAjustado = false;

    let mejor: GeolocationPosition | null = null;
    let reloj: ReturnType<typeof setTimeout> | null = null;

    const terminar = (vigilancia: number) => {
      if (!this.ubicando) return;

      navigator.geolocation.clearWatch(vigilancia);
      if (reloj) clearTimeout(reloj);
      this.ubicando = false;

      if (!mejor) {
        this.avisoUbicacion = 'No pudimos obtener tu ubicación. Revisa el permiso '
          + 'del navegador, o pega tu enlace de Google Maps.';
        return;
      }

      this.formLat = mejor.coords.latitude;
      this.formLng = mejor.coords.longitude;
      this.precisionUbicacion = Math.round(mejor.coords.accuracy);

      this.avisoUbicacion = this.precisionUbicacion <= this.PRECISION_ACEPTABLE
        ? `📍 Ubicación lista (precisión de ${this.precisionUbicacion} m). `
          + 'Revísala en el mapa y muévela si hace falta.'
        : `⚠️ Tu dispositivo ubicó el punto con un error de hasta `
          + `${this.precisionUbicacion} m, así que puede caer en otra casa. `
          + 'Arrastra el pin del mapa hasta tu puerta antes de guardar.';
    };

    const vigilancia = navigator.geolocation.watchPosition(
      (posicion) => {
        if (!mejor || posicion.coords.accuracy < mejor.coords.accuracy) {
          mejor = posicion;
        }

        // Ya es suficientemente buena: no tiene caso seguir esperando
        if (posicion.coords.accuracy <= 20) terminar(vigilancia);
      },
      () => {
        // Un error no cancela: puede llegar una lectura buena después. Si no
        // llega ninguna, el reloj cierra con el aviso de que no se pudo.
      },
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 }
    );

    // Lo que se le puede pedir a alguien que está esperando con el dedo en la
    // pantalla. El GPS mejora mucho en estos segundos; después, poco.
    reloj = setTimeout(() => terminar(vigilancia), 8000);
  }

  /**
   * El punto que se le muestra al mapa: el que el cliente acaba de elegir, y
   * si todavía no eligió ninguno, el que ya traía su pedido. Así el mapa abre
   * donde le entregan hoy y el cambio es mover el pin, no empezar de cero.
   */
  get mapaLat(): number | null {
    return this.formLat ?? this.pedido?.latitud ?? null;
  }

  get mapaLng(): number | null {
    return this.formLng ?? this.pedido?.longitud ?? null;
  }

  /** El cliente arrastró el pin o tocó el mapa. */
  alMoverPin(punto: { lat: number; lng: number }): void {
    this.formLat = punto.lat;
    this.formLng = punto.lng;
    this.puntoAjustado = true;
    this.precisionUbicacion = null;
    this.avisoUbicacion = '📍 Punto ajustado a mano. Se guardará al tocar Guardar.';
  }

  cerrarEdicion(): void {
    if (this.guardando) return;
    this.editando = false;
    this.errorEdicion = '';
  }

  async guardarEntrega(): Promise<void> {
    if (!this.pedido || this.guardando) return;

    const cambios: Record<string, string | number> = {};

    if (this.esDomicilio) {
      cambios['referencia'] = this.formReferencia.trim();

      // El punto del navegador gana: si el cliente lo acaba de tomar, es más
      // fresco que un enlace que quizá pegó antes de cambiar de idea
      if (this.formLat != null && this.formLng != null) {
        cambios['latitud'] = this.formLat;
        cambios['longitud'] = this.formLng;
      } else if (this.formEnlace.trim()) {
        if (!this.pareceEnlaceMapa(this.formEnlace)) {
          this.errorEdicion = 'Eso no parece un enlace de mapa. Pega el que te da '
            + 'Google Maps al tocar Compartir.';
          return;
        }

        cambios['enlaceMapa'] = this.formEnlace.trim();
      }
    }

    // Vacío significa "no lo toques". Para quitarlo está su propio botón.
    const alterno = this.formAlterno.trim();
    if (alterno) {
      // Se avisa aquí y no al volver del servidor: el cliente todavía tiene el
      // número en pantalla y lo corrige sin volver a escribirlo entero
      if (!normalizarTelefonoMx(alterno)) {
        this.errorEdicion = 'Ese número no parece válido. Escríbelo con 10 dígitos '
          + '(ej: 771 341 1218).';
        return;
      }

      cambios['numeroAlterno'] = alterno;
    }

    if (!await this.confirmarUnicoCambio()) return;

    this.enviar(cambios);
  }

  async quitarAlterno(): Promise<void> {
    if (!await this.confirmarUnicoCambio()) return;

    this.enviar({ numeroAlterno: '' });
  }

  /**
   * Avisa de que es la única oportunidad antes de gastarla.
   *
   * Va aquí y no solo como texto en la pantalla: el aviso escrito se lee una
   * vez y se olvida, y este cambio no se puede deshacer desde la misma
   * pantalla que lo hizo.
   */
  private confirmarUnicoCambio(): Promise<boolean> {
    return this.notificaciones.confirmarAccion(
      '¿Guardar los cambios?',
      'Solo puedes cambiar tus datos de entrega una vez. '
      + 'Después, cualquier corrección hay que hablarla con el vendedor por WhatsApp.'
    );
  }

  private enviar(cambios: Record<string, string | number>): void {
    if (!this.pedido || this.guardando) return;

    this.guardando = true;
    this.errorEdicion = '';

    this.pedidosService
      .cambiarEntrega(this.pedido.codigoConsulta ?? '', cambios)
      .subscribe({
        next: (actualizado) => {
          this.guardando = false;
          this.editando = false;
          this.pedido = actualizado;
          this.avisoGuardado = true;
        },
        error: (err) => {
          this.guardando = false;
          this.errorEdicion = err?.status === 429
            ? 'Demasiados intentos. Espera un minuto e inténtalo de nuevo.'
            : err?.error?.message ?? 'No se pudo guardar el cambio. Intenta de nuevo.';
        }
      });
  }

  /** Se muestra una vez, hasta que el cliente consulte otra cosa. */
  avisoGuardado = false;

  // ── Fecha y mapa ─────────────────────────────────────────

  /**
   * '2026-11-29' → '29-11-2026'.
   *
   * Se parte el texto en lugar de usar el pipe `date`: Angular interpreta una
   * fecha sin hora como UTC, y con UTC-6 eso muestra el día anterior. Un
   * cliente que lee "28" y pasa el 28 encuentra la tienda sin su pedido.
   */
  get fechaRecogida(): string {
    const iso = this.pedido?.fechaRecogida ?? '';
    const partes = iso.split('-');

    return partes.length === 3 ? `${partes[2]}-${partes[1]}-${partes[0]}` : iso;
  }

  /** "lat,lng" del pedido, o null si el cliente escribió su dirección. */
  private get punto(): string | null {
    const lat = this.pedido?.latitud;
    const lng = this.pedido?.longitud;

    return lat != null && lng != null ? `${lat},${lng}` : null;
  }

  get tienePunto(): boolean {
    return !!this.punto;
  }

  /**
   * Los dos enlaces de mapa. Con punto caen exacto; sin él se busca la
   * dirección escrita, que puede equivocarse — por eso el botón cambia de
   * nombre y no promete más de lo que puede.
   */
  get mapaUrl(): string | null {
    const destino = this.punto
      ?? (this.pedido?.direccionEntrega
          ? encodeURIComponent(this.pedido.direccionEntrega)
          : null);

    return destino ? `https://www.google.com/maps/search/?api=1&query=${destino}` : null;
  }

  get comoLlegarUrl(): string | null {
    const destino = this.punto
      ?? (this.pedido?.direccionEntrega
          ? encodeURIComponent(this.pedido.direccionEntrega)
          : null);

    return destino ? `https://www.google.com/maps/dir/?api=1&destination=${destino}` : null;
  }

  esPasoActivo(estado: EstadoPedido): boolean {
    return this.pedido?.estado === estado;
  }

  esPasoCompletado(estado: EstadoPedido): boolean {
    if (!this.pedido) return false;
    const indexActual = this.ordenEstados.indexOf(this.pedido.estado);
    const indexPaso = this.ordenEstados.indexOf(estado);
    return indexPaso < indexActual;
  }
}