import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { evaluateExpression, hasOperator, normalizeExpression } from '../../utils/calculator';
import { DIALOG_DATA } from '../dialogs/models/dialog-consts';
import { DialogRef } from '../dialogs/models/dialog-ref';
import { CalculatorDialogData } from './calculator-dialog-data';
import { Key } from './key';

const ROWS: Key[][] = [
  [
    { label: 'C', value: 'clear', kind: 'action', aria: 'Clear' },
    { label: '⌫', value: 'back', kind: 'action', aria: 'Delete last' },
    { label: '(', value: '(', kind: 'operator' },
    { label: ')', value: ')', kind: 'operator' }
  ],
  [
    { label: '7', value: '7' },
    { label: '8', value: '8' },
    { label: '9', value: '9' },
    { label: '÷', value: '/', kind: 'operator', aria: 'Divide' }
  ],
  [
    { label: '4', value: '4' },
    { label: '5', value: '5' },
    { label: '6', value: '6' },
    { label: '×', value: '*', kind: 'operator', aria: 'Multiply' }
  ],
  [
    { label: '1', value: '1' },
    { label: '2', value: '2' },
    { label: '3', value: '3' },
    { label: '−', value: '-', kind: 'operator', aria: 'Subtract' }
  ],
  [
    { label: '0', value: '0' },
    { label: '.', value: '.', aria: 'Decimal point' },
    { label: '=', value: 'equals', kind: 'equals', aria: 'Calculate' },
    { label: '+', value: '+', kind: 'operator', aria: 'Add' }
  ]
];

const round = (value: number): number => Math.round(value * 100) / 100;

@Component({
  selector: 'app-calculator-dialog',
  templateUrl: './calculator-dialog.component.html',
  styleUrl: './calculator-dialog.component.scss',
  standalone: true,
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CalculatorDialogComponent {
  private readonly data = inject<CalculatorDialogData | null>(DIALOG_DATA, { optional: true });
  private readonly dialogRef = inject<DialogRef<number | null>>(DialogRef);
  private readonly display = viewChild<ElementRef<HTMLInputElement>>('display');

  protected readonly rows = ROWS;
  protected readonly currency = this.data?.currency ?? null;
  protected readonly expression = signal(this.initialText());
  protected readonly result = computed(() => {
    const value = evaluateExpression(this.expression());

    return value === null || !Number.isFinite(value) ? null : round(value);
  });
  protected readonly showsSteps = computed(() => hasOperator(this.expression()));
  protected readonly canUse = computed(() => (this.result() ?? 0) > 0);

  constructor() {
    afterNextRender(() => this.display()?.nativeElement.focus());
  }

  protected press(key: Key): void {
    switch (key.value) {
      case 'clear':
        this.expression.set('');
        break;
      case 'back':
        this.expression.update(current => current.slice(0, -1));
        break;
      case 'equals':
        this.equals();
        break;
      default:
        this.expression.update(current => current + key.value);
    }

    this.display()?.nativeElement.focus({ preventScroll: true });
  }

  protected onInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const cleaned = normalizeExpression(input.value);

    this.expression.set(cleaned);

    if (cleaned !== input.value) {
      input.value = cleaned;
    }
  }

  protected onEnter(event: Event): void {
    event.preventDefault();

    if (this.showsSteps()) {
      this.equals();
    } else {
      this.confirm();
    }
  }

  protected confirm(): void {
    const value = this.result();

    if (value !== null && value > 0) {
      this.dialogRef.close(value);
    }
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }

  private equals(): void {
    const value = this.result();

    if (value !== null) {
      this.expression.set(String(value));
    }
  }

  private initialText(): string {
    const initial = this.data?.initial;

    return initial === null || initial === undefined || initial === '' ? '' : String(initial);
  }
}
