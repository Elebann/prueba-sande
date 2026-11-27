export interface Proveedor {
  idEntidad: number;
  rut: string;
  abreviacion: string;
  razonSocial: string;
}

export interface Marca {
  idMarca: number;
  marca: string;
}

export interface RowState extends ProductoConsultaItem {
  destId?: number;
  principal?: ProductoPrincipal;
}

export interface ProductoConsultaItem {
  idProducto: number;
  idEntidad: number;
  seccion: string;
  categoria: string;
  codigo: string;
  code: string;
  producto: string;
  nClientes: number;
  tipo: string;
  situacion: string;
  fui: string;
  marca: string;
  stockTotal: number;
  codigoN: string | null;
}

export interface ProductoConsultaResponse {
  total: number;
  items: ProductoConsultaItem[];
}

export interface ProductoPrincipal {
  idProducto: number;
  codigo: string;
  code: string;
  proveedor: string;
  producto: string;
}

export interface UnificacionItem {
  idProductoOrigen: number;
  idEntidadOrigen: number;
  idProductoDestino: number;
}

export interface UnificarRequest {
  unificaciones: UnificacionItem[];
}