import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

// Not rendered by any route or component: its relative routerLink cannot be resolved (FE134).
@Component({
  selector: 'app-recently-viewed',
  imports: [RouterLink],
  template: '<a routerLink="details">Last viewed</a>',
})
export class RecentlyViewed {}
