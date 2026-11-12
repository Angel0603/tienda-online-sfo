import { Component, OnInit, OnDestroy } from '@angular/core';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { CarritoService } from '../../../core/services/carrito.service';
import { AuthService } from '../../../core/services/auth.service';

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
  private subs: Subscription[] = [];

  constructor(
    private carritoService: CarritoService,
    private authService: AuthService,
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
  }

  logout(): void {
    this.authService.logout();
    this.router.navigate(['/catalogo']);
  }

  ngOnDestroy(): void {
    this.subs.forEach(s => s.unsubscribe());
  }
}
