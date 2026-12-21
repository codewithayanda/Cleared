import { Pipe, PipeTransform } from '@angular/core';

// Money arrives as a string ("36225.00") and is only ever regrouped as text, never turned into
// a number, so no rounding can creep in. "36225.00" -> "R36 225.00", "-50.00" -> "-R50.00".
@Pipe({ name: 'rand' })
export class RandPipe implements PipeTransform {
  transform(amount: string | null | undefined): string {
    if (!amount) {
      return '-';
    }

    const negative = amount.startsWith('-');
    const [whole, cents = '00'] = (negative ? amount.slice(1) : amount).split('.');
    const grouped = whole.replace(/\B(?=(\d{3})+(?!\d))/g, '\u00a0');

    return `${negative ? '-' : ''}R${grouped}.${cents.padEnd(2, '0')}`;
  }
}
