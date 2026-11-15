import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterModule } from '@angular/router';
import { NavbarComponent } from './components/navbar/navbar.component';
import { ImagenPipe } from '../core/pipes/imagen.pipe';

@NgModule({
  declarations: [
    NavbarComponent,
    ImagenPipe
  ],
  imports: [
    CommonModule,
    RouterModule
  ],
  exports: [
    NavbarComponent,
    CommonModule,
    RouterModule,
    ImagenPipe
  ]
})
export class SharedModule { }