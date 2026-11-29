import { Injectable } from '@angular/core';

export interface Lectura {
  lat: number;
  lng: number;
  /** Metros de error que reportó el dispositivo. */
  precision: number;
}

/**
 * La ubicación del dispositivo, tomándose el trabajo de obtener la mejor.
 *
 * Está aparte porque la piden dos pantallas —el cliente corrigiendo su
 * domicilio y el vendedor marcando su local— y en las dos el detalle que
 * importa es el mismo: no quedarse con la primera lectura.
 */
@Injectable({ providedIn: 'root' })
export class UbicacionService {

  /**
   * Arriba de esto la lectura no sirve para dejar un paquete en una puerta.
   * Una casa de pueblo mide menos que eso de frente.
   */
  readonly PRECISION_ACEPTABLE = 50;

  /**
   * La mejor posición que se consiga en unos segundos.
   *
   * No devuelve la primera: el GPS arranca con la posición de la red —que en
   * una casa puede caer a cien metros— y se va corrigiendo en los primeros
   * segundos. Se escucha un rato, se guarda la lectura más precisa y se corta
   * en cuanto llega una lo bastante buena.
   *
   * En una computadora de escritorio no hay GPS y no hay nada que esperar: el
   * navegador ubica por wifi y el error es de cientos de metros. Por eso la
   * precisión viaja en el resultado: quien la pida tiene que poder decirle al
   * usuario qué tan confiable es el punto.
   *
   * Rechaza con un mensaje ya escrito en palabras, listo para mostrar.
   */
  mejorLectura(segundos = 8): Promise<Lectura> {
    return new Promise((resolver, rechazar) => {
      if (!navigator.geolocation) {
        rechazar('Tu navegador no puede compartir la ubicación. '
               + 'Pega tu enlace de Google Maps.');
        return;
      }

      let mejor: GeolocationPosition | null = null;
      let cerrado = false;

      const terminar = () => {
        if (cerrado) return;
        cerrado = true;

        navigator.geolocation.clearWatch(vigilancia);
        clearTimeout(reloj);

        if (!mejor) {
          rechazar('No pudimos obtener tu ubicación. Revisa el permiso del '
                 + 'navegador, o pega tu enlace de Google Maps.');
          return;
        }

        resolver({
          lat: mejor.coords.latitude,
          lng: mejor.coords.longitude,
          precision: Math.round(mejor.coords.accuracy)
        });
      };

      const vigilancia = navigator.geolocation.watchPosition(
        (posicion) => {
          if (!mejor || posicion.coords.accuracy < mejor.coords.accuracy) {
            mejor = posicion;
          }

          // Ya es suficientemente buena: no tiene caso seguir esperando
          if (posicion.coords.accuracy <= 20) terminar();
        },
        () => {
          // Un error no cancela: puede llegar una lectura buena después. Si no
          // llega ninguna, el reloj cierra con el mensaje de que no se pudo.
        },
        { enableHighAccuracy: true, timeout: 15000, maximumAge: 0 }
      );

      // Lo que se le puede pedir a alguien que está esperando con el dedo en
      // la pantalla. El GPS mejora mucho en estos segundos; después, poco.
      const reloj = setTimeout(terminar, segundos * 1000);
    });
  }

  /** El aviso que corresponde a esa precisión, en palabras. */
  avisoDe(precision: number, queEs: string): string {
    return precision <= this.PRECISION_ACEPTABLE
      ? `📍 Ubicación lista (precisión de ${precision} m). `
        + 'Revísala en el mapa y muévela si hace falta.'
      : `⚠️ Tu dispositivo ubicó el punto con un error de hasta ${precision} m, `
        + `así que puede caer ${queEs}. Arrastra el pin del mapa hasta el lugar exacto.`;
  }
}
