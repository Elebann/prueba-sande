import { Component, signal, effect, inject, computed } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { httpResource } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ProductoService } from './core/services/producto.service';
import { environment } from '../environments/environment';
import { RowState, ProductoPrincipal } from './core/models/producto.models';
import { Toolbar, BuscarEvent } from './toolbar/toolbar.component';
import { Grid } from './grid/grid.component';

@Component({
  selector: 'app-root',
  imports: [FormsModule, MatProgressSpinnerModule, Toolbar, Grid],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  private productoSvc = inject(ProductoService);

  rows = signal<RowState[]>([]);
  total = signal(0);
  saving = signal(false);
  mensaje = signal('');

  URLBase = environment.apiUrl + '/api/productos';

  private consultaReq = signal<string | null>(null);
  consultaResource = httpResource<{ total: number; items: RowState[] }>(() => {
    const url = this.consultaReq();
    return url ?? undefined;
  });

  canSave = computed(() =>
    this.rows().some((r) => r.destId != null || (r.codigoN ?? '').trim().length > 0),
  );
  hasRows = computed(() => this.rows().length > 0);

  constructor() {
    effect(() => {
      const v = this.consultaResource.value();
      if (v) {
        this.rows.set(v.items);
        this.total.set(v.total);
      }
    });
  }

  onBuscar(ev: BuscarEvent) {
    this.mensaje.set('');
    const params = new URLSearchParams();
    params.set('idEntidad', String(ev.idEntidad));
    if (ev.marca) params.set('marca', ev.marca);
    params.set('minClientes', String(Number(ev.minClientes) || 0));
    params.set('tipos', ev.tipos);
    params.set('situaciones', ev.situaciones);
    this.consultaReq.set(this.URLBase + '/consulta?' + params.toString());
  }

  onRowChange(ev: {
    idProducto: number;
    codigoN: string;
    destId: number | null;
    principal: ProductoPrincipal | null;
  }) {
    this.rows.update((rs) =>
      rs.map((r) =>
        r.idProducto === ev.idProducto
          ? {
              ...r,
              codigoN: ev.codigoN,
              destId: ev.destId ?? undefined,
              principal: ev.principal ?? undefined,
            }
          : r,
      ),
    );
  }

  private async resolvePrincipal(fila: RowState): Promise<ProductoPrincipal | null> {
    const texto = (fila.codigoN ?? '').trim();
    if (!texto) return null;
    try {
      const opciones = await firstValueFrom(
        this.productoSvc.buscarPrincipales(texto, fila.idProducto, fila.idEntidad),
      );
      const upper = texto.toUpperCase();
      return (
        opciones.find((p) => p.codigo.toUpperCase() === upper) ??
        opciones.find((p) => p.code.toUpperCase() === upper) ??
        null
      );
    } catch {
      return null;
    }
  }

  // generar un archivo con SheetJS
  async onExportar() {
    const XLSX = await import('xlsx');
    const data = this.rows().map((r) => ({
      SECCION: r.seccion,
      CATEGORIA: r.categoria,
      CODIGO: r.codigo,
      CODE: r.code,
      PRODUCTO: r.producto,
      '#': r.nClientes,
      TIPO: r.tipo,
      SITUACION: r.situacion,
      FUI: r.fui,
      MARCA: r.marca,
      'CODIGO N': r.codigoN ?? '',
    }));
    const ws = XLSX.utils.json_to_sheet(data);
    const wb = XLSX.utils.book_new();
    XLSX.utils.book_append_sheet(wb, ws, 'Unificacion');
    XLSX.writeFile(wb, 'unificacion.xlsx');
  }

  async onImportar(file: File) {
    const reader = new FileReader();
    reader.onload = async (e) => {
      try {
        const data = new Uint8Array(e.target?.result as ArrayBuffer);
        const XLSX = await import('xlsx');
        const wb = XLSX.read(data, { type: 'array' });
        const ws = wb.Sheets[wb.SheetNames[0]];
        const json = XLSX.utils.sheet_to_json<Record<string, unknown>>(ws);

        const map = new Map<string, string>();
        for (const row of json) {
          const codigo = String(row['CODIGO'] ?? '').trim();
          const codigoN = String(row['CODIGO N'] ?? '').trim();
          if (codigo && codigoN) map.set(codigo, codigoN);
        }

        const destCodes = [...new Set(map.values())];
        const resolved = new Map<string, ProductoPrincipal>();
        const idEntidadOrigen = this.rows()[0]?.idEntidad;
        for (const code of destCodes) {
          try {
            const res = await firstValueFrom(
              this.productoSvc.buscarPrincipales(code, undefined, idEntidadOrigen),
            );
            const upper = code.toUpperCase();
            const exact =
              res.find((p) => p.codigo.toUpperCase() === upper) ??
              res.find((p) => p.code.toUpperCase() === upper);
            if (exact) resolved.set(code, exact);
          } catch {
            // El codigo se validara al guardar.
          }
        }

        let rellenadas = 0;
        let sinResolver = 0;
        this.rows.update((rs) =>
          rs.map((r) => {
            const codigoN = map.get(r.codigo);
            if (!codigoN) return r;
            const principal = resolved.get(codigoN);
            if (!principal || principal.idProducto === r.idProducto) {
              sinResolver++;
              return { ...r, codigoN };
            }
            rellenadas++;
            return { ...r, codigoN, destId: principal.idProducto, principal };
          }),
        );

        this.mensaje.set(
          `Importadas: ${map.size} asignaciones. Rellenadas: ${rellenadas}. Sin resolver: ${sinResolver}.`,
        );
      } catch {
        this.mensaje.set('Error al importar el archivo.');
      }
    };
    reader.readAsArrayBuffer(file);
  }

  async onGuardar() {
    // Un codigo N escrito a mano (o importado de Excel) no tiene destId: se resuelve
    // contra la API antes de guardar para que ninguna fila se omita en silencio.
    const pendientes = this.rows().filter((r) => (r.codigoN ?? '').trim() && r.destId == null);
    if (pendientes.length > 0) {
      this.saving.set(true);
      this.mensaje.set('Validando códigos N...');
      const resueltos = await Promise.all(
        pendientes.map(async (fila) => ({ fila, principal: await this.resolvePrincipal(fila) })),
      );
      const invalidos = resueltos.filter(
        (x) => !x.principal || x.principal.idProducto === x.fila.idProducto,
      );
      if (invalidos.length > 0) {
        this.saving.set(false);
        this.mensaje.set(
          `CODIGO N no válido en: ${invalidos.map((x) => x.fila.codigo).join(', ')}. Seleccione un código principal de la lista.`,
        );
        return;
      }
      const destinos = new Map(
        resueltos
          .filter((x) => x.principal)
          .map((x) => [x.fila.idProducto, x.principal as ProductoPrincipal]),
      );
      this.rows.update((rs) =>
        rs.map((r) => {
          const principal = destinos.get(r.idProducto);
          return principal ? { ...r, destId: principal.idProducto, principal } : r;
        }),
      );
    }

    const unifs = this.rows()
      .filter((r) => r.destId != null && r.destId !== r.idProducto)
      .map((r) => ({
        idProductoOrigen: r.idProducto,
        idEntidadOrigen: r.idEntidad,
        idProductoDestino: r.destId as number,
      }));
    if (unifs.length === 0) {
      this.mensaje.set('No hay filas con CODIGO N asignado.');
      return;
    }
    this.saving.set(true);
    this.mensaje.set('');
    this.productoSvc.unificar({ unificaciones: unifs }).subscribe({
      next: (res) => {
        this.saving.set(false);
        this.mensaje.set(`Guardado: ${res.procesadas} unificacion(es).`);
        this.consultaResource.reload();
      },
      error: (e: unknown) => {
        this.saving.set(false);
        const msg = (e as { error?: { error?: string } })?.error?.error;
        this.mensaje.set(msg || 'Error al guardar.');
      },
    });
  }
}