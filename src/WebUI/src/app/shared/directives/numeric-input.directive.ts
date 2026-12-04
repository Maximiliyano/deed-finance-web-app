import { DestroyRef, Directive, ElementRef, HostListener, Renderer2, forwardRef, inject, input } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { evaluateExpression, hasOperator } from '../utils/calculator';

@Directive({
  selector: 'input[appNumeric]',
  standalone: true,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => NumericInputDirective), multi: true }],
  host: {
    type: 'text',
    autocomplete: 'off',
    autocapitalize: 'off',
    spellcheck: 'false',
    '[attr.inputmode]': 'inputMode()'
  }
})
export class NumericInputDirective implements ControlValueAccessor {
  readonly appNumeric = input<'integer' | 'decimal' | 'calc' | ''>('');

  private readonly element = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;
  private readonly renderer = inject(Renderer2);
  private onChange: (value: number | null) => void = () => {};
  private onTouched: () => void = () => {};
  private preview: HTMLElement | null = null;

  constructor() {
    inject(DestroyRef).onDestroy(() => this.showPreview(null));
  }

  integer(): boolean {
    return this.appNumeric() === 'integer';
  }

  calc(): boolean {
    return this.appNumeric() === 'calc';
  }

  protected inputMode(): string {
    return this.integer() ? 'numeric' : this.calc() ? 'text' : 'decimal';
  }

  @HostListener('input')
  protected onInput(): void {
    const cleaned = this.sanitize(this.element.value);

    if (cleaned !== this.element.value) {
      const caret = (this.element.selectionStart ?? cleaned.length) - (this.element.value.length - cleaned.length);
      this.element.value = cleaned;
      this.element.setSelectionRange(Math.max(caret, 0), Math.max(caret, 0));
    }

    if (this.calc()) {
      const value = evaluateExpression(cleaned);

      this.showPreview(hasOperator(cleaned) && value !== null ? value : null);
      this.onChange(value);

      return;
    }

    const parsed = cleaned === '' || cleaned === '.' ? null : Number(cleaned);
    this.onChange(parsed);
  }

  @HostListener('keydown.enter', ['$event'])
  protected onEnter(event: Event): void {
    if (this.commitExpression()) {
      event.preventDefault();
    }
  }

  @HostListener('blur')
  protected onBlur(): void {
    this.commitExpression();

    if (this.element.value.endsWith('.')) {
      this.element.value = this.element.value.slice(0, -1);
    }

    this.onTouched();
  }

  writeValue(value: number | string | null | undefined): void {
    this.element.value = value === null || value === undefined ? '' : String(value);
    this.showPreview(null);
  }

  registerOnChange(fn: (value: number | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    this.element.disabled = disabled;
  }

  private commitExpression(): boolean {
    if (!this.calc() || !hasOperator(this.element.value)) return false;

    const value = evaluateExpression(this.element.value);

    if (value === null) return false;

    this.element.value = String(value);
    this.showPreview(null);
    this.onChange(value);

    return true;
  }

  private showPreview(value: number | null): void {
    if (value === null) {
      if (this.preview) {
        this.renderer.removeChild(this.preview.parentNode, this.preview);
        this.preview = null;
      }

      return;
    }

    if (!this.preview) {
      const parent = this.element.parentNode;

      if (!parent) return;

      this.preview = this.renderer.createElement('span');
      this.renderer.addClass(this.preview, 'calc-preview');
      this.renderer.setAttribute(this.preview, 'aria-live', 'polite');
      this.renderer.insertBefore(parent, this.preview, this.element.nextSibling);
    }

    this.renderer.setProperty(
      this.preview,
      'textContent',
      `= ${value.toLocaleString(undefined, { maximumFractionDigits: 2 })}`
    );
  }

  private sanitize(raw: string): string {
    if (this.calc()) {
      return raw
        .replace(/,/g, '.')
        .replace(/[×xX]/g, '*')
        .replace(/[÷:]/g, '/')
        .replace(/[^\d.+\-*/() ]/g, '');
    }

    const normalized = raw.replace(/,/g, '.');

    if (this.integer()) {
      return normalized.replace(/\D/g, '').replace(/^0+(?=\d)/, '');
    }

    const stripped = normalized.replace(/[^\d.]/g, '');
    const dot = stripped.indexOf('.');
    const head = dot === -1 ? stripped : stripped.slice(0, dot);
    const tail = dot === -1 ? '' : `.${stripped.slice(dot + 1).replace(/\./g, '')}`;

    return head.replace(/^0+(?=\d)/, '') + tail;
  }
}
