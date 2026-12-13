import { environment } from '../../environments/environment';

// fetch() instead of HttpClient: detected, but not linked to an endpoint.
export async function checkHealth(): Promise<boolean> {
  const response = await fetch(`${environment.apiUrl}/health`);
  return response.ok;
}
