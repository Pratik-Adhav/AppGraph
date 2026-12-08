import { Inject, LOCALE_ID, Pipe, PipeTransform } from '@angular/core';

@Pipe({ name: 'price', pure: false })
export class PricePipe implements PipeTransform {
  // A token that is not a class: injected with @Inject.
  constructor(@Inject(LOCALE_ID) private readonly locale: string) {}

  transform(value: number): string {
    return value.toLocaleString(this.locale, { style: 'currency', currency: 'USD' });
  }
}
