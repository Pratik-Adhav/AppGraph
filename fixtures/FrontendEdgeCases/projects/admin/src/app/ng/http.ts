// Stage 7e edge cases (HTTP). @angular/common is not installed here: HttpClient is recognized from the import declaration.
import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { environment } from '../../environments/environment';

const API = 'http://localhost:5000/api';

@Injectable()
export class EdgeApi {
  constructor(private readonly http: HttpClient) {}

  // The whole URL is a parameter: not statically known.
  byUrl(url: string) {
    return this.http.get(url);
  }

  // String concatenation with a constant is folded.
  item(id: number) {
    return this.http.get(API + '/items/' + id);
  }

  // The method is not a literal.
  send(method: string) {
    return this.http.request(method, `${API}/items`);
  }

  // Depends on the build configuration: production replaces the environment file; staging's replacement is missing.
  fromEnvironment() {
    return this.http.get(`${environment.apiUrl}/env`);
  }
}
