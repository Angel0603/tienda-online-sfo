import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SharedModule } from '../../shared/shared.module';
import { DashboardComponent } from './pages/dashboard/dashboard.component';
import { ListaPedidosComponent } from './pages/lista-pedidos/lista-pedidos.component';
import { PedidoCardComponent } from './components/pedido-card/pedido-card.component';
import { GestionProductosComponent } from './pages/gestion-productos/gestion-productos.component';
import { SelectorCategoriasComponent } from './components/selector-categorias/selector-categorias.component';
import { MiPerfilComponent } from './pages/mi-perfil/mi-perfil.component';
import { HorarioSemanaComponent } from './components/horario-semana/horario-semana.component';
import { ProductoVariantesComponent } from './pages/producto-variantes/producto-variantes.component';
import { MapaPuntoModule } from '../../shared/components/mapa-punto/mapa-punto.module';

// La gestión de categorías del vendedor se quitó: el catálogo es del sistema y
// lo administra el dueño de la tienda. El vendedor ahora busca y elige entre las
// categorías existentes, desde el formulario de productos.
const routes: Routes = [
  { path: '', component: DashboardComponent },
  { path: 'pedidos', component: ListaPedidosComponent },
  // Las opciones de entrega ya no se capturan: salen de los locales y del
  // reparto del perfil. Quien tenga guardado el enlace viejo va ahí.
  { path: 'entregas', redirectTo: 'perfil' },
  { path: 'productos', component: GestionProductosComponent },
  // Alta y edición de un producto con sus colores, tallas o medidas.
  // Con ?grupo=<id> edita uno que ya existe.
  { path: 'producto', component: ProductoVariantesComponent },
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
    GestionProductosComponent,
    SelectorCategoriasComponent,
    MiPerfilComponent,
    HorarioSemanaComponent,
    ProductoVariantesComponent
  ],
  imports: [
    SharedModule,
    FormsModule,
    MapaPuntoModule,
    RouterModule.forChild(routes)
  ]
})
export class VendedorModule { }
