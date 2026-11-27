import { Service, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { Proveedor } from '../models/producto.models';

@Service()
export class ProveedorService {
  private http = inject(HttpClient);
  URLBase = environment.apiUrl + '/api/proveedores';

  buscar(q: string): Observable<Proveedor[]> {
    return this.http.get<Proveedor[]>(this.URLBase, { params: { q } });
  }
}