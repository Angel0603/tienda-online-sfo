import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { NavbarComponent } from './components/navbar/navbar.component';
import { MigasComponent } from './components/migas/migas.component';
import { IconoComponent } from './components/icono/icono.component';
import { ImagenPipe } from '../core/pipes/imagen.pipe';

/**
 * Lo que comparten todos los módulos de la aplicación.
 *
 * Lo que se declara aquí tiene que exportarse también, o los módulos que
 * importen SharedModule no lo verán: declarar lo registra, exportar lo pone a
 * disposición de los demás.
 */
@NgModule({
  declarations: [
    NavbarComponent,
    MigasComponent,
    IconoComponent,
    ImagenPipe
  ],
  imports: [
    CommonModule,
    RouterModule
  ],
  exports: [
    NavbarComponent,
    MigasComponent,
    IconoComponent,
    CommonModule,
    RouterModule,
    ImagenPipe
  ]
})
export class SharedModule { }
