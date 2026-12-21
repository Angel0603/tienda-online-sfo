import { Injectable } from '@angular/core';
import { BehaviorSubject } from 'rxjs';

export type Tema = 'claro' | 'oscuro';

/**
 * El tema claro y el oscuro.
 *
 * Trabaja en pareja con el script que está en el <head> de index.html. Ese
 * script corre antes de que se pinte nada y deja puesta la clase `dark` en el
 * <html>; este servicio toma el relevo desde que Angular arranca.
 *
 * La clave de localStorage es 'tema' en los dos lados. Si se cambia aquí, hay
 * que cambiarla allá, o el tema que el cliente eligió no sobreviviría a una
 * recarga.
 */
@Injectable({ providedIn: 'root' })
export class TemaService {

  private static readonly CLAVE = 'tema';

  private readonly sujeto = new BehaviorSubject<Tema>(this.leerInicial());

  /** Para que el navbar pinte el icono que toca y lo cambie al vuelo. */
  readonly tema$ = this.sujeto.asObservable();

  constructor() {
    this.seguirAlSistema();
  }

  get tema(): Tema {
    return this.sujeto.value;
  }

  get esOscuro(): boolean {
    return this.tema === 'oscuro';
  }

  /** Lo que hace el botón del navbar. */
  alternar(): void {
    this.elegir(this.esOscuro ? 'claro' : 'oscuro');
  }

  /**
   * El cliente eligió: se aplica y se recuerda.
   *
   * Desde este momento su elección manda sobre la preferencia del sistema,
   * incluso si después cambia la del sistema.
   */
  elegir(tema: Tema): void {
    this.aplicar(tema);

    try {
      localStorage.setItem(TemaService.CLAVE, tema);
    } catch {
      // En modo privado, o con las cookies de sitio bloqueadas, escribir
      // lanza. El tema igual funciona en esta visita; solo no se recuerda.
    }
  }

  /** Aplica sin recordar. Lo usa el seguimiento al sistema. */
  private aplicar(tema: Tema): void {
    document.documentElement.classList.toggle('dark', tema === 'oscuro');
    this.sujeto.next(tema);
  }

  /**
   * De dónde sale el estado inicial.
   *
   * Se lee la clase del <html>, no localStorage. Parece un rodeo —el dato está
   * guardado— pero es a propósito: el script de index.html ya decidió, y
   * volver a decidir aquí abre la puerta a que el servicio crea una cosa y la
   * pantalla muestre otra. Por ejemplo, si algún día cambia la regla de
   * desempate en un lado y no en el otro: el botón diría "cambiar a oscuro"
   * estando ya en oscuro.
   *
   * Una sola fuente de verdad, y es lo que el cliente está viendo.
   */
  private leerInicial(): Tema {
    return document.documentElement.classList.contains('dark') ? 'oscuro' : 'claro';
  }

  /**
   * Si el cliente nunca ha tocado el botón, la tienda sigue a su sistema,
   * incluso si lo cambia con la pestaña abierta: en Android y en Windows el
   * tema oscuro se puede programar al anochecer.
   *
   * En cuanto elige una vez, esto deja de aplicar: su elección gana.
   *
   * No hace falta quitar el escucha: el servicio es `providedIn: 'root'` y
   * vive lo mismo que la aplicación.
   */
  private seguirAlSistema(): void {
    const consulta = window.matchMedia('(prefers-color-scheme: dark)');

    consulta.addEventListener('change', (evento) => {
      if (this.hayEleccion()) return;
      this.aplicar(evento.matches ? 'oscuro' : 'claro');
    });
  }

  private hayEleccion(): boolean {
    try {
      return localStorage.getItem(TemaService.CLAVE) !== null;
    } catch {
      return false;
    }
  }
}
