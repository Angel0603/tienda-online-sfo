import { Component, OnInit } from '@angular/core';
import { Producto } from '../../../../core/models/producto.model';
import { ProductosService, ProductosPaginados } from '../../../../core/services/productos.service';
import { Categoria } from '../../../../core/models/categoria.model';
import { CategoriasService } from '../../../../core/services/categorias.service';

@Component({
  selector: 'app-lista-productos',
  templateUrl: './lista-productos.component.html',
  styleUrls: ['./lista-productos.component.scss']
})
export class ListaProductosComponent implements OnInit {
  productos: Producto[] = [];
  categorias: Categoria[] = [];
  categoriaSeleccionada: string | undefined;
  cargando = true;
  error = '';

  // Paginación
  paginaActual = 1;
  porPagina = 20;
  total = 0;
  totalPaginas = 1;

  // Caché: clave = "categoriaId_pagina"
  private cache = new Map<string, ProductosPaginados>();

  constructor(
    private productosService: ProductosService,
    private categoriasService: CategoriasService
  ) {}

  ngOnInit(): void {
    this.cargarCategorias();
  }

  cargarCategorias(): void {
    this.categoriasService.getAll().subscribe({
      next: (categorias) => {
        this.categorias = categorias;
        // Seleccionar la primera categoría automáticamente
        if (categorias.length > 0) {
          this.categoriaSeleccionada = categorias[0].id;
          this.cargar();
        }
      }
    });
  }

  cargar(): void {
    if (!this.categoriaSeleccionada) return;

    const clave = `${this.categoriaSeleccionada}_${this.paginaActual}`;

    // Si ya está en caché usar directamente sin petición
    if (this.cache.has(clave)) {
      const cached = this.cache.get(clave)!;
      this.productos = cached.datos;
      this.total = cached.total;
      this.totalPaginas = cached.totalPaginas;
      this.cargando = false;
      return;
    }

    // Si no está en caché hacer petición al servidor
    this.cargando = true;
    this.productosService.getAll(
      this.paginaActual,
      this.porPagina,
      this.categoriaSeleccionada
    ).subscribe({
      next: (res: ProductosPaginados) => {
        this.cache.set(clave, res);
        this.productos = res.datos;
        this.total = res.total;
        this.totalPaginas = res.totalPaginas;
        this.cargando = false;
      },
      error: () => {
        this.error = 'No se pudieron cargar los productos. Intenta más tarde.';
        this.cargando = false;
      }
    });
  }

  filtrarPorCategoria(categoriaId: string): void {
    if (categoriaId === this.categoriaSeleccionada) return; // Ya estás en esa categoría
    this.categoriaSeleccionada = categoriaId;
    this.paginaActual = 1;
    this.cargar();
  }

  cambiarPagina(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginas) return;
    this.paginaActual = pagina;
    this.cargar();
  }
}