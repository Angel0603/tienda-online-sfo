import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { authGuard, adminGuard } from './core/guards/auth.guard';

const routes: Routes = [
  {
    path: '',
    redirectTo: 'catalogo',
    pathMatch: 'full'
  },
  {
    path: 'catalogo',
    loadChildren: () =>
      import('./features/catalogo/catalogo.module').then(m => m.CatalogoModule)
  },
  {
    path: 'carrito',
    loadChildren: () =>
      import('./features/carrito/carrito.module').then(m => m.CarritoModule)
  },
  {
    path: 'pago',
    loadChildren: () =>
      import('./features/pago/pago.module').then(m => m.PagoModule)
  },
  {
    path: 'vendedor',
    loadChildren: () =>
      import('./features/vendedor/vendedor.module').then(m => m.VendedorModule),
    canActivate: [authGuard]
  },
  {
    // Panel de administración: alta de vendedores y su WhatsApp.
    // El guard solo oculta la pantalla; el backend es el que de verdad exige el rol.
    path: 'admin',
    loadChildren: () =>
      import('./features/admin/admin.module').then(m => m.AdminModule),
    canActivate: [adminGuard]
  },
  {
    path: 'auth',
    loadChildren: () =>
      import('./features/auth/auth.module').then(m => m.AuthModule)
  },
  {
    path: 'mi-pedido',
    loadChildren: () =>
      import('./features/mi-pedido/mi-pedido.module').then(m => m.MiPedidoModule)
  },
  {
    path: 'tienda',
    loadChildren: () => import('./features/vendedor-publico/vendedor-publico.module')
      .then(m => m.VendedorPublicoModule)
  },
  {
    path: '**',
    redirectTo: 'catalogo'
  },
];

@NgModule({
  imports: [RouterModule.forRoot(routes)],
  exports: [RouterModule]
})
export class AppRoutingModule { }
