import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from '../services/auth.service';

export const authGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (authService.isLoggedIn()) {
    return true;
  }

  router.navigate(['/auth']);
  return false;
};

/**
 * Rutas del panel de administración. Es solo cosmético: evita que un vendedor
 * entre a una pantalla que de todas formas el backend le rechazaría. La
 * seguridad real está en [Authorize(Roles = "Admin")] del backend.
 */
export const adminGuard: CanActivateFn = () => {
  const authService = inject(AuthService);
  const router = inject(Router);

  if (!authService.isLoggedIn()) {
    router.navigate(['/auth']);
    return false;
  }

  if (authService.esAdmin()) {
    return true;
  }

  // Un vendedor sin permisos va a su propio panel, no a la pantalla de login
  router.navigate(['/vendedor']);
  return false;
};
