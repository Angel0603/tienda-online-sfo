import { Component, OnInit } from '@angular/core';
import { Categoria } from '../../../../core/models/categoria.model';
import { CategoriasService } from '../../../../core/services/categorias.service';
import { AuthService } from '../../../../core/services/auth.service';
import { NotificacionesService } from '../../../../core/services/notificaciones.service';

@Component({
  selector: 'app-gestion-categorias',
  templateUrl: './gestion-categorias.component.html',
  styleUrls: ['./gestion-categorias.component.scss']
})
export class GestionCategoriasComponent implements OnInit {
  categorias: Categoria[] = [];
  mostrarFormulario = false;
  editando = false;
  editandoId = '';

  form: Partial<Categoria> = {
    nombre: '',
    descripcion: '',
    activa: true
  };

  constructor(
    private categoriasService: CategoriasService,
    private authService: AuthService,
    private notificaciones: NotificacionesService
  ) {}

  ngOnInit(): void {
    this.cargar();
  }

  cargar(): void {
    const vendedorId = this.authService.getVendedorId() ?? '';
    this.categoriasService.getByVendedor(vendedorId).subscribe({
      next: (categorias) => this.categorias = categorias
    });
  }

  abrirFormulario(): void {
    this.mostrarFormulario = true;
    this.editando = false;
    this.form = { nombre: '', descripcion: '', activa: true };
  }

  editar(categoria: Categoria): void {
    this.mostrarFormulario = true;
    this.editando = true;
    this.editandoId = categoria.id;
    this.form = { ...categoria };
  }

  guardar(): void {
  if (!this.form.nombre) {
    this.notificaciones.advertencia('El nombre de la categoría es obligatorio.');
    return;
  }

  if (this.editando) {
    this.categoriasService.actualizar(this.editandoId, this.form).subscribe({
      next: () => {
        this.notificaciones.exito('Categoría actualizada correctamente.');
        this.cargar();
        this.cancelar();
      },
      error: () => this.notificaciones.error('No se pudo actualizar la categoría.')
    });
  } else {
    this.categoriasService.crear(this.form).subscribe({
      next: () => {
        this.notificaciones.exito('Categoría agregada correctamente.');
        this.cargar();
        this.cancelar();
      },
      error: () => this.notificaciones.error('No se pudo agregar la categoría.')
    });
  }
}

  async eliminar(id: string, nombre: string): Promise<void> {
  const confirmado = await this.notificaciones.confirmarEliminar(nombre);
  if (!confirmado) return;

  this.categoriasService.eliminar(id).subscribe({
    next: () => {
      this.notificaciones.exito('Categoría eliminada correctamente.');
      this.cargar();
    },
    error: () => this.notificaciones.error('No se pudo eliminar la categoría.')
  });
}

  cancelar(): void {
    this.mostrarFormulario = false;
    this.editando = false;
    this.editandoId = '';
  }
}