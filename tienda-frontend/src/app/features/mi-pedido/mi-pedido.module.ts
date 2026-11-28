import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SharedModule } from '../../shared/shared.module';
import { MiPedidoComponent } from './mi-pedido.component';
import { MapaPuntoModule } from '../../shared/components/mapa-punto/mapa-punto.module';

const routes: Routes = [
  { path: '', component: MiPedidoComponent }
];

@NgModule({
  declarations: [MiPedidoComponent],
  imports: [
    SharedModule,
    FormsModule,
    MapaPuntoModule,
    RouterModule.forChild(routes)
  ]
})
export class MiPedidoModule { }
