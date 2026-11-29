import { Exchange } from '../../core/models/exchange-model';

const RATE_DECIMALS_DEFAULT = 2;
const RATE_DECIMALS_SMALL = 4;

export function formatExchangeRate(sentAmount: number, receivedAmount: number): string | null {
  if (!(sentAmount > 0) || !(receivedAmount > 0)) return null;

  const rate = receivedAmount / sentAmount;
  const digits = rate >= 1 ? RATE_DECIMALS_DEFAULT : RATE_DECIMALS_SMALL;

  return new Intl.NumberFormat('en-US', { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(rate);
}

export function convertCurrency(amount: number, from: string, to: string, exchanges: Exchange[]): number {
  if (!from || !to || from === to || !exchanges?.length) return amount;
  const direct = exchanges.find(e => e.nationalCurrency === to && e.targetCurrency === from);
  if (direct) return amount * direct.sale;

  const reverse = exchanges.find(e => e.nationalCurrency === from && e.targetCurrency === to);
  if (reverse && reverse.buy > 0) return amount / reverse.buy;

  const base = exchanges[0]?.nationalCurrency;
  if (base && from !== base && to !== base) {
    const fromBase = exchanges.find(e => e.nationalCurrency === base && e.targetCurrency === from);
    const toBase = exchanges.find(e => e.nationalCurrency === base && e.targetCurrency === to);
    if (fromBase && toBase && toBase.sale > 0) {
      return (amount * fromBase.sale) / toBase.sale;
    }
  }

  return amount;
}
