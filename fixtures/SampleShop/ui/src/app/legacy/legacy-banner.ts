import { Component } from '@angular/core';

// Not standalone: declared by LegacyModule.
@Component({
  selector: 'app-legacy-banner',
  standalone: false,
  // *ngIf and the uppercase pipe come from CommonModule, which LegacyModule imports.
  template: '<p *ngIf="message">{{ message | uppercase }}</p>',
})
export class LegacyBanner {
  message = 'Served by an NgModule';
}
