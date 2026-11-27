import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { SharedModule } from '../../shared/shared.module';
import { ListaProductosComponent } from './pages/lista-productos/lista-productos.component';
import { DetalleProductoComponent } from './pages/detalle-producto/detalle-producto.component';
import { ProductoCardComponent } from './components/producto-card/producto-card.component';
import { BuscadorComponent } from './components/buscador/buscador.component';

const routes: Routes = [
  { path: '', component: ListaProductosComponent },
  { path: ':id', component: DetalleProductoComponent }
];

@NgModule({
  declarations: [
    ListaProductosComponent,
    DetalleProductoComponent,
    ProductoCardComponent,
    BuscadorComponent
  ],
  imports: [
    SharedModule,
    // El buscador usa ngModel, y SharedModule no exporta FormsModule
    FormsModule,
    RouterModule.forChild(routes)
  ]
})
export class CatalogoModule { }