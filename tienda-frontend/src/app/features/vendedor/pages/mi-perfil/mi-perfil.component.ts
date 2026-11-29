import { Component, OnDestroy, OnInit } from '@angular/core';
import { Subscription } from 'rxjs';
import { PerfilService } from '../../../../core/services/perfil.service';
import { CloudinaryService } from '../../../../core/services/cloudinary.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { UbicacionService } from '../../../../core/services/ubicacion.service';
import { PedidosService } from '../../../../core/services/pedidos.service';
import { ClienteBloqueado } from '../../../../core/models/pedido.model';
import { Miga } from '../../../../shared/components/migas/migas.component';
import { filtrarTelefono, normalizarTelefonoMx } from '../../../../core/utils/validaciones';
import {
  GuardarPerfil,
  HorarioDia,
  Local,
  NOMBRES_DIA_CORTO,
  ORDEN_SEMANA,
  Perfil,
  horariosVacios,
  localVacio
} from '../../../../core/models/perfil.model';

type Seccion = 'negocio' | 'locales' | 'entregas' | 'pagos' | 'bloqueados';

@Component({
  selector: 'app-mi-perfil',
  templateUrl: './mi-perfil.component.html',
  styleUrls: ['./mi-perfil.component.scss']
})
export class MiPerfilComponent implements OnInit, OnDestroy {
  perfil: Perfil | null = null;
  cargando = true;
  guardando = false;

  seccion: Seccion = 'negocio';

  /** Lo editable del negocio. Los locales van por su propio endpoint. */
  form: GuardarPerfil = {
    descripcion: '',
    anioInicio: null,
    logoUrl: '',
    numeroAviso: '',
    haceEntregas: false,
    zonaEntrega: '',
    radioEntregaKm: null,
    costoEntrega: '',
    pedidoMinimo: null,
    horariosEntrega: horariosVacios(),
    aceptaEfectivo: true,
    aceptaTransferencia: false,
    aceptaTarjeta: false
  };

  // ── Local en edición ──────────────────────────
  local: Local | null = null;
  localEditandoId: string | null = null;
  guardandoLocal = false;

  /** Mientras se espera al GPS. */
  ubicando = false;
  avisoUbicacion = '';
  precisionUbicacion: number | null = null;

  /**
   * True cuando el vendedor pidió pegar un enlace aunque el local ya tenga
   * punto. Sin esto, cambiar la ubicación de un local obligaba primero a
   * borrarla, y quedaba un momento en que el local no tenía ninguna.
   */
  pegandoEnlace = false;
  subiendoFoto = false;
  subiendoLogo = false;

  // ── Números bloqueados ────────────────────────
  bloqueados: ClienteBloqueado[] = [];
  cargandoBloqueados = false;
  desbloqueando = '';

  /** True cuando ya se preguntó alguna vez, aunque la lista haya salido vacía. */
  private bloqueadosPedidos = false;

  readonly anioActual = new Date().getFullYear();
  readonly diasCortos = NOMBRES_DIA_CORTO;
  readonly ordenSemana = ORDEN_SEMANA;

  private subs: Subscription[] = [];

  /**
   * Tokens de las imágenes que se subieron en esta pantalla y todavía no se han
   * guardado en la base de datos.
   *
   * Cloudinary recibe el archivo en cuanto se elige, antes del botón Guardar.
   * Si el vendedor la quita, la reemplaza, cancela o se va de la pantalla, esa
   * imagen no la referencia nada y hay que borrarla desde aquí: el token solo
   * sirve unos minutos, y pasado ese rato el backend tampoco puede, porque
   * nunca supo que existía.
   *
   * Al guardar se limpian: desde ese momento la imagen sí está referenciada y
   * su borrado le toca al backend.
   */
  private tokenLogo = '';
  private tokenFotoLocal = '';

  constructor(
    private perfilService: PerfilService,
    private cloudinary: CloudinaryService,
    private notificaciones: NotificacionesService,
    private ubicacion: UbicacionService,
    private pedidosService: PedidosService
  ) { }

  ngOnInit(): void {
    this.cargar();
  }

  ngOnDestroy(): void {
    // Lo que se subió y no se guardó se va con la pantalla
    this.descartarSubida('logo');
    this.descartarSubida('foto');
    this.subs.forEach(s => s.unsubscribe());
  }

  /**
   * Borra en Cloudinary una imagen subida y no guardada.
   *
   * Mejor esfuerzo: si el token ya venció se ignora el error, porque no hay
   * nada más que se pueda hacer y no es algo que al vendedor le importe.
   */
  private descartarSubida(cual: 'logo' | 'foto'): void {
    const token = cual === 'logo' ? this.tokenLogo : this.tokenFotoLocal;
    if (!token) return;

    if (cual === 'logo') this.tokenLogo = '';
    else this.tokenFotoLocal = '';

    this.cloudinary.borrarPorToken(token).subscribe({ error: () => { } });
  }

  readonly migas: Miga[] = [
    { texto: 'Panel', enlace: '/vendedor' },
    { texto: 'Mi perfil' }
  ];

  // ── Carga y guardado ──────────────────────────

  /**
   * Trae el perfil del servidor.
   *
   * Con rellenarForm en false solo actualiza la lista de locales y los
   * pendientes, y DEJA EN PAZ el formulario. Es lo que se usa después de
   * guardar un local: de otro modo, lo que el vendedor llevaba escrito en
   * "Mi negocio" y no había guardado se perdería, y tendría que escribirlo
   * otra vez.
   */
  private cargar(rellenarForm = true): void {
    if (rellenarForm) this.cargando = true;

    this.subs.push(
      this.perfilService.obtener().subscribe({
        next: (p) => {
          this.perfil = p;
          if (rellenarForm) this.rellenarForm(p);
          this.cargando = false;
        },
        error: () => {
          this.cargando = false;
          if (rellenarForm) {
            this.notificaciones.error('No se pudo cargar tu perfil. Recarga la página.');
          }
        }
      })
    );
  }

  private rellenarForm(p: Perfil): void {
    this.form = {
      descripcion: p.descripcion || '',
      anioInicio: p.anioInicio,
      logoUrl: p.logoUrl || '',
      numeroAviso: p.numeroAviso || '',
      haceEntregas: p.haceEntregas,
      zonaEntrega: p.zonaEntrega || '',
      radioEntregaKm: p.radioEntregaKm,
      costoEntrega: p.costoEntrega || '',
      pedidoMinimo: p.pedidoMinimo,
      horariosEntrega: p.horariosEntrega?.length
        ? p.horariosEntrega
        : horariosVacios(),
      aceptaEfectivo: p.aceptaEfectivo,
      aceptaTransferencia: p.aceptaTransferencia,
      aceptaTarjeta: p.aceptaTarjeta
    };
  }

  guardar(): void {
    if (this.guardando) return;

    const problema = this.revisar();
    if (problema) {
      this.notificaciones.advertencia(problema);
      return;
    }

    this.guardando = true;
    this.subs.push(
      this.perfilService.guardar(this.form).subscribe({
        next: (p) => {
          this.perfil = p;
          this.guardando = false;
          // Ya está en la base de datos: su borrado le toca al backend, y este
          // token ya no debe borrar nada
          this.tokenLogo = '';
          this.notificaciones.exito('Tu perfil se guardó. El chatbot ya responde con estos datos.');
        },
        error: () => {
          this.guardando = false;
          this.notificaciones.error('No se pudo guardar tu perfil. Intenta de nuevo.');
        }
      })
    );
  }

  /** Lo que no se puede guardar, en palabras. Null si todo bien. */
  private revisar(): string | null {
    if (this.form.anioInicio != null) {
      const a = Number(this.form.anioInicio);
      if (!Number.isInteger(a) || a < 1900 || a > this.anioActual) {
        return `Revisa el año en que abriste: debe estar entre 1900 y ${this.anioActual}.`;
      }
    }

    const aviso = (this.form.numeroAviso || '').trim();
    if (aviso && !normalizarTelefonoMx(aviso)) {
      return 'El número para avisos no parece válido. Escríbelo con 10 dígitos, '
           + 'o déjalo vacío si atiendes desde el mismo WhatsApp del negocio.';
    }

    if (this.form.pedidoMinimo != null && Number(this.form.pedidoMinimo) < 0) {
      return 'El pedido mínimo no puede ser negativo.';
    }

    const radio = this.form.radioEntregaKm;
    if (radio != null && (!Number.isInteger(Number(radio)) || Number(radio) < 1 || Number(radio) > 500)) {
      return 'El radio de entrega debe ser un número entero de kilómetros, entre 1 y 500. '
           + 'Déjalo vacío si no quieres poner un límite.';
    }

    if (this.form.haceEntregas && !this.hayDiaDeReparto) {
      return 'Marcaste que haces entregas, pero no activaste ningún día de reparto.';
    }

    if (!this.form.aceptaEfectivo && !this.form.aceptaTransferencia && !this.form.aceptaTarjeta) {
      return 'Elige al menos una forma de pago.';
    }

    return null;
  }

  /**
   * True si el formulario tiene algo que el servidor todavía no sabe.
   *
   * Sirve para avisarle al vendedor antes de que recargue o se vaya: los datos
   * sobreviven al cambiar de pestaña, pero no a un F5.
   */
  get hayCambiosSinGuardar(): boolean {
    const p = this.perfil;
    if (!p) return false;

    const f = this.form;

    const igualHorarios =
      JSON.stringify(f.horariosEntrega || []) ===
      JSON.stringify(p.horariosEntrega?.length ? p.horariosEntrega : horariosVacios());

    return (f.descripcion || '') !== (p.descripcion || '')
      || (f.anioInicio ?? null) !== (p.anioInicio ?? null)
      || (f.logoUrl || '') !== (p.logoUrl || '')
      || (f.numeroAviso || '') !== (p.numeroAviso || '')
      || f.haceEntregas !== p.haceEntregas
      || (f.zonaEntrega || '') !== (p.zonaEntrega || '')
      || (f.radioEntregaKm ?? null) !== (p.radioEntregaKm ?? null)
      || (f.costoEntrega || '') !== (p.costoEntrega || '')
      || (f.pedidoMinimo ?? null) !== (p.pedidoMinimo ?? null)
      || f.aceptaEfectivo !== p.aceptaEfectivo
      || f.aceptaTransferencia !== p.aceptaTransferencia
      || f.aceptaTarjeta !== p.aceptaTarjeta
      || !igualHorarios;
  }

  /**
   * Lo que el bot le ofrecerá al cliente al cerrar el pedido.
   *
   * Se arma aquí con los mismos datos que usa el backend, para que el vendedor
   * vea el resultado sin tener que ir a otra pantalla ni guardar primero. Antes
   * esta lista se capturaba a mano en un módulo aparte, y era escribir dos veces
   * los mismos locales.
   */
  get opcionesDeEntrega(): string[] {
    const opciones: string[] = [];

    if (this.form.haceEntregas) opciones.push('Entrega a domicilio');

    for (const l of this.perfil?.locales || []) {
      if (!l.activo) continue;

      const nombre = (l.nombre || '').trim();
      if (!nombre) continue;

      const yaSeExplica = /^(local|sucursal|tienda)/i.test(nombre);
      opciones.push(yaSeExplica ? nombre : `Local ${nombre}`);
    }

    return opciones;
  }

  get hayDiaDeReparto(): boolean {
    return (this.form.horariosEntrega || []).some(d => d.abierto);
  }

  /**
   * Filtra el teléfono mientras se escribe, igual que en el alta de vendedores.
   *
   * Se escribe sobre el input y no solo sobre el modelo: con `[(ngModel)]` la
   * letra se queda viéndose aunque la variable esté limpia.
   */
  alEscribirAviso(evento: Event): void {
    const input = evento.target as HTMLInputElement;
    const limpio = filtrarTelefono(input.value);

    if (limpio !== input.value) {
      const posicion = Math.max(0, (input.selectionStart ?? limpio.length)
                                   - (input.value.length - limpio.length));
      input.value = limpio;
      input.setSelectionRange(posicion, posicion);
    }

    this.form.numeroAviso = limpio;
  }

  /**
   * True si el número de avisos es el mismo del negocio.
   *
   * No es un error que impida guardar, pero sí hay que decirlo: el sistema lo
   * trata como "sin número de avisos", porque el bot vive en ese número y
   * mandarle un mensaje sería escribirse a sí mismo.
   */
  get avisoEsElDelNegocio(): boolean {
    const aviso = normalizarTelefonoMx(this.form.numeroAviso);
    const negocio = normalizarTelefonoMx(this.perfil?.whatsappNumero);

    return !!aviso && aviso === negocio;
  }

  horariosEntregaCambiaron(dias: HorarioDia[]): void {
    this.form.horariosEntrega = dias;
  }

  /**
   * Al apagar las entregas no se borran los días de reparto: si el vendedor se
   * arrepiente, los recupera tal como los dejó.
   */
  alternarEntregas(): void {
    this.form.haceEntregas = !this.form.haceEntregas;

    if (this.form.haceEntregas && !this.hayDiaDeReparto) {
      // Lo más común es repartir los mismos días que se abre: se proponen
      // lunes a sábado para que no tenga que prender seis interruptores
      this.form.horariosEntrega = this.form.horariosEntrega.map(d => ({
        ...d,
        abierto: d.dia !== 0,
        abre: d.dia !== 0 ? (d.abre || '10:00') : d.abre,
        cierra: d.dia !== 0 ? (d.cierra || '19:00') : d.cierra
      }));
    }
  }

  // ── Logo ──────────────────────────────────────

  subirLogo(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!input.files || input.files.length === 0) return;

    const archivo = input.files[0];
    input.value = ''; // permite volver a elegir la misma foto

    // Si ya había una subida sin guardar, esa queda huérfana al reemplazarla
    this.descartarSubida('logo');

    this.subiendoLogo = true;
    this.subs.push(
      // La URL se guarda sin recortar; el recorte lo pone el pipe al mostrarla
      this.cloudinary.subirImagen(archivo).subscribe({
        next: (res) => {
          this.form.logoUrl = res.url;
          this.tokenLogo = res.deleteToken;
          this.subiendoLogo = false;
        },
        error: () => {
          this.subiendoLogo = false;
          this.notificaciones.error('No se pudo subir la imagen. Vuelve a seleccionarla.');
        }
      })
    );
  }

  quitarLogo(): void {
    this.descartarSubida('logo');
    this.form.logoUrl = '';
  }

  // ── Locales ───────────────────────────────────

  nuevoLocal(): void {
    this.localEditandoId = null;
    this.local = localVacio(this.perfil?.locales?.length || 0);
    this.limpiarAvisoUbicacion();
  }

  editarLocal(l: Local): void {
    this.localEditandoId = l.id || null;
    // Copia, para que cancelar no deje cambios a medias en la lista
    this.local = {
      ...l,
      horarios: (l.horarios || horariosVacios()).map(h => ({ ...h })),
      mapaUrl: ''
    };
    this.limpiarAvisoUbicacion();
  }

  cerrarLocal(): void {
    // Cancelar no deja basura: la foto que se subió en este formulario y no se
    // guardó, se borra
    this.descartarSubida('foto');
    this.local = null;
    this.localEditandoId = null;
    this.limpiarAvisoUbicacion();
  }

  horariosLocalCambiaron(dias: HorarioDia[]): void {
    if (this.local) this.local.horarios = dias;
  }

  subirFotoLocal(event: Event): void {
    const input = event.target as HTMLInputElement;
    if (!input.files || input.files.length === 0 || !this.local) return;

    const archivo = input.files[0];
    input.value = '';

    this.descartarSubida('foto');

    this.subiendoFoto = true;
    this.subs.push(
      this.cloudinary.subirImagen(archivo).subscribe({
        next: (res) => {
          if (this.local) this.local.fotoUrl = res.url;
          this.tokenFotoLocal = res.deleteToken;
          this.subiendoFoto = false;
        },
        error: () => {
          this.subiendoFoto = false;
          this.notificaciones.error('No se pudo subir la foto. Vuelve a seleccionarla.');
        }
      })
    );
  }

  get ubicacionDelLocal(): string {
    if (!this.local) return '';
    const { latitud, longitud } = this.local;
    if (latitud == null || longitud == null) return '';
    return `${latitud.toFixed(5)}, ${longitud.toFixed(5)}`;
  }

  get hayPuntoDelLocal(): boolean {
    return this.local?.latitud != null && this.local?.longitud != null;
  }

  /** True cuando hay que mostrar los pasos y el campo del enlace. */
  get pidiendoEnlace(): boolean {
    return !this.hayPuntoDelLocal || this.pegandoEnlace;
  }

  get precisionMala(): boolean {
    return this.precisionUbicacion !== null
        && this.precisionUbicacion > this.ubicacion.PRECISION_ACEPTABLE;
  }

  private limpiarAvisoUbicacion(): void {
    this.ubicando = false;
    this.avisoUbicacion = '';
    this.precisionUbicacion = null;
    this.pegandoEnlace = false;
  }

  /**
   * Toma el punto del dispositivo.
   *
   * Es el camino corto y el más común: el vendedor captura su local estando
   * en el local. Pegar un enlace de Maps sigue ahí para cuando lo llena desde
   * su casa.
   */
  async usarMiUbicacion(): Promise<void> {
    if (!this.local || this.ubicando) return;

    this.ubicando = true;
    this.avisoUbicacion = 'Buscando tu ubicación...';
    this.precisionUbicacion = null;

    try {
      const lectura = await this.ubicacion.mejorLectura();

      this.local.latitud = lectura.lat;
      this.local.longitud = lectura.lng;
      // El punto manda sobre el enlace: si quedaba uno escrito, ya no aplica
      this.local.mapaUrl = '';
      this.pegandoEnlace = false;

      this.precisionUbicacion = lectura.precision;
      this.avisoUbicacion = this.ubicacion.avisoDe(lectura.precision, 'en otro predio');
    } catch (mensaje) {
      this.avisoUbicacion = String(mensaje);
    } finally {
      this.ubicando = false;
    }
  }

  /** El vendedor arrastró el pin o tocó el mapa. */
  alMoverPin(punto: { lat: number; lng: number }): void {
    if (!this.local) return;

    this.local.latitud = punto.lat;
    this.local.longitud = punto.lng;
    this.local.mapaUrl = '';

    this.pegandoEnlace = false;
    this.precisionUbicacion = null;
    this.avisoUbicacion = '📍 Punto ajustado a mano.';
  }

  /** Abre el campo del enlace sin perder el punto que ya tenía. */
  pegarOtroEnlace(): void {
    this.pegandoEnlace = true;
    this.avisoUbicacion = '';
    this.precisionUbicacion = null;
  }

  quitarUbicacion(): void {
    if (!this.local) return;
    this.local.latitud = null;
    this.local.longitud = null;
    this.local.mapaUrl = '';
    this.limpiarAvisoUbicacion();
  }

  guardarLocal(): void {
    if (!this.local || this.guardandoLocal) return;

    if (!this.local.nombre.trim()) {
      this.notificaciones.advertencia('Ponle un nombre al local, por ejemplo "Sucursal Centro".');
      return;
    }

    // Si pegó un enlace nuevo, manda el enlace y deja que el backend saque las
    // coordenadas; es el único lugar donde se interpretan, así que siempre se
    // interpretan igual.
    const aMandar: Local = { ...this.local };
    if (aMandar.mapaUrl && aMandar.mapaUrl.trim()) {
      aMandar.latitud = null;
      aMandar.longitud = null;
    } else {
      aMandar.mapaUrl = null;
    }

    this.guardandoLocal = true;

    const peticion = this.localEditandoId
      ? this.perfilService.actualizarLocal(this.localEditandoId, aMandar)
      : this.perfilService.crearLocal(aMandar);

    this.subs.push(
      peticion.subscribe({
        next: () => {
          this.guardandoLocal = false;
          // Antes de cerrar: ya quedó guardada, así que cerrarLocal() no debe
          // tratarla como una subida que sobró
          this.tokenFotoLocal = '';
          this.cerrarLocal();
          this.notificaciones.exito('Local guardado.');
          // Sin rellenar el formulario: lo que el vendedor lleve escrito en las
          // otras pestañas y no haya guardado se queda como está
          this.cargar(false);
        },
        error: (e) => {
          this.guardandoLocal = false;
          // El backend explica en palabras lo del enlace de Maps, y ese texto
          // es más útil que un "error al guardar"
          const detalle = e?.error?.error;
          this.notificaciones.error(detalle || 'No se pudo guardar el local.');
        }
      })
    );
  }

  async eliminarLocal(l: Local): Promise<void> {
    if (!l.id) return;

    const confirmado = await this.notificaciones.confirmarEliminar(l.nombre);
    if (!confirmado) return;

    this.subs.push(
      this.perfilService.eliminarLocal(l.id).subscribe({
        next: () => {
          this.notificaciones.exito('Local eliminado.');
          this.cargar(false);
        },
        error: () => this.notificaciones.error('No se pudo eliminar el local.')
      })
    );
  }

  // ── Números bloqueados ────────────────────────

  /**
   * Abre una pestaña, y la de bloqueados trae su lista la primera vez.
   *
   * Se pide al entrar y no al cargar el perfil porque es la pestaña que casi
   * nadie abre: la mayoría de los vendedores no va a bloquear a nadie nunca, y
   * no tiene por qué pagar esa consulta cada vez que entra a su perfil.
   */
  verSeccion(seccion: Seccion): void {
    this.seccion = seccion;

    if (seccion === 'bloqueados' && !this.bloqueadosPedidos) {
      this.cargarBloqueados();
    }
  }

  cargarBloqueados(): void {
    this.cargandoBloqueados = true;
    this.bloqueadosPedidos = true;

    this.subs.push(
      this.pedidosService.bloqueados().subscribe({
        next: (lista) => {
          this.bloqueados = lista;
          this.cargandoBloqueados = false;
        },
        error: () => {
          this.cargandoBloqueados = false;
          this.notificaciones.error('No se pudo cargar la lista de números bloqueados.');
        }
      })
    );
  }

  /**
   * Vuelve a atender a ese número.
   *
   * Desbloquear no pide confirmación, al revés que bloquear: deshacer algo que
   * le quitaba servicio a alguien no necesita que se lo piensen dos veces, y
   * si fue un descuido se vuelve a bloquear.
   */
  desbloquear(b: ClienteBloqueado): void {
    if (this.desbloqueando) return;

    this.desbloqueando = b.telefono;

    this.subs.push(
      this.pedidosService.desbloquear(b.telefono).subscribe({
        next: () => {
          this.desbloqueando = '';
          this.bloqueados = this.bloqueados.filter(x => x.telefono !== b.telefono);
          this.notificaciones.exito(
            `${b.nombre || 'Ese número'} vuelve a poder hacer pedidos.`);
        },
        error: () => {
          this.desbloqueando = '';
          this.notificaciones.error('No se pudo desbloquear ese número.');
        }
      })
    );
  }

  /** Resumen de una semana en un renglón, para la tarjeta del local. */
  resumenHorario(horarios: HorarioDia[] | undefined): string {
    const abiertos = (horarios || []).filter(h => h.abierto);
    if (abiertos.length === 0) return 'Sin horario';

    if (abiertos.length === 7) return 'Todos los días';

    const nombres = this.ordenSemana
      .filter(n => abiertos.some(a => a.dia === n))
      .map(n => this.diasCortos[n]);

    return nombres.join(', ');
  }

  /**
   * La página pública va en /tienda/{slug} y no en /vendedor/{slug} porque
   * /vendedor ya es el panel: un slug ahí chocaría con /vendedor/perfil.
   */
  get urlPublica(): string {
    if (!this.perfil?.slug) return '';
    return `${location.origin}/tienda/${this.perfil.slug}`;
  }

  copiarUrl(): void {
    const url = this.urlPublica;
    if (!url) return;

    navigator.clipboard?.writeText(url).then(
      () => this.notificaciones.exito('Enlace copiado.'),
      () => this.notificaciones.advertencia('Copia el enlace manualmente.')
    );
  }
}
