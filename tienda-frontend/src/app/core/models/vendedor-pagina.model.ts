import { HorarioDia, Local } from './perfil.model';

/**
 * Lo que la página pública de un vendedor recibe del backend.
 *
 * Es menos de lo que ve el vendedor en su perfil: aquí no viaja su correo, ni
 * su número de avisos, ni los locales que tenga ocultos.
 */
export interface VendedorPagina {
  id: string;
  nombre: string;
  slug: string;
  descripcion: string;
  logoUrl: string;
  anioInicio: number | null;

  /** "12 años", ya calculado por el backend. */
  antiguedad: string | null;

  /** Con lada, listo para armar un enlace de wa.me. */
  whatsappNumero: string;

  haceEntregas: boolean;
  zonaEntrega: string;
  costoEntrega: string;
  pedidoMinimo: number | null;
  horariosEntrega: HorarioDia[];

  formasPago: string[];
  locales: Local[];

  totalProductos: number;
}
