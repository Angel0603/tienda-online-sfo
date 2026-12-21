import { Component, OnInit, OnDestroy } from '@angular/core';
import { Subscription, timer } from 'rxjs';
import {
  AdminVendedoresService, VendedorAdmin, EstadoWhatsapp
} from '../../../../core/services/admin-vendedores.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';
import { AuthService } from '../../../../core/services/auth.service';
import {
  normalizarTelefonoMx, formatoTelefono, esCorreo, normalizarInstancia,
  instanciaValida, problemaPassword, fuerzaPassword, generarPassword,
  requisitosPassword, sugerirCorreo, RequisitoPassword,
  filtrarTelefono, filtrarCorreo, filtrarInstancia
} from '../../../../core/utils/validaciones';

/** Campos que se validan. Sirve para marcar cuáles ya tocó el usuario. */
type Campo = 'nombre' | 'whatsappNumero' | 'numeroAviso' | 'email'
           | 'password' | 'evolutionInstance';

@Component({
  selector: 'app-gestion-vendedores',
  templateUrl: './gestion-vendedores.component.html',
  styleUrls: ['./gestion-vendedores.component.scss']
})
export class GestionVendedoresComponent implements OnInit, OnDestroy {
  vendedores: VendedorAdmin[] = [];
  cargando = true;
  guardando = false;

  mostrarFormulario = false;
  editando = false;
  editandoId = '';

  form = {
    nombre: '',
    email: '',
    password: '',
    whatsappNumero: '',
    numeroAviso: '',
    evolutionInstance: '',
    esAdmin: false
  };

  /**
   * Un campo solo muestra su error después de que el usuario lo tocó, o al
   * intentar guardar. Marcar en rojo algo que todavía no se ha escrito es ruido.
   */
  tocado: Record<Campo, boolean> = {
    nombre: false, whatsappNumero: false, numeroAviso: false,
    email: false, password: false, evolutionInstance: false
  };

  /** El usuario editó la instancia a mano: deja de generarse desde el nombre. */
  private instanciaManual = false;

  verPassword = false;

  // ── QR ────────────────────────────────────────
  qrVisible = false;
  qrImagen: string | null = null;
  qrVendedor: VendedorAdmin | null = null;
  qrEstado: EstadoWhatsapp = 'desconocido';
  qrCargando = false;

  private miId = '';
  private subs: Subscription[] = [];
  private sondeoQr?: Subscription;

  constructor(
    private adminService: AdminVendedoresService,
    private notificaciones: NotificacionesService,
    private authService: AuthService
  ) {}

  ngOnInit(): void {
    this.miId = this.authService.getVendedorId() ?? '';
    this.cargar();
  }

  cargar(): void {
    this.cargando = true;
    this.subs.push(
      this.adminService.getTodos().subscribe({
        next: (vendedores) => {
          this.vendedores = vendedores;
          this.cargando = false;
        },
        error: () => {
          this.cargando = false;
          this.notificaciones.error('No se pudo cargar la lista de vendedores.');
        }
      })
    );
  }

  /**
   * Cuál de los vendedores tiene el detalle abierto. Vacío, ninguno.
   *
   * Se guarda el id y no un booleano por vendedor para que solo pueda haber
   * uno abierto a la vez: con varios abiertos la lista vuelve a ser tan larga
   * como la tabla que sustituye, y el problema que se quería resolver —no
   * caber en un teléfono— regresa igual.
   */
  expandidoId = '';

  alternarDetalle(v: VendedorAdmin): void {
    this.expandidoId = this.expandidoId === v.id ? '' : v.id;
  }

  esMiCuenta(v: VendedorAdmin): boolean {
    return v.id === this.miId;
  }

  textoAvisos(v: VendedorAdmin): string {
    return v.numeroAviso ? formatoTelefono(v.numeroAviso) : 'En el mismo WhatsApp';
  }

  // ── Validación ────────────────────────────────

  marcar(campo: Campo): void {
    this.tocado[campo] = true;
  }

  /** Los correos se guardan en minúsculas y sin espacios: se deja así a la vista. */
  limpiarCorreo(): void {
    this.marcar('email');
    this.form.email = this.form.email.trim().toLowerCase();
  }

  /** Mensaje de error del campo, o cadena vacía si está bien. */
  error(campo: Campo): string {
    switch (campo) {
      case 'nombre': {
        const n = this.form.nombre.trim();
        if (!n) return 'El nombre es obligatorio.';
        if (n.length < 3) return 'Escribe al menos 3 caracteres.';
        if (n.length > 100) return 'Máximo 100 caracteres.';
        return '';
      }

      case 'whatsappNumero': {
        if (!this.form.whatsappNumero.trim()) return 'El WhatsApp es obligatorio.';
        if (!normalizarTelefonoMx(this.form.whatsappNumero))
          return 'Número no válido. Escribe 10 dígitos (ej: 771 341 1218).';
        return '';
      }

      case 'numeroAviso': {
        // Opcional: vacío está bien
        if (!this.form.numeroAviso.trim()) return '';
        if (!normalizarTelefonoMx(this.form.numeroAviso))
          return 'Número no válido. Escribe 10 dígitos o déjalo vacío.';
        return '';
      }

      case 'email': {
        if (this.editando) return '';   // el correo no se edita
        if (!this.form.email.trim()) return 'El correo es obligatorio.';
        if (!esCorreo(this.form.email)) return 'Eso no parece un correo (ej: nombre@correo.com).';
        return '';
      }

      case 'password': {
        if (this.editando) return '';   // la contraseña no se cambia aquí
        return problemaPassword(this.form.password, this.form.email) ?? '';
      }

      case 'evolutionInstance': {
        if (this.editando) return '';   // la instancia no se puede cambiar
        const i = this.form.evolutionInstance.trim();
        if (!i) return '';              // vacío: la genera el backend
        if (!instanciaValida(i))
          return 'Solo minúsculas, números y guiones (ej: abarrotes-lupita).';
        return '';
      }
    }
  }

  /** Muestra el error solo si el campo ya se tocó. */
  errorVisible(campo: Campo): string {
    return this.tocado[campo] ? this.error(campo) : '';
  }

  get formularioValido(): boolean {
    const campos: Campo[] = this.editando
      ? ['nombre', 'whatsappNumero', 'numeroAviso']
      : ['nombre', 'whatsappNumero', 'numeroAviso', 'email', 'password', 'evolutionInstance'];
    return campos.every(c => this.error(c) === '');
  }

  /**
   * Cómo quedará guardado el teléfono. Se muestra mientras escriben para que
   * quede claro que da igual el formato de entrada: siempre son 10 dígitos.
   */
  vistaPrevia(campo: 'whatsappNumero' | 'numeroAviso'): string {
    const limpio = normalizarTelefonoMx(this.form[campo]);
    if (!limpio) return '';
    // Si ya lo escribió igual que como se guarda, no hace falta decir nada
    if (limpio === this.form[campo].trim()) return '';
    return `Se guardará como ${formatoTelefono(limpio)}`;
  }

  /**
   * El correo con el dominio corregido, si parece un dedazo.
   *
   * No bloquea el guardado: puede existir un dominio raro que de verdad sea el
   * bueno. Solo se ofrece, y con un toque se acepta.
   */
  get correoSugerido(): string | null {
    return sugerirCorreo(this.form.email);
  }

  usarCorreoSugerido(): void {
    const sugerido = this.correoSugerido;
    if (sugerido) this.form.email = sugerido;
  }

  /**
   * Filtra lo que se teclea, corrigiendo también lo que se ve en pantalla.
   *
   * Tiene que escribir sobre input.value y no solo sobre el modelo: cuando se
   * cambia el valor dentro del evento, Angular deja el modelo limpio pero el
   * campo sigue mostrando lo que la persona tecleó. El resultado era un campo
   * que aparentaba aceptar letras aunque por dentro ya las hubiera quitado.
   *
   * Devuelve el texto limpio para que cada campo lo guarde donde va.
   */
  private filtrarEnVivo(evento: Event, filtro: (v: string) => string): string {
    const input = evento.target as HTMLInputElement;
    const limpio = filtro(input.value);

    if (limpio !== input.value) {
      const alFinal = input.selectionStart === input.value.length;
      input.value = limpio;

      // Si estaba escribiendo al final, el cursor se queda al final; si estaba
      // corrigiendo en medio, se respeta donde estaba
      if (!alFinal) {
        const posicion = Math.min(input.selectionStart ?? limpio.length, limpio.length);
        input.setSelectionRange(posicion, posicion);
      }
    }

    return limpio;
  }

  /**
   * Solo dígitos y separadores mientras se escribe.
   *
   * Avisar al final no basta si el campo deja teclear un nombre completo: para
   * cuando aparece el error, ya se perdió el tiempo de escribirlo.
   */
  alEscribirTelefono(campo: 'whatsappNumero' | 'numeroAviso', evento: Event): void {
    this.form[campo] = this.filtrarEnVivo(evento, filtrarTelefono);
  }

  alEscribirCorreo(evento: Event): void {
    this.form.email = this.filtrarEnVivo(evento, filtrarCorreo);
  }

  /**
   * Deja el teléfono como se guarda en cuanto se sale del campo.
   *
   * Corregir en vez de solo señalar: quien escribió "+52 771-341-1218" ve que
   * quedó "771 341 1218" y entiende el formato sin que nadie se lo explique.
   */
  limpiarTelefono(campo: 'whatsappNumero' | 'numeroAviso'): void {
    this.marcar(campo);

    const limpio = normalizarTelefonoMx(this.form[campo]);
    if (limpio) this.form[campo] = formatoTelefono(limpio);
  }

  // ── Requisitos de la contraseña ───────────────

  get requisitos(): RequisitoPassword[] {
    return requisitosPassword(this.form.password, this.form.email);
  }

  get avisoEsElMismo(): boolean {
    const a = normalizarTelefonoMx(this.form.numeroAviso);
    const w = normalizarTelefonoMx(this.form.whatsappNumero);
    return !!a && a === w;
  }

  // ── Contraseña ────────────────────────────────

  get fuerza(): number {
    return fuerzaPassword(this.form.password);
  }

  get textoFuerza(): string {
    if (!this.form.password) return '';
    return ['Muy débil', 'Débil', 'Aceptable', 'Buena', 'Fuerte'][this.fuerza];
  }

  sugerirPassword(): void {
    this.form.password = generarPassword();
    this.verPassword = true;
    this.tocado.password = true;
  }

  // ── Instancia ─────────────────────────────────

  /**
   * Mientras no la escriban a mano, la instancia se genera del nombre. Así el
   * administrador ve desde el principio con qué identificador quedará.
   */
  alEscribirNombre(): void {
    if (!this.editando && !this.instanciaManual) {
      this.form.evolutionInstance = normalizarInstancia(this.form.nombre);
    }
  }

  alEscribirInstancia(evento: Event): void {
    // Mayúsculas, acentos y signos se corrigen en el momento: el campo nunca
    // llega a mostrar algo que el backend no aceptaría
    this.form.evolutionInstance = this.filtrarEnVivo(evento, filtrarInstancia);
    this.instanciaManual = this.form.evolutionInstance.length > 0;
  }

  /** Corrige el formato al salir del campo, en vez de solo regañar. */
  limpiarInstancia(): void {
    this.marcar('evolutionInstance');
    const limpio = normalizarInstancia(this.form.evolutionInstance);
    if (limpio !== this.form.evolutionInstance) {
      this.form.evolutionInstance = limpio;
    }
  }

  // ── Estado de WhatsApp ────────────────────────

  textoEstado(estado: EstadoWhatsapp): string {
    switch (estado) {
      case 'open': return 'Conectado';
      case 'connecting': return 'Esperando QR';
      case 'close': return 'Desconectado';
      case 'sin-instancia': return 'Sin WhatsApp';
      default: return 'Sin respuesta';
    }
  }

  claseEstado(estado: EstadoWhatsapp): string {
    switch (estado) {
      case 'open': return 'estado--ok';
      case 'connecting': return 'estado--espera';
      case 'close': return 'estado--mal';
      default: return 'estado--gris';
    }
  }

  // ── Formulario ────────────────────────────────

  private limpiarTocados(): void {
    (Object.keys(this.tocado) as Campo[]).forEach(c => this.tocado[c] = false);
  }

  abrirFormulario(): void {
    this.mostrarFormulario = true;
    this.editando = false;
    this.editandoId = '';
    this.instanciaManual = false;
    this.verPassword = false;
    this.limpiarTocados();
    this.form = {
      nombre: '',
      email: '',
      password: '',
      whatsappNumero: '',
      numeroAviso: '',
      evolutionInstance: '',
      esAdmin: false
    };
  }

  editar(v: VendedorAdmin): void {
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = v.id;
    this.instanciaManual = true;
    this.limpiarTocados();
    this.form = {
      nombre: v.nombre,
      email: v.email,
      password: '',
      whatsappNumero: v.whatsappNumero,
      numeroAviso: v.numeroAviso ?? '',
      evolutionInstance: v.evolutionInstance ?? '',
      esAdmin: v.rol === 'Admin'
    };
  }

  cancelar(): void {
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
  }

  guardar(): void {
    if (this.guardando) return;

    // Al intentar guardar se marcan todos, para que salgan los errores pendientes
    (Object.keys(this.tocado) as Campo[]).forEach(c => this.tocado[c] = true);

    if (!this.formularioValido) {
      this.notificaciones.advertencia('Revisa los campos marcados en rojo.');
      return;
    }

    // Ya validado: normalizar no puede devolver null
    const whatsapp = normalizarTelefonoMx(this.form.whatsappNumero)!;
    const aviso = normalizarTelefonoMx(this.form.numeroAviso) ?? '';
    const nombre = this.form.nombre.trim();

    if (this.editando) {
      this.guardarEdicion(nombre, whatsapp, aviso);
      return;
    }

    this.guardando = true;
    this.adminService.crear({
      nombre,
      email: this.form.email.trim().toLowerCase(),
      password: this.form.password,
      whatsappNumero: whatsapp,
      numeroAviso: aviso || undefined,
      evolutionInstance: this.form.evolutionInstance.trim() || undefined,
      esAdmin: this.form.esAdmin
    }).subscribe({
      next: (res) => {
        this.guardando = false;
        this.cancelar();
        this.cargar();

        // El vendedor no puede recibir mensajes hasta que escanee el QR,
        // así que se muestra de inmediato en vez de esconderlo en un botón.
        if (res.qr) {
          this.qrImagen = this.normalizarQr(res.qr);
          this.qrVendedor = res.vendedor;
          this.qrEstado = 'connecting';
          this.qrVisible = true;
          this.iniciarSondeo(res.vendedor.id);
        } else {
          this.notificaciones.exito(
            'Vendedor creado. Usa el botón de QR para vincular su WhatsApp.'
          );
        }
      },
      error: (err) => {
        this.guardando = false;
        this.notificaciones.error(
          err?.error?.message ?? 'No se pudo crear el vendedor.'
        );
      }
    });
  }

  private guardarEdicion(nombre: string, whatsapp: string, aviso: string): void {
    this.guardando = true;
    this.adminService.actualizar(this.editandoId, {
      nombre,
      whatsappNumero: whatsapp,
      numeroAviso: aviso || undefined
    }).subscribe({
      next: () => {
        this.guardando = false;
        this.notificaciones.exito('Vendedor actualizado.');
        this.cancelar();
        this.cargar();
      },
      error: (err) => {
        this.guardando = false;
        this.notificaciones.error(
          err?.error?.message ?? 'No se pudo actualizar el vendedor.'
        );
      }
    });
  }

  // ── QR ────────────────────────────────────────

  verQr(v: VendedorAdmin): void {
    this.qrVendedor = v;
    this.qrVisible = true;
    this.qrImagen = null;
    this.qrEstado = 'desconocido';
    this.pedirQr(v.id);
  }

  private pedirQr(id: string): void {
    this.qrCargando = true;
    this.adminService.obtenerQr(id).subscribe({
      next: (res) => {
        this.qrCargando = false;
        this.qrEstado = res.estado;
        this.qrImagen = res.qr ? this.normalizarQr(res.qr) : null;

        if (res.estado === 'open') {
          this.detenerSondeo();
          this.actualizarEstadoLocal(id, 'open');
        } else {
          this.iniciarSondeo(id);
        }
      },
      error: () => {
        this.qrCargando = false;
        this.notificaciones.error('No se pudo obtener el QR.');
      }
    });
  }

  /**
   * Mientras el QR está en pantalla se consulta el estado cada 5 segundos, para
   * cerrar el recuadro solo cuando el vendedor termina de escanear. Los QR de
   * WhatsApp caducan en menos de un minuto, así que también se pide uno nuevo.
   */
  private iniciarSondeo(id: string): void {
    this.detenerSondeo();
    this.sondeoQr = timer(5000, 5000).subscribe(() => {
      if (!this.qrVisible) {
        this.detenerSondeo();
        return;
      }

      this.adminService.obtenerQr(id).subscribe({
        next: (res) => {
          this.qrEstado = res.estado;
          if (res.estado === 'open') {
            this.detenerSondeo();
            this.qrImagen = null;
            this.actualizarEstadoLocal(id, 'open');
            this.notificaciones.exito('WhatsApp vinculado correctamente.');
          } else if (res.qr) {
            this.qrImagen = this.normalizarQr(res.qr);
          }
        },
        error: () => this.detenerSondeo()
      });
    });
  }

  private detenerSondeo(): void {
    this.sondeoQr?.unsubscribe();
    this.sondeoQr = undefined;
  }

  cerrarQr(): void {
    this.detenerSondeo();
    this.qrVisible = false;
    this.qrImagen = null;
    this.qrVendedor = null;
    this.cargar();
  }

  /** Evolution a veces manda el base64 pelón y a veces con el prefijo data:. */
  private normalizarQr(qr: string): string {
    return qr.startsWith('data:') ? qr : `data:image/png;base64,${qr}`;
  }

  private actualizarEstadoLocal(id: string, estado: EstadoWhatsapp): void {
    const v = this.vendedores.find(x => x.id === id);
    if (v) v.estadoWhatsapp = estado;
  }

  // ── Activar / desactivar ──────────────────────

  async cambiarActivo(v: VendedorAdmin): Promise<void> {
    const activar = !v.activo;

    if (!activar) {
      const confirmado = await this.notificaciones.confirmarAccion(
        `¿Desactivar a ${v.nombre}?`,
        'Sus productos dejarán de verse en la tienda y su bot dejará de responder. ' +
        'Sus pedidos no se borran y puedes reactivarlo cuando quieras.'
      );
      if (!confirmado) return;
    }

    this.adminService.cambiarActivo(v.id, activar).subscribe({
      next: (actualizado) => {
        v.activo = actualizado.activo;
        v.estadoWhatsapp = actualizado.estadoWhatsapp;
        this.notificaciones.exito(
          activar ? `${v.nombre} está activo de nuevo.` : `${v.nombre} quedó desactivado.`
        );
      },
      error: (err) => this.notificaciones.error(
        err?.error?.message ?? 'No se pudo cambiar el estado.'
      )
    });
  }

  // ── Webhooks ──────────────────────────────────

  reregistrarWebhooks(): void {
    this.adminService.reregistrarTodos().subscribe({
      next: (res) => {
        if (res.fallaron.length === 0) {
          this.notificaciones.exito(
            `Webhook registrado en ${res.registrados.length} instancia(s).`
          );
        } else {
          this.notificaciones.advertencia(
            `Fallaron: ${res.fallaron.join(', ')}. Revisa que Evolution esté corriendo.`
          );
        }
      },
      error: () => this.notificaciones.error('No se pudieron registrar los webhooks.')
    });
  }

  ngOnDestroy(): void {
    this.detenerSondeo();
    this.subs.forEach(s => s.unsubscribe());
  }
}
