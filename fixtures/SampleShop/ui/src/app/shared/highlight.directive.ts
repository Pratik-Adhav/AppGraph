import { Directive, ElementRef, HostListener, inject } from '@angular/core';

@Directive({ selector: '[appHighlight]', exportAs: 'appHighlight' })
export class HighlightDirective {
  private readonly element = inject<ElementRef<HTMLElement>>(ElementRef);

  @HostListener('mouseenter')
  onEnter(): void {
    this.element.nativeElement.style.background = 'lightyellow';
  }

  @HostListener('mouseleave')
  onLeave(): void {
    this.element.nativeElement.style.background = '';
  }
}
