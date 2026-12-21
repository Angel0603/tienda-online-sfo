import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';
import {
  CarritoService, GrupoCarrito
} from '../../core/services/carrito.service';
import { VendedoresService } from '../../core/services/vendedores.service';
import { NotificacionesService } from '../../core/services/notificaciones.service';
import { Miga } from '../../shared/components/migas/migas.component';

/**
 * Pantalla de pago con tarjeta.
 *
 * ESTADO: solo la interfaz. No cobra nada todavía.
 *
 * El cobro se hará con Mercado Pago. Cuando se conecte, el botón de pagar
 * mandará estos mismos datos al backend, que creará la preferencia de pago y
 * devolverá la URL a la que hay que mandar al cliente. Por eso el formulario
 * pide ya todo lo que hace falta para crear el pedido: si se dejara para
 * después, habría que pedírselo al cliente al volver del pago, que es justo
 * cuando más gente abandona.
 */
@Component({
  selector: 'app-pago',
  templateUrl: './pago.component.html',
  styleUrls: ['./pago.component.scss']
})
export class PagoComponent implements OnInit, OnDestroy {
  grupo: GrupoCarrito | null = null;
  cargando = true;

  /** No se encontró ese vendedor en el carrito: se entró con una URL vieja. */
  sinPedido = false;

  form = {
    nombre: '',
    telefono: '',
    entrega: 'domicilio' as 'domicilio' | 'recoger',
    direccion: '',
    referencia: ''
  };

  error = '';

  private subs: Subscription[] = [];

  readonly migas: Miga[] = [
    { texto: 'Inicio', enlace: '/' },
    { texto: 'Tu carrito', enlace: '/carrito' },
    { texto: 'Pagar con tarjeta' }
  ];

  constructor(
    private ruta: ActivatedRoute,
    private router: Router,
    private carritoService: CarritoService,
    private vendedoresService: VendedoresService,
    private notificaciones: NotificacionesService
  ) { }

  ngOnInit(): void {
    const vendedorId = this.ruta.snapshot.paramMap.get('vendedorId') ?? '';

    this.subs.push(
      this.vendedoresService.getMapa().subscribe({
        next: (mapa) => {
          const grupos = this.carritoService.agrupar(mapa);
          this.grupo = grupos.find(g => g.vendedorId === vendedorId) ?? null;
          this.sinPedido = !this.grupo;
          this.cargando = false;
        },
        error: () => {
          this.cargando = false;
          this.sinPedido = true;
        }
      })
    );
  }

  get esDomicilio(): boolean {
    return this.form.entrega === 'domicilio';
  }

  /** Lo que falta para que el vendedor lo lleve a domicilio, si no se alcanza. */
  get faltaParaDomicilio(): number {
    if (!this.esDomicilio || !this.grupo) return 0;
    return this.grupo.faltaParaMinimo;
  }

  volverAlCarrito(): void {
    this.router.navigate(['/carrito']);
  }

  /**
   * Revisa lo mismo que revisará el backend cuando el cobro esté conectado.
   *
   * Se valida aquí para no mandar al cliente a Mercado Pago y traerlo de
   * vuelta con un error: una vez que sale de la página, cada viaje de ida y
   * vuelta es gente que no termina de comprar.
   */
  private revisar(): string {
    if (!this.form.nombre.trim()) return 'Escribe tu nombre.';

    const digitos = this.form.telefono.replace(/\D/g, '');
    if (digitos.length < 10) return 'Escribe tu número de WhatsApp a 10 dígitos.';

    if (this.esDomicilio && !this.form.direccion.trim()) {
      return 'Escribe a dónde te lo llevamos, o elige pasar a recogerlo.';
    }

    return '';
  }

  pagar(): void {
    this.error = this.revisar();
    if (this.error) return;

    // Aquí irá la llamada al backend que crea la preferencia de Mercado Pago
    // y devuelve la URL de pago. Mientras tanto se dice la verdad en vez de
    // fingir un cobro: un "pago exitoso" falso haría que el cliente creyera
    // que ya pagó y que el vendedor esperara un dinero que no llegó.
    this.notificaciones.advertencia(
      'El pago con tarjeta todavía no está activo. Termina tu pedido por WhatsApp.'
    );
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }
}
