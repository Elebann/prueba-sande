import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Marca } from '../models/producto.models';

@Service()
export class MarcaService {
  private http = inject(HttpClient);
  URLBase = environment.apiUrl + '/api/marcas';

  getMarca(q: string, idEntidad?: number): Observable<Marca[]> {
    const params: Record<string, string | number> = { q };
    if (idEntidad != null) params['idEntidad'] = idEntidad;
    return this.http.get<Marca[]>(this.URLBase, { params });
  }
}