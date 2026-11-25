import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface SubidaCloudinary {
  /**
   * La URL tal como la devuelve Cloudinary, SIN transformación.
   *
   * Es la que se guarda en la base de datos. Antes se guardaba ya recortada, y
   * eso dejaba la decisión congelada: cambiar el recorte no afectaba a las
   * imágenes viejas, y una transformación equivocada quedaba grabada para
   * siempre. Ahora el recorte se aplica al mostrar, con el pipe `imagen`.
   */
  url: string;

  /** Identificador de la imagen en Cloudinary, para poder borrarla. */
  publicId: string;

  /** Sirve solo unas horas después de subir. Para borrados tardíos va el backend. */
  deleteToken: string;
}

/**
 * Cómo se recorta la imagen según dónde se muestre.
 *
 * - cuadro: productos. Cuadrado con relleno, para que la cuadrícula del
 *   catálogo se vea pareja aunque las fotos lleguen de cualquier tamaño.
 * - cuadroClaro: igual, pero con fondo gris claro; para imágenes a las que ya
 *   se les quitó el fondo.
 * - logo: encaja dentro de un cuadro sin rellenar ni recortar, y respeta la
 *   transparencia de un PNG. Un logo al que se le inventa un fondo se ve mal.
 * - ancho: fotos de local. Recorta a 16:9 buscando el motivo, que es como se
 *   ve bien una fachada; cuadrada saldría con barras a los lados.
 * - miniatura: listas y carrito, donde la imagen va pequeña y no vale la pena
 *   bajar 800 píxeles.
 * - original: sin tocar.
 */
export type FormatoImagen =
  | 'cuadro'
  | 'cuadroClaro'
  | 'logo'
  | 'ancho'
  | 'miniatura'
  | 'original';

const TRANSFORMACIONES: Record<Exclude<FormatoImagen, 'original'>, string> = {
  cuadro: 'c_pad,w_800,h_800,b_auto',
  cuadroClaro: 'c_pad,w_800,h_800,b_rgb:f5f5f5',
  // c_fit no recorta ni rellena: la imagen entra completa y, si es un PNG con
  // transparencia, la conserva
  logo: 'c_fit,w_600,h_600',
  // g_auto deja que Cloudinary encuentre el motivo, para que al recortar no se
  // quede fuera el letrero del negocio
  ancho: 'c_fill,g_auto,w_1200,h_675',
  // 400 y no 200: en las listas del panel la imagen se ve a 110-140 px, y en
  // una pantalla de alta densidad 200 px se ve borroso
  miniatura: 'c_pad,w_400,h_400,b_auto'
};

/** Prefijos de los parámetros de transformación que usa Cloudinary. */
const PREFIJOS_TRANSFORMACION = [
  'a_', 'ar_', 'b_', 'bo_', 'c_', 'co_', 'd_', 'dpr_', 'e_', 'f_', 'fl_',
  'g_', 'h_', 'l_', 'o_', 'q_', 'r_', 't_', 'u_', 'w_', 'x_', 'y_', 'z_'
];

@Injectable({
  providedIn: 'root'
})
export class CloudinaryService {
  private base = `https://api.cloudinary.com/v1_1/${environment.cloudinary.cloudName}`;

  constructor(private http: HttpClient) { }

  subirImagen(archivo: Blob): Observable<SubidaCloudinary> {
    const formData = new FormData();
    const nombre = archivo instanceof File ? archivo.name : 'imagen.png';
    formData.append('file', archivo, nombre);
    formData.append('upload_preset', environment.cloudinary.uploadPreset);

    return this.http.post<any>(`${this.base}/image/upload`, formData).pipe(
      map(response => ({
        url: response.secure_url,
        publicId: response.public_id ?? '',
        deleteToken: response.delete_token ?? ''
      }))
    );
  }

  /**
   * La URL lista para mostrar, con el recorte que pide el lugar donde va.
   *
   * Primero quita la transformación que la URL ya tuviera. Eso es lo que hace
   * que las imágenes guardadas antes del cambio sigan funcionando: su recorte
   * viejo se descarta y se les pone el de ahora.
   */
  transformar(url: string | null | undefined, formato: FormatoImagen = 'cuadro'): string {
    const limpia = this.sinTransformacion(url);
    if (!limpia) return '';

    if (formato === 'original') return limpia;

    const partes = limpia.split('/upload/');
    if (partes.length !== 2) return limpia;

    return `${partes[0]}/upload/${TRANSFORMACIONES[formato]}/f_auto,q_auto/${partes[1]}`;
  }

  /**
   * La URL sin transformaciones ni número de versión.
   *
   * No es solo para mostrar: de aquí sale también el public_id, y por eso vive
   * en un único lugar. Si el formato de la URL cambiara, hay un solo sitio que
   * arreglar.
   */
  sinTransformacion(url: string | null | undefined): string {
    const crudo = (url || '').trim();
    if (!crudo) return '';

    const partes = crudo.split('/upload/');
    if (partes.length !== 2) return crudo;  // no es de Cloudinary: se deja igual

    const segmentos = partes[1].split('/');

    // Se van quitando por delante los segmentos que son transformación o
    // versión; lo que queda es la carpeta y el nombre del archivo
    while (segmentos.length > 1 && this.esDescartable(segmentos[0])) {
      segmentos.shift();
    }

    return `${partes[0]}/upload/${segmentos.join('/')}`;
  }

  /**
   * El public_id de una imagen, o cadena vacía si no se puede sacar.
   *
   * Vacío cuando la URL no es de Cloudinary o viene rara. Quien borre debe
   * tratar el vacío como "no borrar": es mejor dejar una imagen huérfana que
   * borrar la equivocada.
   */
  publicIdDe(url: string | null | undefined): string {
    const limpia = this.sinTransformacion(url);
    if (!limpia) return '';

    const partes = limpia.split('/upload/');
    if (partes.length !== 2) return '';

    const ruta = partes[1];
    const punto = ruta.lastIndexOf('.');

    // El public_id incluye la carpeta pero no la extensión
    return punto > 0 ? ruta.slice(0, punto) : ruta;
  }

  private esDescartable(segmento: string): boolean {
    if (!segmento) return false;

    // Versión: v seguido de dígitos
    if (/^v\d+$/.test(segmento)) return true;

    // Transformación: parámetros separados por coma, cada uno con su prefijo.
    // Se exige que TODOS lo tengan, para no confundirla con una carpeta que
    // casualmente lleve coma en el nombre.
    const parametros = segmento.split(',');
    return parametros.every(p =>
      PREFIJOS_TRANSFORMACION.some(prefijo => p.startsWith(prefijo))
    );
  }

  /** Borrado inmediato, mientras el token sirve. Para después, lo hace el backend. */
  borrarPorToken(token: string): Observable<unknown> {
    const formData = new FormData();
    formData.append('token', token);
    return this.http.post(`${this.base}/delete_by_token`, formData);
  }
}
