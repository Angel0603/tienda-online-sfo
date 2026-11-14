import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule, Routes } from '@angular/router';
import { GestionVendedoresComponent } from './pages/gestion-vendedores/gestion-vendedores.component';
import { GestionCategoriasComponent } from './pages/gestion-categorias/gestion-categorias.component';

const routes: Routes = [
  { path: '', redirectTo: 'vendedores', pathMatch: 'full' },
  { path: 'vendedores', component: GestionVendedoresComponent },
  { path: 'categorias', component: GestionCategoriasComponent }
];

/**
 * Panel de administración. La ruta /admin ya está protegida por adminGuard en
 * app-routing, y cada endpoint del backend exige además el rol Admin.
 *
 * Importa CommonModule y FormsModule directamente en vez de SharedModule para
 * no acoplarse a lo que ese módulo exporte.
 */
@NgModule({
  declarations: [
    GestionVendedoresComponent,
    GestionCategoriasComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    RouterModule.forChild(routes)
  ]
})
export class AdminModule { }
