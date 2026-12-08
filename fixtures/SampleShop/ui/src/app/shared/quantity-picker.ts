import { Component, input, model, output } from '@angular/core';

// Signal-based component API: model(), input(), output().
@Component({
  selector: 'app-quantity-picker',
  template: `
    <button type="button" (click)="change(-1)">-</button>
    <span>{{ value() }}</span>
    <button type="button" (click)="change(1)">+</button>
  `,
})
export class QuantityPicker {
  readonly value = model(1);
  readonly max = input.required<number>();
  readonly limitReached = output<number>();

  change(delta: number): void {
    const next = Math.min(Math.max(1, this.value() + delta), this.max());
    this.value.set(next);
    if (next === this.max()) this.limitReached.emit(next);
  }
}
