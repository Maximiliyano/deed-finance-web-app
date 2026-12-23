import { NgModule } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule, ReactiveFormsModule } from '@angular/forms';
import { CurrencySymbolPipe } from './components/currency/pipes/currency-symbol-pipe';
import { IconComponent } from './components/icon/icon.component';
import { NumericInputDirective } from './directives/numeric-input.directive';
import { CountUpDirective } from './directives/count-up.directive';

@NgModule({
  declarations: [CurrencySymbolPipe],
  imports: [CommonModule, FormsModule, ReactiveFormsModule, IconComponent, NumericInputDirective, CountUpDirective],
  exports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    IconComponent,
    NumericInputDirective,
    CountUpDirective,
    CurrencySymbolPipe
  ]
})
export class SharedModule {}
