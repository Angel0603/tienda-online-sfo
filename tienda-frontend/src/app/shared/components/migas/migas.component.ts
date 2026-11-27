import { Component, Input } from '@angular/core';

/** Un escalón de la ruta. Sin enlace, es donde está parado el cliente. */
export interface Miga {
  texto: string;

  /** A dónde lleva. La última miga no lleva a ningún lado. */
  enlace?: string | any[];

  /** Parámetros de consulta, para conservar un filtro al volver. */
  params?: Record<string, string>;
}

/**
 * Migas de pan: dónde está el cliente y cómo volver.
 *
 * Se arman en cada pantalla y no desde la ruta, porque los nombres que
 * importan vienen de los datos —el producto, el vendedor, la categoría— y una
 * ruta solo tiene identificadores. "Inicio / Catálogo / Audífonos TWS — Rojo"
 * le dice algo al cliente; "/catalogo/c1a50cfb" no.
 *
 * Marca con las etiquetas de accesibilidad que corresponden, para que un lector
 * de pantalla anuncie la ruta y la página actual.
 */
@Component({
  selector: 'app-migas',
  templateUrl: './migas.component.html',
  styleUrls: ['./migas.component.scss']
})
export class MigasComponent {
  @Input() migas: Miga[] = [];

  esUltima(indice: number): boolean {
    return indice === this.migas.length - 1;
  }

  /** Null cuando la miga no lleva a ningún lado, para no pintar un enlace muerto. */
  destino(miga: Miga): string | any[] | null {
    return miga.enlace ?? null;
  }
}
