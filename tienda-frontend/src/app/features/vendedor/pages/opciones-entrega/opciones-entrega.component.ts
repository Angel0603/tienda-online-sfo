import { Component, OnInit } from '@angular/core';
import { OpcionEntrega, TipoEntrega } from '../../../../core/models/opcion-entrega.model';
import { OpcionesEntregaService } from '../../../../core/services/opciones-entrega.service';
import { AuthService } from '../../../../core/services/auth.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-opciones-entrega',
  templateUrl: './opciones-entrega.component.html',
  styleUrls: ['./opciones-entrega.component.scss']
})
export class OpcionesEntregaComponent implements OnInit {
  opciones: OpcionEntrega[] = [];
  mostrarFormulario = false;
  editando = false;
  editandoId = '';

  form: Partial<OpcionEntrega> = {
    nombre: '',
    descripcion: '',
    tipo: 'RecogerEnTienda',
    activa: true
  };

  constructor(
    private opcionesService: OpcionesEntregaService,
    private authService: AuthService,
    private notificaciones: NotificacionesService
  ) { }

  ngOnInit(): void {
    this.cargar();
  }

  cargar(): void {
    const vendedorId = this.authService.getVendedorId() ?? '';
    this.opcionesService.getByVendedor(vendedorId).subscribe({
      next: (opciones) => this.opciones = opciones
    });
  }

  abrirFormulario(): void {
    this.mostrarFormulario = true;
    this.editando = false;
    this.form = { nombre: '', descripcion: '', tipo: 'RecogerEnTienda', activa: true };
  }

  editar(opcion: OpcionEntrega): void {
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = opcion.id;
    this.form = { ...opcion };
  }

  guardar(): void {
    if (!this.form.nombre || !this.form.descripcion) {
      this.notificaciones.advertencia('El nombre y descripción son obligatorios.');
      return;
    }

    if (this.editando) {
      this.opcionesService.actualizar(this.editandoId, this.form).subscribe({
        next: () => {
          this.notificaciones.exito('Opción de entrega actualizada correctamente.');
          this.cargar();
          this.cancelar();
        },
        error: () => this.notificaciones.error('No se pudo actualizar la opción de entrega.')
      });
    } else {
      this.opcionesService.crear(this.form).subscribe({
        next: () => {
          this.notificaciones.exito('Opción de entrega agregada correctamente.');
          this.cargar();
          this.cancelar();
        },
        error: () => this.notificaciones.error('No se pudo agregar la opción de entrega.')
      });
    }
  }

  toggle(opcion: OpcionEntrega): void {
    this.opcionesService.toggleActiva(opcion.id).subscribe({
      next: (res) => {
        opcion.activa = res.activa;
      }
    });
  }

  async eliminar(id: string, nombre: string): Promise<void> {
    const confirmado = await this.notificaciones.confirmarEliminar(nombre);
    if (!confirmado) return;

    this.opcionesService.eliminar(id).subscribe({
      next: () => {
        this.notificaciones.exito('Opción de entrega eliminada correctamente.');
        this.cargar();
      },
      error: () => this.notificaciones.error('No se pudo eliminar la opción de entrega.')
    });
  }

  cancelar(): void {
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
  }
}