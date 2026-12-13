// @angular/core is not installed in this workspace: Angular decorators are recognized from the import declarations
// below (confidence Medium, FE125), and the standalone default is unknown (FE122).
import { Component, Injectable, NgModule } from '@angular/core';
import * as ng from '@angular/core';
import { Component as FakeComponent } from './fake-decorators';

const config = { selector: 'adm-config', template: '' };
const prefix = 'adm';
const SHARED = [ConfigDriven];

// Not an object literal: FE120.
@Component(config)
export class ConfigDriven {}

// templateUrl that does not exist: FE121.
@Component({ selector: 'adm-missing', templateUrl: './missing.html' })
export class MissingTemplate {}

// Both template and templateUrl: FE126 (both.html exists).
@Component({ selector: 'adm-both', template: '<p>inline</p>', templateUrl: './both.html', standalone: true })
export class BothTemplates {}

// Computed selector: FE123.
@Component({ selector: prefix + '-computed', template: '' })
export class ComputedSelector {}

// Namespace import: still Angular.
@ng.Directive({ selector: '[admNamespaced]' })
export class NamespacedDirective {}

// Not Angular: the decorator comes from ./fake-decorators.
@FakeComponent({ selector: 'not-angular' })
export class NotAngular {}

@Injectable()
export class PlainService {}

// Spread of a known array, and an unknown spread: FE123.
@NgModule({ imports: [...SHARED, ...unknownModules()], providers: [{ provide: PlainService, useClass: PlainService }] })
export class EdgeModule {}

function unknownModules(): unknown[] {
  return [];
}

// Declared inside a function: not analyzed (FE124).
export function makeNested() {
  @Component({ selector: 'adm-nested', template: '' })
  class Nested {}
  return Nested;
}
