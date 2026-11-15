import { Pipe, PipeTransform } from '@angular/core';
import {
  CloudinaryService,
  FormatoImagen
} from '../services/cloudinary.service';

/**
 * Pone el recorte a una URL de Cloudinary en el momento de mostrarla.
 *
 *   <img [src]="producto.imagenUrl | imagen">
 *   <img [src]="vendedor.logoUrl | imagen:'logo'">
 *   <img [src]="local.fotoUrl | imagen:'ancho'">
 *
 * La base de datos guarda la URL sin transformar, así que el recorte se decide
 * aquí. Cambiar un tamaño es cambiar una línea en CloudinaryService y se aplica
 * a todas las imágenes, viejas incluidas.
 *
 * Es puro: Angular solo lo vuelve a ejecutar si cambian la URL o el formato.
 */
@Pipe({ name: 'imagen' })
export class ImagenPipe implements PipeTransform {
  constructor(private cloudinary: CloudinaryService) { }

  transform(url: string | null | undefined, formato: FormatoImagen = 'cuadro'): string {
    return this.cloudinary.transformar(url, formato);
  }
}