import { CommonModule } from '@angular/common';
import { NgModule } from '@angular/core';
import { LegacyBanner } from './legacy-banner';

@NgModule({
  declarations: [LegacyBanner],
  imports: [CommonModule],
  exports: [LegacyBanner],
})
export class LegacyModule {}
