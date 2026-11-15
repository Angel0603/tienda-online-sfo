import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SharedModule } from '../../shared/shared.module';
import { DashboardComponent } from './pages/dashboard/dashboard.component';
import { ListaPedidosComponent } from './pages/lista-pedidos/lista-pedidos.component';
import { PedidoCardComponent } from './components/pedido-card/pedido-card.component';
import { OpcionesEntregaComponent } from './pages/opciones-entrega/opciones-entrega.component';
import { GestionProductosComponent } from './pages/gestion-productos/gestion-productos.component';
import { SelectorCategoriasComponent } from './components/selector-categorias/selector-categorias.component';
import { MiPerfilComponent } from './pages/mi-perfil/mi-perfil.component';
import { HorarioSemanaComponent } from './components/horario-semana/horario-semana.component';

// La gestión de categorías del vendedor se quitó: el catálogo es del sistema y
// lo administra el dueño de la tienda. El vendedor ahora busca y elige entre las
// categorías existentes, desde el formulario de productos.
const routes: Routes = [
  { path: '', component: DashboardComponent },
  { path: 'pedidos', component: ListaPedidosComponent },
  { path: 'entregas', component: OpcionesEntregaComponent },
  { path: 'productos', component: GestionProductosComponent },
  { path: 'perfil', component: MiPerfilComponent },
  // Quien tenga guardado el enlace viejo va a sus productos, que es donde
  // ahora se eligen las categorías, en vez de toparse con un 404.
  { path: 'categorias', redirectTo: 'productos' }
];

@NgModule({
  declarations: [
    DashboardComponent,
    ListaPedidosComponent,
    PedidoCardComponent,
    OpcionesEntregaComponent,
    GestionProductosComponent,
    SelectorCategoriasComponent,
    MiPerfilComponent,
    HorarioSemanaComponent
  ],
  imports: [
    SharedModule,
    FormsModule,
    RouterModule.forChild(routes)
  ]
})
export class VendedorModule { }
