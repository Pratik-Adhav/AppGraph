// Stage 7d edge cases (templates). @angular/core is not installed here; the decorators are recognized from the import.
import { CommonModule } from '@angular/common';
import { Component } from '@angular/core';

// The template does not parse: FE140.
@Component({ selector: 'adm-broken', template: '<p>{{ total + }}</p>' })
export class BrokenTemplate {
  total = 1;
}

// Imports nothing, so its scope is complete: an unknown element (FE141), an unknown pipe (FE142), and a routerLink
// without RouterLink (FE143, it is only an attribute).
@Component({
  selector: 'adm-unknown-things',
  imports: [],
  template: `
    <adm-unknown></adm-unknown>
    <span>{{ 'x' | nopipe }}</span>
    <a routerLink="/x">x</a>
  `,
})
export class UnknownThings {}

// Not standalone, and no NgModule declares it: FE144.
@Component({ selector: 'adm-undeclared', standalone: false, template: '<p>undeclared</p>' })
export class Undeclared {}

// CommonModule cannot be resolved without node_modules: the scope is incomplete (FE145), so <adm-maybe> is not reported.
@Component({ selector: 'adm-library', imports: [CommonModule], template: '<adm-maybe></adm-maybe>' })
export class WithLibraryImports {}
