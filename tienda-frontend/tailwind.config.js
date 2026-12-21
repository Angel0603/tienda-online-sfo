/** @type {import('tailwindcss').Config} */
const defaultTheme = require('tailwindcss/defaultTheme');

/* Los colores NO están aquí: están en styles.scss, como variables CSS, en dos
   juegos (claro y oscuro). Aquí solo se les pone nombre para que Tailwind
   genere `bg-marca`, `text-tinta`, `border-borde` y compañía.

   Por eso cambiar la paleta es tocar styles.scss y nada más: ni este archivo
   ni ninguna plantilla se enteran. */

const color = (nombre) => `rgb(var(--c-${nombre}) / <alpha-value>)`;

module.exports = {
  content: ['./src/**/*.{html,ts}'],

  darkMode: 'class',

  theme: {
    /* Los cortes van aquí y NO dentro de `extend`: dentro de `extend` se
       mezclarían con los de fábrica y `2xl` (1536px) seguiría existiendo.

       Tres coinciden con los de Tailwind. El que se desvía es `md`, por los
       iPads: en vertical miden 744 el mini, 810 el de 10.2", 820 el Air de 11"
       y 834 el Pro de 11". El `md` de fábrica (768) solo alcanzaría al mini. */
    screens: {
      sm: '640px',   // celular grande
      md: '860px',   // tablet vertical, todos los iPads
      lg: '1024px',  // tablet horizontal y laptops chicas
      xl: '1280px'   // laptop
    },

    extend: {
      fontFamily: {
        /* Los dos nombres a propósito: el paquete de Fontsource registra la
           familia como "Inter Variable", pero otras formas de instalarla la
           registran como "Inter". */
        sans: ['Inter Variable', 'Inter', ...defaultTheme.fontFamily.sans]
      },

      /* ── Tu tabla de tipografía ────────────────────────────────────────
         Cada entrada trae tamaño, interlineado y grosor, así que una sola
         clase hace todo: `text-precio` ya sale a 20-24 px y en 700.

         Los rangos son `clamp`: crecen con la pantalla entre 400 y 1280 px.
         La parte fija va en `rem` para que siga respetando el tamaño de letra
         que el cliente tenga configurado en su navegador.

         El grosor se puede sobrescribir: `text-precio font-semibold` gana,
         porque Tailwind emite las utilidades de grosor después que las de
         tamaño.

         ── El interlineado va por tipo de texto, no por tamaño ──

         Un párrafo necesita aire entre renglones para que el ojo encuentre el
         siguiente sin perderse: 1.65 en `cuerpo`. Un título de dos renglones
         necesita lo contrario, porque con mucho aire deja de leerse como una
         sola cosa: 1.1 en `titulo`. Y lo que nunca pasa de un renglón —un
         botón, un enlace del menú— va en 1.2, que es lo justo para que la
         letra no toque el borde de su caja.

         `nota` es nuevo: 13 px para texto de apoyo. Antes eso caía en
         `text-xs` (12 px) con el 1.5 que hereda del body, que es poco aire
         para algo que ya es chico.

         ── Y el espaciado entre letras, al revés ──

         Solo lo llevan los tamaños grandes, y en negativo. Inter está dibujada
         para leerse a tamaño de texto; a 32 px el espaciado de fábrica se ve
         suelto y el título se deshace. A 13 px pasa lo contrario, así que ahí
         no se toca.                                                         */
      fontSize: {
        //                                                        tamaño        interlineado  espaciado
        titulo:   ['clamp(2rem, 1.77rem + 0.91vw, 2.5rem)',    { lineHeight: '1.1',  letterSpacing: '-0.022em', fontWeight: '700' }], // 32-40
        seccion:  ['1.5rem',                                   { lineHeight: '1.25', letterSpacing: '-0.016em', fontWeight: '600' }], // 24
        producto: ['clamp(1rem, 0.94rem + 0.23vw, 1.125rem)',  { lineHeight: '1.35', letterSpacing: '-0.008em', fontWeight: '600' }], // 16-18
        precio:   ['clamp(1.25rem, 1.14rem + 0.45vw, 1.5rem)', { lineHeight: '1.15', letterSpacing: '-0.015em', fontWeight: '700' }], // 20-24
        cuerpo:   ['clamp(0.875rem, 0.82rem + 0.23vw, 1rem)',  { lineHeight: '1.65',                            fontWeight: '400' }], // 14-16
        nota:     ['0.8125rem',                                { lineHeight: '1.5',                             fontWeight: '400' }], // 13
        boton:    ['0.9375rem',                                { lineHeight: '1.2',                             fontWeight: '600' }], // 15
        menu:     ['0.9375rem',                                { lineHeight: '1.2',                             fontWeight: '500' }]  // 15
      },

      /* El `<alpha-value>` que mete el ayudante de arriba es lo que permite
         que `bg-marca/20` funcione: Tailwind lo sustituye por la opacidad que
         pidas. Para eso las variables guardan los canales sueltos
         ("52 102 121") y no un hex. */
      colors: {
        // Superficies — Big Stone
        lienzo:           color('lienzo'),
        superficie:       color('superficie'),
        'superficie-2':   color('superficie-2'),
        'superficie-3':   color('superficie-3'),

        // Texto — Big Stone. tinta-3 es 4.4:1: solo decoración, nunca
        // texto chico que haya que leer.
        tinta:            color('tinta'),
        'tinta-2':        color('tinta-2'),
        'tinta-3':        color('tinta-3'),

        borde:            color('borde'),
        'borde-fuerte':   color('borde-fuerte'),

        // Acción — Bismark
        marca:            color('marca'),
        'marca-fuerte':   color('marca-fuerte'),
        'marca-suave':    color('marca-suave'),
        'marca-txt':      color('marca-txt'),

        // La barra, oscura en los dos temas. Sus cuatro colores son fijos:
        // no puede usar `tinta` ni `alto`, que en el tema claro son oscuros y
        // sobre ella desaparecerían.
        barra:            color('barra'),
        'barra-txt':      color('barra-txt'),
        'barra-admin':    color('barra-admin'),
        'barra-peligro':  color('barra-peligro'),

        // Estados — fuera de tus paletas, porque dos rampas de azules no
        // pueden decir "error"
        ok:               color('ok'),
        'ok-suave':       color('ok-suave'),
        aviso:            color('aviso'),
        'aviso-suave':    color('aviso-suave'),
        alto:             color('alto'),
        'alto-suave':     color('alto-suave'),

        // Los cinco estados de un pedido, con un solo color de texto para
        // cuando van en relleno sólido:
        //   pendiente → aviso   confirmado → info   en camino → ruta
        //   entregado → ok      cancelado  → alto
        info:             color('info'),
        'info-suave':     color('info-suave'),
        ruta:             color('ruta'),
        'ruta-suave':     color('ruta-suave'),
        'solido-txt':     color('solido-txt')
      },

      boxShadow: {
        tarjeta:        'var(--s-tarjeta)',
        'tarjeta-alta': 'var(--s-tarjeta-alta)',
        panel:          'var(--s-panel)',
        barra:          '0 2px 8px rgb(0 0 0 / 0.25)'
      },

      backgroundImage: {
        recorte: 'var(--g-recorte)'
      }
    }
  },

  corePlugins: {
    // El reset de Tailwind, apagado.
    // Encendido quita márgenes de títulos, viñetas de listas y despinta
    // botones y campos: cambiaría de golpe el aspecto de las pantallas que
    // todavía no se migran. Se enciende al final.
    //
    // Dos consecuencias a tener presentes:
    //   · cada <button> conserva el borde y el fondo del navegador, por eso
    //     `.boton` los fija explícitamente;
    //   · las utilidades `ring-*` no funcionan, porque se apoyan en variables
    //     que Tailwind define dentro del reset. El anillo de foco está hecho
    //     con `outline` en styles.scss.
    preflight: false
  },

  plugins: []
};
