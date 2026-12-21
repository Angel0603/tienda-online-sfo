import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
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
 * Importa SharedModule por los componentes compartidos de interfaz
 * (app-icono, migas). CommonModule y FormsModule se mantienen explícitos
 * aunque SharedModule los reexporte, para no depender de ese detalle.
 */
@NgModule({
  declarations: [
    GestionVendedoresComponent,
    GestionCategoriasComponent
  ],
  imports: [
    CommonModule,
    FormsModule,
    SharedModule,
    RouterModule.forChild(routes)
  ]
})
export class AdminModule { }
