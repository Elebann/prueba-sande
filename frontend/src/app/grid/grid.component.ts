import { Component, signal, inject, input, output, computed } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  Subject,
  ReplaySubject,
  EMPTY,
  catchError,
  debounceTime,
  distinctUntilChanged,
  finalize,
  groupBy,
  map,
  mergeMap,
  of,
  switchMap,
} from 'rxjs';
import { FormsModule } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';

import { ProductoService } from '../core/services/producto.service';
import { ProductoPrincipal, RowState } from '../core/models/producto.models';

export interface UnificacionPayload {
  idProductoOrigen: number;
  idEntidadOrigen: number;
  idProductoDestino: number;
}

@Component({
  selector: 'app-grid',
  imports: [
    FormsModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatTableModule,
    MatTooltipModule,
  ],
  templateUrl: './grid.component.html',
  styleUrl: './grid.component.scss',
})
export class Grid {
  private productoSvc = inject(ProductoService);

  rows = input.required<RowState[]>();
  saving = input<boolean>(false);

  guardar = output<UnificacionPayload[]>();
  rowChange = output<{
    idProducto: number;
    codigoN: string;
    destId: number | null;
    principal: ProductoPrincipal | null;
  }>();

  principalOptions = signal<Record<number, ProductoPrincipal[]>>({});
  principalLoading = signal<Record<number, boolean>>({});
  lastPrincipal = signal<ProductoPrincipal | null>(null);

  private codigoQuery = new Subject<{ row: RowState; value: string }>();

  displayedColumns = [
    'seccion',
    'categoria',
    'codigo',
    'code',
    'producto',
    'nClientes',
    'tipo',
    'situacion',
    'fui',
    'marca',
    'codigoN',
    'destino',
  ];

  canSave = computed(() =>
    this.rows().some((r) => r.destId != null || (r.codigoN ?? '').trim().length > 0),
  );

  constructor() {
    // Debounce por fila: escribir en una fila no cancela la busqueda de otra y
    // switchMap descarta la consulta HTTP anterior de esa misma fila.
    this.codigoQuery
      .pipe(
        groupBy(({ row }) => row.idProducto, { connector: () => new ReplaySubject(1) }),
        mergeMap((grupo$) =>
          grupo$.pipe(
            debounceTime(350),
            distinctUntilChanged((a, b) => a.value === b.value),
            switchMap(({ row, value }) => {
              const id = row.idProducto;
              if (value.trim().length < 2) {
                this.principalOptions.update((m) => ({ ...m, [id]: [] }));
                this.principalLoading.update((m) => ({ ...m, [id]: false }));
                return EMPTY;
              }
              this.principalLoading.update((m) => ({ ...m, [id]: true }));
              return this.productoSvc.buscarPrincipales(value, id, row.idEntidad).pipe(
                map((res) => {
                  const last = this.lastPrincipal();
                  return {
                    id,
                    options: last ? res.filter((p) => p.idProducto !== last.idProducto) : res,
                  };
                }),
                catchError(() => of({ id, options: [] as ProductoPrincipal[] })),
                finalize(() => this.principalLoading.update((m) => ({ ...m, [id]: false }))),
              );
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe(({ id, options }) =>
        this.principalOptions.update((m) => ({ ...m, [id]: options })),
      );
  }

  // Evita que mat-table destruya y recree el <input> al actualizar la señal de filas.
  trackByProducto = (_: number, row: RowState): number => row.idProducto;

  onCodigoNInput(row: RowState, value: string) {
    // Editar el texto invalida siempre la seleccion anterior: sin esto se podia
    // guardar un destino antiguo con un codigo N distinto del mostrado.
    if (row.destId != null) {
      row.destId = undefined;
      row.principal = undefined;
    }
    row.codigoN = value;
    if (!value.trim()) {
      this.principalOptions.update((m) => ({ ...m, [row.idProducto]: [] }));
    }
    this.emitRow(row);
    this.codigoQuery.next({ row, value });
  }

  clearSelection(row: RowState) {
    row.codigoN = '';
    row.destId = undefined;
    row.principal = undefined;
    this.principalOptions.update((m) => ({ ...m, [row.idProducto]: [] }));
    this.emitRow(row);
  }

  onPrincipalSelected(row: RowState, codigo: string) {
    const ultimo = this.lastPrincipal();
    const p =
      this.principalOptions()[row.idProducto]?.find((x) => x.codigo === codigo) ??
      (ultimo?.codigo === codigo ? ultimo : null);
    if (!p) return;
    row.codigoN = p.codigo;
    row.destId = p.idProducto;
    row.principal = p;
    this.lastPrincipal.set(p);
    this.principalOptions.update((m) => ({ ...m, [row.idProducto]: [] }));
    this.emitRow(row);
  }

  private emitRow(row: RowState) {
    this.rowChange.emit({
      idProducto: row.idProducto,
      codigoN: row.codigoN ?? '',
      destId: row.destId ?? null,
      principal: row.principal ?? null,
    });
  }

  getPrincipal(row: RowState): ProductoPrincipal | null {
    return row.principal ?? null;
  }

  guardarClick() {
    const unifs = this.rows()
      .filter((r) => r.destId != null)
      .map((r) => ({
        idProductoOrigen: r.idProducto,
        idEntidadOrigen: r.idEntidad,
        idProductoDestino: r.destId as number,
      }));
    if (unifs.length === 0) return;
    this.guardar.emit(unifs);
  }
}