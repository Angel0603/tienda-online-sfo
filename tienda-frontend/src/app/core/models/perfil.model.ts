/** Un día del horario, tal como viaja al backend. */
export interface HorarioDia {
  dia: number;        // 0 = domingo, 6 = sábado (igual que el backend)
  abierto: boolean;
  abre: string;       // "HH:mm"
  cierra: string;
  aviso: string;      // lo que el bot le dice al cliente ese día
}

export interface Local {
  id?: string;
  nombre: string;
  direccion: string;
  referencia: string;
  encargado: string;
  fotoUrl: string;
  latitud?: number | null;
  longitud?: number | null;
  orden: number;
  activo: boolean;
  horarios: HorarioDia[];

  /** Solo al guardar: el enlace de Maps del que el backend saca las coordenadas. */
  mapaUrl?: string | null;
}

export interface Perfil {
  id: string;
  nombre: string;
  slug: string | null;
  descripcion: string;
  anioInicio: number | null;
  logoUrl: string;

  /** El del negocio, donde corre el bot. Solo para mostrarlo; no se edita aquí. */
  whatsappNumero: string;

  /** A dónde le llegan los avisos al vendedor. Vacío = no se mandan. */
  numeroAviso: string;

  haceEntregas: boolean;
  zonaEntrega: string;

  /** Kilómetros máximos de reparto, o null si no hay límite. */
  radioEntregaKm: number | null;

  /**
   * False cuando hay radio pero ningún local con punto en el mapa: no hay
   * desde dónde medir, así que el límite no se está aplicando.
   */
  radioAplicable: boolean;

  costoEntrega: string;
  pedidoMinimo: number | null;
  horariosEntrega: HorarioDia[];

  aceptaEfectivo: boolean;
  aceptaTransferencia: boolean;
  aceptaTarjeta: boolean;

  locales: Local[];

  perfilCompleto: boolean;

  /** Qué le falta al perfil, en palabras, para mostrárselo como pendientes. */
  pendientes: string[];
}

/** Lo que se manda en el PUT. Los locales van por su propio endpoint. */
export interface GuardarPerfil {
  descripcion: string;
  anioInicio: number | null;
  logoUrl: string;
  numeroAviso: string;
  haceEntregas: boolean;
  zonaEntrega: string;
  radioEntregaKm: number | null;
  costoEntrega: string;
  pedidoMinimo: number | null;
  horariosEntrega: HorarioDia[];
  aceptaEfectivo: boolean;
  aceptaTransferencia: boolean;
  aceptaTarjeta: boolean;
}

/** Lunes primero: así se lee una semana, aunque el backend numere desde domingo. */
export const ORDEN_SEMANA = [1, 2, 3, 4, 5, 6, 0];

export const NOMBRES_DIA = [
  'Domingo', 'Lunes', 'Martes', 'Miércoles', 'Jueves', 'Viernes', 'Sábado'
];

export const NOMBRES_DIA_CORTO = ['Dom', 'Lun', 'Mar', 'Mié', 'Jue', 'Vie', 'Sáb'];

/** Siete días cerrados, para empezar de cero. */
export function horariosVacios(): HorarioDia[] {
  return [0, 1, 2, 3, 4, 5, 6].map(dia => ({
    dia, abierto: false, abre: '', cierra: '', aviso: ''
  }));
}

export function localVacio(orden = 0): Local {
  return {
    nombre: '',
    direccion: '',
    referencia: '',
    encargado: '',
    fotoUrl: '',
    latitud: null,
    longitud: null,
    orden,
    activo: true,
    horarios: horariosVacios(),
    mapaUrl: ''
  };
}
