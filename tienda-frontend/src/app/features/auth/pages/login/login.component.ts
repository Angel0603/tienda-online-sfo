import { Component } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../../../../core/services/auth.service';

@Component({
  selector: 'app-login',
  templateUrl: './login.component.html',
  styleUrls: ['./login.component.scss']
})
export class LoginComponent {
  email = '';
  password = '';
  cargando = false;
  errorEmail = false;
  errorPassword = false;
  errorGeneral = '';

  constructor(
    private authService: AuthService,
    private router: Router
  ) {}

  login(): void {
    this.errorEmail = false;
    this.errorPassword = false;
    this.errorGeneral = '';

    if (!this.email || !this.email.includes('@')) {
      this.errorEmail = true;
      return;
    }

    if (!this.password) {
      this.errorPassword = true;
      return;
    }

    this.cargando = true;

    this.authService.login(this.email, this.password).subscribe({
      next: () => {
        this.cargando = false;
        this.router.navigate(['/vendedor']);
      },
      error: (err) => {
        this.cargando = false;
        this.errorGeneral = 'Correo o contraseña incorrectos';
      }
    });
  }
}