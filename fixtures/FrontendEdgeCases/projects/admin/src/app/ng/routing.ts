// Stage 7c edge cases. @angular/router is not installed here: Routes, provideRouter and Router are recognized from the
// import declarations.
import { Injectable } from '@angular/core';
import { Router, Routes, provideRouter } from '@angular/router';
import { ConfigDriven } from './edge-components';

const extra = getExtraRoutes();

export const EDGE_ROUTES: Routes = [
  { path: 'known', component: ConfigDriven },
  // Not a statically known array: FE130.
  ...extra,
  // The imported file does not exist: FE132.
  { path: 'missing', loadComponent: () => import('./does-not-exist').then((m) => m.Nope) },
  // The file exists but has no such export: FE132.
  { path: 'no-export', loadChildren: () => import('./edge-components').then((m) => m.NOT_THERE) },
  // A redirect function is not evaluated: FE136.
  { path: 'computed', redirectTo: () => '/known' },
];

// Typed as Routes but mounted nowhere: FE131, no full path.
export const ORPHAN: Routes = [{ path: 'lost', component: ConfigDriven }];

export const edgeProviders = [provideRouter(EDGE_ROUTES)];

@Injectable()
export class Navigator {
  // `options` has no type and no @Inject token: FE137.
  constructor(private readonly router: Router, private readonly options) {}

  go(url: string): void {
    // Not a literal: FE134.
    void this.router.navigateByUrl(url);
    // No such route: FE135.
    void this.router.navigate(['/nowhere']);
    void this.router.navigate(['/known']);
    // Relative to the current route: FE134.
    void this.router.navigate(['details'], { relativeTo: this.options });
  }
}

function getExtraRoutes(): Routes {
  return [];
}
