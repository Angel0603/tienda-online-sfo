import { Component, EventEmitter, Input, Output } from '@angular/core';
import {
  HorarioDia,
  NOMBRES_DIA,
  ORDEN_SEMANA,
  horariosVacios
} from '../../../../core/models/perfil.model';

/**
 * Los siete días con un interruptor cada uno.
 *
 * Se usa igual para el horario de un local y para los días de reparto: son la
 * misma forma y el mismo formato, y así los dos se ven y se guardan parejo.
 */
@Component({
  selector: 'app-horario-semana',
  templateUrl: './horario-semana.component.html',
  styleUrls: ['./horario-semana.component.scss']
})
export class HorarioSemanaComponent {
  /** Qué se está configurando, para que las etiquetas digan lo correcto. */
  @Input() modo: 'local' | 'entrega' = 'local';

  @Input() set horarios(valor: HorarioDia[] | null | undefined) {
    // Se normaliza a siete días en orden: si llegan menos, el resto del
    // componente no tiene que preocuparse por los que faltan.
    const recibidos = valor || [];
    this.dias = [0, 1, 2, 3, 4, 5, 6].map(d =>
      recibidos.find(h => h.dia === d) ?? horariosVacios()[d]
    );
  }

  @Output() cambio = new EventEmitter<HorarioDia[]>();

  dias: HorarioDia[] = horariosVacios();

  readonly orden = ORDEN_SEMANA;
  readonly nombres = NOMBRES_DIA;

  get etiquetaAbierto(): string {
    return this.modo === 'entrega' ? 'Reparto' : 'Abierto';
  }

  get ayudaAviso(): string {
    return this.modo === 'entrega'
      ? 'Ej: solo colonias cercanas, hoy no hay reparto'
      : 'Ej: abrimos mañana a las 9, cerramos de 2 a 4';
  }

  alternar(dia: HorarioDia): void {
    dia.abierto = !dia.abierto;

    // Al abrir un día sin horas se proponen las más comunes, para que el
    // vendedor no tenga que escribirlas siete veces
    if (dia.abierto && !dia.abre && !dia.cierra) {
      const ejemplo = this.primeroAbierto(dia.dia);
      dia.abre = ejemplo?.abre || '09:00';
      dia.cierra = ejemplo?.cierra || '20:00';
    }

    this.avisar();
  }

  /** El primer día ya configurado, para copiarle las horas. */
  private primeroAbierto(excepto: number): HorarioDia | undefined {
    return this.dias.find(d => d.dia !== excepto && d.abierto && !!d.abre);
  }

  /**
   * Copia las horas de este día a todos los demás que estén abiertos.
   * Casi todos los negocios abren igual toda la semana, y escribirlo siete
   * veces es la clase de trabajo que hace que nadie llene su perfil.
   */
  copiarATodos(dia: HorarioDia): void {
    this.dias.forEach(d => {
      if (d.dia !== dia.dia && d.abierto) {
        d.abre = dia.abre;
        d.cierra = dia.cierra;
      }
    });
    this.avisar();
  }

  avisar(): void {
    this.cambio.emit(this.dias.map(d => ({ ...d })));
  }

  get algunoAbierto(): boolean {
    return this.dias.some(d => d.abierto);
  }
}
