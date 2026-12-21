import { RandPipe } from './rand.pipe';

describe('RandPipe', () => {
  const rand = new RandPipe();

  it('groups thousands with a space that never breaks, and keeps the cents as sent', () => {
    expect(rand.transform('36225.00')).toBe('R36\u00a0225.00');
    expect(rand.transform('1234567.5')).toBe('R1\u00a0234\u00a0567.50');
    expect(rand.transform('999.99')).toBe('R999.99');
  });

  it('puts the minus sign before the R', () => {
    expect(rand.transform('-1500.00')).toBe('-R1\u00a0500.00');
  });

  it('shows a dash when there is no amount', () => {
    expect(rand.transform(null)).toBe('-');
  });
});
