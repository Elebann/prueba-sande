import { Component, OnInit, signal, inject, output, input } from '@angular/core';
import { Subject, debounceTime, distinctUntilChanged } from 'rxjs';
import { FormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { ProveedorService } from '../core/services/proveedor.service';
import { MarcaService } from '../core/services/marca.service';
import { Proveedor, Marca } from '../core/models/producto.models';

export interface BuscarEvent {
  idEntidad: number;
  marca?: string;
  minClientes: number;
  tipos: string;
  situaciones: string;
}

@Component({
  selector: 'app-toolbar',
  imports: [
    FormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatChipsModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatTooltipModule,
    MatProgressSpinnerModule,
  ],
  templateUrl: './toolbar.component.html',
  styleUrl: './toolbar.component.scss',
})
export class Toolbar implements OnInit {
  private proveedorSvc = inject(ProveedorService);
  private marcaSvc = inject(MarcaService);

  buscar = output<BuscarEvent>();
  guardar = output<void>();
  exportar = output<void>();
  importar = output<File>();

  canSave = input<boolean>(false);
  saving = input<boolean>(false);
  hasRows = input<boolean>(false);

  private marcaQuery = new Subject<string>();
  private proveedorQuery = new Subject<string>();

  marcaInput = '';
  proveedorInput = '';
  minClientes = 0;

  marcas = signal<Marca[]>([]);
  proveedores = signal<Proveedor[]>([]);
  selectedMarca = signal<string | null>(null);
  selectedProveedor = signal<Proveedor | null>(null);
  showProveedorList = signal(false);

  tipos = ['G', 'P', 'R', 'S'];
  tiposSel = signal<Set<string>>(new Set(['G', 'P', 'R', 'S']));
  sits = ['#', 'A', 'C', 'D', 'I'];
  sitsSel = signal<Set<string>>(new Set(['#', 'A', 'C', 'D', 'I']));

  constructor() {
    this.marcaQuery.pipe(debounceTime(300), distinctUntilChanged()).subscribe((q) => this.buscarMarcas(q));
    this.proveedorQuery.pipe(debounceTime(300), distinctUntilChanged()).subscribe((q) => this.buscarProveedores(q));
  }

  ngOnInit() {
    this.buscarMarcas('');
    this.buscarProveedores('');
  }

  onMarcaInputEvent(event: Event) {
    this.onMarcaInput((event.target as HTMLInputElement).value);
  }

  onMarcaInput(value: string) {
    this.marcaInput = value;
    this.selectedMarca.set(null);
    this.marcaQuery.next(value);
  }
  buscarMarcas(q: string) {
    this.marcaSvc.getMarca(q, this.selectedProveedor()?.idEntidad).subscribe((res) => this.marcas.set(res));
  }
  onMarcaSelected(marca: string) {
    const encontrada = this.marcas().find((m) => m.marca === marca);
    this.selectedMarca.set(encontrada?.marca ?? marca);
    this.marcaInput = marca;
  }

  onProveedorInput(value: string) {
    this.proveedorInput = value;
    this.selectedProveedor.set(null);
    this.proveedorQuery.next(value);
  }
  buscarProveedores(q: string) {
    this.proveedorSvc.buscar(q).subscribe((res) => this.proveedores.set(res));
  }
  seleccionarProveedor(p: Proveedor) {
    this.selectedProveedor.set(p);
    this.proveedorInput = p.abreviacion;
    this.showProveedorList.set(false);
    this.buscarMarcas(this.marcaInput);
  }

  toggleTipo(t: string) {
    const s = new Set(this.tiposSel());
    if (s.has(t)) s.delete(t);
    else s.add(t);
    this.tiposSel.set(s);
  }
  toggleSit(s: string) {
    const set = new Set(this.sitsSel());
    if (set.has(s)) set.delete(s);
    else set.add(s);
    this.sitsSel.set(set);
  }

  onFileSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (file) this.importar.emit(file);
    input.value = '';
  }

  consultar() {
    let prov = this.selectedProveedor();
    if (!prov) {
      const match = this.proveedores().find(
        (p) => p.abreviacion.toLowerCase() === this.proveedorInput.trim().toLowerCase(),
      );
      if (match) {
        this.selectedProveedor.set(match);
        prov = match;
      } else if (this.proveedores().length === 1) {
        this.selectedProveedor.set(this.proveedores()[0]);
        prov = this.proveedores()[0];
      }
    }
    if (!prov) {
      alert('Seleccione un proveedor de la lista.');
      return;
    }
    this.buscar.emit({
      idEntidad: prov.idEntidad,
      marca: this.selectedMarca() || this.marcaInput || undefined,
      minClientes: Number(this.minClientes) || 0,
      tipos: [...this.tiposSel()].join(','),
      situaciones: [...this.sitsSel()].join(','),
    });
  }
}