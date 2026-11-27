import { Service, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import {
  ProductoConsultaResponse,
  ProductoPrincipal,
  UnificarRequest,
} from '../models/producto.models';

@Service()
export class ProductoService {
  private http = inject(HttpClient);
  URLBase = environment.apiUrl + '/api/productos';

  consultar(params: {
    idEntidad: number;
    marca?: string;
    minClientes?: number;
    tipos?: string;
    situaciones?: string;
  }): Observable<ProductoConsultaResponse> {
    let p = new HttpParams().set('idEntidad', params.idEntidad);
    if (params.marca) p = p.set('marca', params.marca);
    if (params.minClientes != null) p = p.set('minClientes', params.minClientes);
    if (params.tipos) p = p.set('tipos', params.tipos);
    if (params.situaciones) p = p.set('situaciones', params.situaciones);
    return this.http.get<ProductoConsultaResponse>(this.URLBase + '/' + 'consulta', { params: p });
  }

  buscarPrincipales(q: string, excluirId?: number, idEntidadOrigen?: number): Observable<ProductoPrincipal[]> {
    let p = new HttpParams().set('q', q);
    if (excluirId != null) p = p.set('excluirId', excluirId);
    if (idEntidadOrigen != null) p = p.set('idEntidadOrigen', idEntidadOrigen);
    return this.http.get<ProductoPrincipal[]>(this.URLBase + '/principales/buscar', { params: p });
  }

  unificar(req: UnificarRequest): Observable<{ ok: boolean; procesadas: number }> {
    return this.http.post<{ ok: boolean; procesadas: number }>(this.URLBase + '/unificar', req);
  }
}