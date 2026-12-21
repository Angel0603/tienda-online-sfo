import { Component, HostListener, OnInit, OnDestroy } from '@angular/core';
import { NavigationEnd, Router } from '@angular/router';
import { Subscription, filter } from 'rxjs';
import { CarritoService } from '../../../core/services/carrito.service';
import { AuthService } from '../../../core/services/auth.service';
import { TemaService } from '../../../core/services/tema.service';

/** Un enlace del menú. */
interface Enlace {
  ruta: string;
  texto: string;
  /**
   * Siempre presente, aunque sea `{ exact: false }`: si se dejara opcional,
   * la plantilla tendría que escribir `e.opciones || {}` y eso crea un objeto
   * nuevo en cada ciclo de detección, que routerLinkActive vuelve a leer.
   *
   * `exact` solo va en true para /vendedor, que si no se marca activo
   * estando en cualquiera de sus hijas.
   */
  opciones: { exact: boolean };
}

@Component({
  selector: 'app-navbar',
  templateUrl: './navbar.component.html',
  styleUrls: ['./navbar.component.scss']
})
export class NavbarComponent implements OnInit, OnDestroy {
  totalItems = 0;
  isLoggedIn = false;
  esAdmin = false;
  nombreVendedor = '';

  /** Para elegir entre el sol y la luna. */
  esOscuro = false;

  /** El panel de la hamburguesa. */
  menuAbierto = false;

  /**
   * Los enlaces como datos y no escritos dos veces en la plantilla.
   *
   * Se pintan en dos sitios: en línea a partir de 1024 px, y apilados dentro
   * del panel por debajo. Escribirlos a mano en los dos lugares es la receta
   * para que un día se agregue uno arriba y se olvide abajo, y entonces en
   * celular falta una pantalla sin que nadie lo note.
   */
  readonly enlacesVendedor: Enlace[] = [
    { ruta: '/vendedor',           texto: 'Panel',     opciones: { exact: true } },
    { ruta: '/vendedor/pedidos',   texto: 'Pedidos',   opciones: { exact: false } },
    { ruta: '/vendedor/productos', texto: 'Productos', opciones: { exact: false } },
    { ruta: '/vendedor/perfil',    texto: 'Mi perfil', opciones: { exact: false } },
    { ruta: '/mi-pedido',          texto: 'Mi pedido', opciones: { exact: false } }
  ];

  readonly enlacesAdmin: Enlace[] = [
    { ruta: '/admin/vendedores', texto: 'Vendedores', opciones: { exact: false } },
    { ruta: '/admin/categorias', texto: 'Categorías', opciones: { exact: false } }
  ];

  private subs: Subscription[] = [];

  constructor(
    private carritoService: CarritoService,
    private authService: AuthService,
    private temaService: TemaService,
    private router: Router
  ) {}

  ngOnInit(): void {
    this.subs.push(
      this.carritoService.totalItems$.subscribe(total => {
        this.totalItems = total;
      })
    );

    this.subs.push(
      this.authService.loggedIn$.subscribe(loggedIn => {
        this.isLoggedIn = loggedIn;
        this.nombreVendedor = this.authService.getNombre() ?? '';
        // Solo para mostrar u ocultar el enlace; el backend es el que decide
        this.esAdmin = loggedIn && this.authService.esAdmin();
      })
    );

    // Por suscripción y no leyendo `temaService.esOscuro` una vez: el tema
    // puede cambiar sin que nadie toque el botón, cuando el cliente nunca ha
    // elegido y cambia el tema de su sistema con la pestaña abierta.
    this.subs.push(
      this.temaService.tema$.subscribe(tema => {
        this.esOscuro = tema === 'oscuro';
      })
    );

    // El panel se cierra al navegar.
    //
    // Se escucha al router y no se pone un (click) en cada enlace por dos
    // razones: un (click) por enlace se olvida al agregar uno nuevo, y además
    // no cubre el botón de atrás del navegador, que también cambia de
    // pantalla con el panel abierto.
    this.subs.push(
      this.router.events
        .pipe(filter(e => e instanceof NavigationEnd))
        .subscribe(() => this.cerrarMenu())
    );
  }

  alternarMenu(): void {
    this.menuAbierto ? this.cerrarMenu() : this.abrirMenu();
  }

  abrirMenu(): void {
    this.menuAbierto = true;
    // Con el panel abierto, la página de atrás no debe moverse: en celular el
    // dedo que quiere recorrer la lista de enlaces acaba desplazando el
    // catálogo que está detrás.
    document.body.style.overflow = 'hidden';
  }

  cerrarMenu(): void {
    this.menuAbierto = false;
    document.body.style.overflow = '';
  }

  @HostListener('document:keydown.escape')
  alPresionarEscape(): void {
    this.cerrarMenu();
  }

  /**
   * Al ensanchar la ventana más allá de 1024 px, el panel se cierra.
   *
   * Sin esto: se abre el panel en 800 px, se ensancha la ventana, el panel
   * desaparece porque lleva `lg:hidden`... pero `menuAbierto` sigue en true y
   * el `overflow: hidden` sigue puesto en el <body>. La página se queda sin
   * poder desplazarse y no hay nada visible que lo explique.
   *
   * 1024 es el valor de `lg` en tailwind.config.js. Si ese cambia, este
   * también.
   */
  @HostListener('window:resize')
  alCambiarElTamano(): void {
    if (this.menuAbierto && window.innerWidth >= 1024) this.cerrarMenu();
  }

  alternarTema(): void {
    this.temaService.alternar();
  }

  logout(): void {
    this.cerrarMenu();
    this.authService.logout();
    this.router.navigate(['/catalogo']);
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());

    // Si el componente se destruye con el panel abierto, la página se
    // quedaría sin poder desplazarse para siempre.
    document.body.style.overflow = '';
  }
}
