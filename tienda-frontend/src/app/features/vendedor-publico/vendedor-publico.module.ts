import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { SharedModule } from '../../shared/shared.module';
import { PaginaVendedorComponent } from './pages/pagina-vendedor/pagina-vendedor.component';

/**
 * La página pública de un vendedor: /tienda/abarrotes-lupita
 *
 * Va en su propio módulo con carga diferida porque la abre gente que llega de
 * un enlace de WhatsApp, muchas veces con datos móviles: no tiene por qué
 * descargar el panel del vendedor para ver un horario.
 */
const routes: Routes = [
  { path: ':slug', component: PaginaVendedorComponent }
];

@NgModule({
  declarations: [PaginaVendedorComponent],
  imports: [
    SharedModule,
    RouterModule.forChild(routes)
  ]
})
export class VendedorPublicoModule { }
