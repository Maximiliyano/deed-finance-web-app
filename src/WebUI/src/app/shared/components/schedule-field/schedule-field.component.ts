import { ChangeDetectionStrategy, Component, computed, forwardRef, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import {
  DEFAULT_SCHEDULE,
  LAST_DAY_OF_MONTH,
  MAX_DAY_OF_MONTH,
  Schedule,
  WEEKDAYS,
  cronToSchedule,
  describeSchedule,
  isValidTime,
  scheduleToCron
} from '../../utils/schedule';
import { ScheduleFrequency } from '../../utils/schedule-frequency';

const pad = (value: number): string => String(value).padStart(2, '0');

const FREQUENCIES: { value: ScheduleFrequency; label: string }[] = [
  { value: 'daily', label: 'Every day' },
  { value: 'weekly', label: 'Weekly' },
  { value: 'monthly', label: 'Monthly' }
];

const MONTH_DAYS = [
  ...Array.from({ length: MAX_DAY_OF_MONTH }, (_, index) => ({ value: String(index + 1), label: String(index + 1) })),
  { value: LAST_DAY_OF_MONTH, label: 'Last day' }
];

@Component({
  selector: 'app-schedule-field',
  standalone: true,
  templateUrl: './schedule-field.component.html',
  styleUrl: './schedule-field.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => ScheduleFieldComponent), multi: true }]
})
export class ScheduleFieldComponent implements ControlValueAccessor {
  protected readonly frequencies = FREQUENCIES;
  protected readonly weekdays = WEEKDAYS;
  protected readonly monthDays = MONTH_DAYS;
  protected readonly hours = Array.from({ length: 24 }, (_, index) => pad(index));
  protected readonly minutes = Array.from({ length: 60 }, (_, index) => pad(index));
  protected readonly schedule = signal<Schedule>({ ...DEFAULT_SCHEDULE });
  protected readonly currentHour = computed(() => this.schedule().time.slice(0, 2));
  protected readonly currentMinute = computed(() => this.schedule().time.slice(3, 5));
  protected readonly unrecognized = signal(false);
  protected readonly disabled = signal(false);

  private onChange: (value: string) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  protected summary(): string {
    return describeSchedule(this.schedule());
  }

  writeValue(cron: string | null): void {
    const parsed = cronToSchedule(cron);

    this.unrecognized.set(!!cron?.trim() && parsed === null);
    this.schedule.set(parsed ?? { ...DEFAULT_SCHEDULE });
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  protected setFrequency(frequency: ScheduleFrequency): void {
    this.update({ frequency });
  }

  protected setHour(hour: string): void {
    this.setTime(`${hour}:${this.currentMinute()}`);
  }

  protected setMinute(minute: string): void {
    this.setTime(`${this.currentHour()}:${minute}`);
  }

  private setTime(time: string): void {
    if (isValidTime(time)) {
      this.update({ time });
    }
  }

  protected setDayOfMonth(dayOfMonth: string): void {
    this.update({ dayOfMonth });
  }

  protected toggleWeekday(day: string): void {
    const current = this.schedule().weekdays;
    const weekdays = current.includes(day) ? current.filter(item => item !== day) : [...current, day];

    if (weekdays.length > 0) {
      this.update({ weekdays });
    }
  }

  protected touched(): void {
    this.onTouched();
  }

  private update(changes: Partial<Schedule>): void {
    const next = { ...this.schedule(), ...changes };

    this.unrecognized.set(false);
    this.schedule.set(next);
    this.onChange(scheduleToCron(next));
  }
}
