import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  forwardRef,
  input,
  signal,
  viewChild
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

@Component({
  selector: 'app-tag-input',
  templateUrl: './tag-input.component.html',
  styleUrl: './tag-input.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => TagInputComponent),
      multi: true
    }
  ]
})
export class TagInputComponent implements ControlValueAccessor {
  readonly inputId = input<string | null>(null);
  readonly maxLength = input(75);
  readonly placeholder = input('Type a tag and press Enter');

  protected readonly tags = signal<string[]>([]);
  protected readonly draft = signal('');
  protected readonly editing = signal<number | null>(null);
  protected readonly disabled = signal(false);

  private readonly editor = viewChild<ElementRef<HTMLInputElement>>('editor');
  private readonly draftInput = viewChild<ElementRef<HTMLInputElement>>('draftInput');

  private onChange: (value: string[]) => void = () => {};
  private onTouched: () => void = () => {};

  constructor() {
    effect(() => {
      const element = this.editor()?.nativeElement;

      if (element) {
        element.focus();
        element.select();
      }
    });
  }

  writeValue(value: string[] | null): void {
    this.tags.set(value ? [...value] : []);
    this.editing.set(null);
  }

  registerOnChange(fn: (value: string[]) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected focusDraft(): void {
    if (!this.disabled() && this.editing() === null) {
      this.draftInput()?.nativeElement.focus();
    }
  }

  protected onDraftInput(event: Event): void {
    this.draft.set((event.target as HTMLInputElement).value);
  }

  protected onDraftKey(event: KeyboardEvent): void {
    if (event.key === 'Enter') {
      event.preventDefault();
      this.commitDraft();
    }
  }

  protected commitDraft(): void {
    const name = this.draft().trim();

    this.draft.set('');

    if (!name || this.indexOf(name) >= 0) return;

    this.tags.update(tags => [...tags, name]);
    this.emit();
  }

  protected onDraftBlur(): void {
    this.commitDraft();
    this.onTouched();
  }

  protected startEdit(index: number, event: Event): void {
    event.stopPropagation();

    if (!this.disabled()) {
      this.editing.set(index);
    }
  }

  protected onEditInput(index: number, event: Event): void {
    const value = (event.target as HTMLInputElement).value;

    this.tags.update(tags => tags.map((tag, position) => (position === index ? value : tag)));
    this.emit();
  }

  protected onEditKey(event: KeyboardEvent, index: number): void {
    if (event.key === 'Enter' || event.key === 'Escape') {
      event.preventDefault();
      this.finishEdit(index);
    }
  }

  protected finishEdit(index: number): void {
    if (this.editing() !== index) return;

    this.editing.set(null);

    const name = (this.tags()[index] ?? '').trim();
    const duplicate = this.tags().some((tag, position) => position !== index && this.same(tag, name));

    if (!name || duplicate) {
      this.tags.update(tags => tags.filter((_, position) => position !== index));
    } else {
      this.tags.update(tags => tags.map((tag, position) => (position === index ? name : tag)));
    }

    this.emit();
    this.onTouched();
  }

  protected remove(index: number, event: Event): void {
    event.stopPropagation();

    if (this.disabled()) return;

    this.editing.set(null);
    this.tags.update(tags => tags.filter((_, position) => position !== index));
    this.emit();
    this.onTouched();
  }

  private emit(): void {
    this.onChange(
      this.tags()
        .map(tag => tag.trim())
        .filter(Boolean)
    );
  }

  private indexOf(name: string): number {
    return this.tags().findIndex(tag => this.same(tag, name));
  }

  private same(left: string, right: string): boolean {
    return left.trim().toLowerCase() === right.trim().toLowerCase();
  }
}
