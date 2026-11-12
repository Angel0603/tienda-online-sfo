import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SharedModule } from '../../shared/shared.module';
import { DashboardComponent } from './pages/dashboard/dashboard.component';
import { ListaPedidosComponent } from './pages/lista-pedidos/lista-pedidos.component';
import { PedidoCardComponent } from './components/pedido-card/pedido-card.component';
import { OpcionesEntregaComponent } from './pages/opciones-entrega/opciones-entrega.component';
import { GestionProductosComponent } from './pages/gestion-productos/gestion-productos.component';
import { GestionCategoriasComponent } from './pages/gestion-categorias/gestion-categorias.component';

const routes: Routes = [
  { path: '', component: DashboardComponent },
  { path: 'pedidos', component: ListaPedidosComponent },
  { path: 'entregas', component: OpcionesEntregaComponent },
  { path: 'productos', component: GestionProductosComponent },
  { path: 'categorias', component: GestionCategoriasComponent }
];

@NgModule({
  declarations: [
    DashboardComponent,
    ListaPedidosComponent,
    PedidoCardComponent,
    OpcionesEntregaComponent,
    GestionProductosComponent,
    GestionCategoriasComponent
  ],
  imports: [
    SharedModule,
    FormsModule,
    RouterModule.forChild(routes)
  ]
})
export class VendedorModule { }