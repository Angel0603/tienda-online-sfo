import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MapaPuntoComponent } from './mapa-punto.component';

/**
 * Módulo propio y no una declaración suelta: el mismo mapa sirve para que el
 * cliente corrija su domicilio y para que el vendedor marque sus locales.
 */
@NgModule({
  declarations: [MapaPuntoComponent],
  imports: [CommonModule],
  exports: [MapaPuntoComponent]
})
export class MapaPuntoModule { }
