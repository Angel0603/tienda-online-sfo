/**
 * Validaciones compartidas del front.
 *
 * Las reglas son las mismas que aplica el backend (Infra/Telefono.cs y
 * AdminVendedoresController), para que el formulario no acepte algo que el
 * servidor después rechace, ni al revés. El backend sigue validando por su
 * cuenta: esto es comodidad para quien escribe, no seguridad.
 */

/**
 * Teléfono mexicano a 10 dígitos. Acepta espacios, guiones, paréntesis, +52,
 * el 1 de móvil y los prefijos viejos 01, 044 y 045.
 * Devuelve null si no es un número válido.
 */
export function normalizarTelefonoMx(entrada: string | null | undefined): string | null {
  if (!entrada) return null;

  let d = entrada.replace(/\D/g, '');

  // Prefijos viejos de larga distancia y celular
  if (d.length > 10 && (d.startsWith('044') || d.startsWith('045'))) d = d.slice(3);
  else if (d.length > 10 && d.startsWith('01')) d = d.slice(2);

  // Lada de país, con o sin el 1 de móvil
  if (d.length === 13 && d.startsWith('521')) d = d.slice(3);
  else if (d.length === 12 && d.startsWith('52')) d = d.slice(2);
  else if (d.length === 11 && d.startsWith('1')) d = d.slice(1);

  if (d.length !== 10) return null;

  // Ninguna lada mexicana empieza con 0 ni con 1
  if (d[0] === '0' || d[0] === '1') return null;

  // Todos los dígitos iguales: casi siempre un número de relleno
  if (new Set(d).size === 1) return null;

  return d;
}

/**
 * Limpia lo que se va tecleando en un campo de teléfono.
 *
 * Deja pasar los formatos que la gente usa de verdad —espacios, guiones,
 * paréntesis, +52— y nada más. Filtrar al escribir, y no solo avisar al final,
 * evita que alguien teclee un nombre completo en el campo del teléfono y se
 * entere hasta que intenta guardar.
 *
 * El tope son 13 dígitos, que es lo más largo que puede llegar a ser un número
 * mexicano bien escrito: +52 1 seguido de los diez.
 */
export function filtrarTelefono(entrada: string | null | undefined): string {
  if (!entrada) return '';

  // El + solo tiene sentido al principio
  const empiezaMas = entrada.trimStart().startsWith('+');
  let texto = entrada.replace(/[^\d\s()-]/g, '');

  const digitos = texto.replace(/\D/g, '');
  if (digitos.length > 13) {
    // Se recorta por dígitos, conservando los separadores ya escritos
    let contados = 0;
    let recortado = '';
    for (const c of texto) {
      if (/\d/.test(c)) {
        if (contados >= 13) break;
        contados++;
      }
      recortado += c;
    }
    texto = recortado;
  }

  // Un teléfono no empieza con espacio: escribir letras dejaba huecos sueltos
  return (empiezaMas ? '+' : '') + texto.replace(/^\s+/, '');
}

/**
 * Limpia lo que se va tecleando en un campo de correo.
 *
 * Sin espacios y en minúsculas, que es como se guarda. No valida la forma: de
 * eso se encarga esCorreo cuando el campo pierde el foco.
 */
export function filtrarCorreo(entrada: string | null | undefined): string {
  if (!entrada) return '';
  return entrada.replace(/\s/g, '').toLowerCase().slice(0, 100);
}

/**
 * Limpia lo que se va tecleando en el campo de la instancia.
 *
 * A diferencia de normalizarInstancia, respeta el guion final: alguien que va
 * escribiendo "abarrotes-lupita" pasa por "abarrotes-", y quitárselo en ese
 * momento le borraría la tecla que acaba de pulsar.
 */
export function filtrarInstancia(entrada: string | null | undefined): string {
  if (!entrada) return '';

  const sinAcentos = entrada
    .toLowerCase()
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/ñ/g, 'n');

  return sinAcentos
    .replace(/[^a-z0-9-]+/g, '-')   // espacios y signos raros se vuelven guion
    .replace(/-{2,}/g, '-')         // nunca dos seguidos
    .replace(/^-+/, '')             // ni uno al principio
    .slice(0, 60);
}

/** Formato legible, solo para mostrarlo: 771 341 1218 */
export function formatoTelefono(diezDigitos: string): string {
  if (diezDigitos.length !== 10) return diezDigitos;
  return `${diezDigitos.slice(0, 3)} ${diezDigitos.slice(3, 6)} ${diezDigitos.slice(6)}`;
}

/**
 * Correo. Deliberadamente simple: algo@algo.algo sin espacios. Un regex
 * exhaustivo rechaza correos válidos y no sirve de mucho, porque la única
 * comprobación de verdad es mandar un mensaje a esa dirección.
 */
export function esCorreo(entrada: string | null | undefined): boolean {
  if (!entrada) return false;
  return /^[^\s@]+@[^\s@]+\.[a-zA-Z]{2,}$/.test(entrada.trim());
}

/**
 * Convierte un texto en un identificador de instancia: minúsculas, sin acentos,
 * separado por guiones. Es lo mismo que hace NormalizarInstancia en el backend.
 */
export function normalizarInstancia(texto: string | null | undefined): string {
  if (!texto) return '';

  const sinAcentos = texto
    .trim()
    .toLowerCase()
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')   // quita los acentos ya separados
    .replace(/ñ/g, 'n');

  const limpio = sinAcentos.replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '');
  return limpio.length > 60 ? limpio.slice(0, 60).replace(/-+$/, '') : limpio;
}

/** Formato válido de instancia: "abarrotes-lupita". Sin mayúsculas, espacios ni guiones dobles. */
export function instanciaValida(entrada: string): boolean {
  return /^[a-z0-9]+(-[a-z0-9]+)*$/.test(entrada) && entrada.length >= 3 && entrada.length <= 60;
}

/**
 * Revisa la contraseña y devuelve el problema, o null si está bien.
 *
 * El mínimo es 8 caracteres con al menos una letra y un número. Se rechazan
 * además las secuencias obvias, que son justo las que alguien pone de prisa al
 * dar de alta a otra persona y luego nadie cambia.
 */
export function problemaPassword(entrada: string, correo = ''): string | null {
  if (!entrada) return 'La contraseña es obligatoria.';
  if (entrada.length < 8) return 'Debe tener al menos 8 caracteres.';
  if (entrada.length > 100) return 'Es demasiado larga.';
  if (/\s/.test(entrada)) return 'No puede llevar espacios.';
  if (!/[a-zA-Z]/.test(entrada)) return 'Debe incluir al menos una letra.';
  if (!/[0-9]/.test(entrada)) return 'Debe incluir al menos un número.';

  const minus = entrada.toLowerCase();

  // Secuencias seguidas de 5 o más (12345678, abcdefgh y sus inversas)
  if (tieneSecuencia(minus, 5)) return 'Evita secuencias como 12345678 o abcdefgh.';

  if (new Set(minus).size <= 3) return 'Usa más variedad de caracteres.';

  const usuario = correo.split('@')[0]?.toLowerCase() ?? '';
  if (usuario.length >= 4 && minus.includes(usuario))
    return 'No uses el correo dentro de la contraseña.';

  const comunes = ['password', 'contrasena', 'qwerty', 'tienda', 'whatsapp', 'admin'];
  if (comunes.some(c => minus.includes(c)))
    return 'Evita palabras fáciles de adivinar.';

  return null;
}

/** Un requisito de la contraseña y si ya se cumple. */
export interface RequisitoPassword {
  texto: string;
  cumple: boolean;
}

/**
 * Los requisitos con su estado, para mostrarlos como lista que se va palomeando.
 *
 * Un solo mensaje de error obliga a adivinar qué más falta: se arregla el
 * largo y aparece lo del número, se arregla el número y aparece lo de la
 * secuencia. Viéndolos todos, se escribe una buena a la primera.
 *
 * Son las mismas reglas que revisa problemaPassword, que sigue siendo la que
 * decide si se puede guardar.
 */
export function requisitosPassword(entrada: string, correo = ''): RequisitoPassword[] {
  const texto = entrada ?? '';
  const minus = texto.toLowerCase();
  const usuario = correo.split('@')[0]?.toLowerCase() ?? '';
  const comunes = ['password', 'contrasena', 'qwerty', 'tienda', 'whatsapp', 'admin'];

  return [
    { texto: 'Al menos 8 caracteres', cumple: texto.length >= 8 },
    { texto: 'Una letra y un número', cumple: /[a-zA-Z]/.test(texto) && /[0-9]/.test(texto) },
    { texto: 'Sin espacios', cumple: texto.length > 0 && !/\s/.test(texto) },
    {
      texto: 'Sin secuencias como 12345 o abcde',
      cumple: texto.length > 0 && !tieneSecuencia(minus, 5)
    },
    {
      texto: 'Sin palabras fáciles ni el correo adentro',
      cumple: texto.length > 0
        && !comunes.some(c => minus.includes(c))
        && !(usuario.length >= 4 && minus.includes(usuario))
    }
  ];
}

/**
 * Detecta erratas en el dominio del correo y propone el correcto.
 *
 * Es una lista local, no una API: la única forma de comprobar de verdad que un
 * correo existe es mandarle un mensaje. Esto solo atrapa el dedazo, que es el
 * error que de verdad pasa al capturar a otra persona.
 */
const DOMINIOS_MAL: Record<string, string> = {
  'gmial.com': 'gmail.com',
  'gmai.com': 'gmail.com',
  'gmail.con': 'gmail.com',
  'gmail.co': 'gmail.com',
  'gamil.com': 'gmail.com',
  'gmil.com': 'gmail.com',
  'hotmial.com': 'hotmail.com',
  'hotmai.com': 'hotmail.com',
  'hotmail.con': 'hotmail.com',
  'hotmail.co': 'hotmail.com',
  'hotmal.com': 'hotmail.com',
  'outlok.com': 'outlook.com',
  'outlook.con': 'outlook.com',
  'yahoo.con': 'yahoo.com',
  'yaho.com': 'yahoo.com',
  'live.con': 'live.com',
  'icloud.con': 'icloud.com'
};

export function sugerirCorreo(entrada: string | null | undefined): string | null {
  if (!entrada) return null;

  const limpio = entrada.trim().toLowerCase();
  const arroba = limpio.lastIndexOf('@');
  if (arroba < 1) return null;

  const dominio = limpio.slice(arroba + 1);
  const correcto = DOMINIOS_MAL[dominio];

  return correcto ? `${limpio.slice(0, arroba)}@${correcto}` : null;
}

/** Fuerza aproximada, solo para la barra indicadora: 0 a 4. */
export function fuerzaPassword(entrada: string): number {
  if (!entrada) return 0;
  let puntos = 0;
  if (entrada.length >= 8) puntos++;
  if (entrada.length >= 12) puntos++;
  if (/[a-z]/.test(entrada) && /[A-Z]/.test(entrada)) puntos++;
  if (/[0-9]/.test(entrada)) puntos++;
  if (/[^a-zA-Z0-9]/.test(entrada)) puntos++;
  return Math.min(puntos, 4);
}

/** Genera una contraseña que cumple las reglas, para no tener que inventarla. */
export function generarPassword(): string {
  const letras = 'abcdefghijkmnopqrstuvwxyz';   // sin l, para no confundir con 1
  const mayus = 'ABCDEFGHJKLMNPQRSTUVWXYZ';     // sin I ni O
  const numeros = '23456789';                   // sin 0 ni 1
  const simbolos = '!@#$%*-+';
  const todo = letras + mayus + numeros + simbolos;

  const al = (fuente: string) =>
    fuente[Math.floor(Math.random() * fuente.length)];

  // Una de cada tipo, para que siempre cumpla, y el resto al azar
  const caracteres = [al(letras), al(mayus), al(numeros), al(simbolos)];
  while (caracteres.length < 14) caracteres.push(al(todo));

  // Mezcla para que los obligatorios no queden siempre al principio
  for (let i = caracteres.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    [caracteres[i], caracteres[j]] = [caracteres[j], caracteres[i]];
  }

  return caracteres.join('');
}

/** True si hay una secuencia ascendente o descendente de al menos `largo`. */
function tieneSecuencia(texto: string, largo: number): boolean {
  let subida = 1;
  let bajada = 1;

  for (let i = 1; i < texto.length; i++) {
    const diferencia = texto.charCodeAt(i) - texto.charCodeAt(i - 1);
    subida = diferencia === 1 ? subida + 1 : 1;
    bajada = diferencia === -1 ? bajada + 1 : 1;
    if (subida >= largo || bajada >= largo) return true;
  }

  return false;
}
