import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
import { PagoComponent } from './pago.component';

const routes: Routes = [
  // El vendedor va en la ruta porque cada grupo del carrito es un pedido
  // aparte: se paga uno a la vez, igual que se manda un WhatsApp por cada uno.
  { path: ':vendedorId', component: PagoComponent },
  { path: '', redirectTo: '/carrito', pathMatch: 'full' }
];

@NgModule({
  declarations: [PagoComponent],
  imports: [
    CommonModule,
    // ngModel vive aquí; sin esto los campos del formulario no enlazan
    FormsModule,
    // app-icono y app-migas vienen de aquí
    SharedModule,
    RouterModule.forChild(routes)
  ]
})
export class PagoModule { }
