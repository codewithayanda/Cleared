import { TestBed } from '@angular/core/testing';
import { SearchBar } from './search-bar';

describe('SearchBar', () => {
  function render() {
    const fixture = TestBed.createComponent(SearchBar);
    fixture.detectChanges();
    const input = (fixture.nativeElement as HTMLElement).querySelector('input')!;
    return { fixture, input };
  }

  it('moves the cursor into the box on Ctrl K, from anywhere on the page', () => {
    const { input } = render();

    const shortcut = new KeyboardEvent('keydown', { key: 'k', ctrlKey: true, cancelable: true });
    document.dispatchEvent(shortcut);

    expect(document.activeElement).toBe(input);
    expect(shortcut.defaultPrevented).toBe(true);
  });

  it('keeps what is typed, and Escape clears it', () => {
    const { fixture, input } = render();

    input.value = 'karoo';
    input.dispatchEvent(new Event('input'));
    expect(fixture.componentInstance.query()).toBe('karoo');

    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();

    expect(fixture.componentInstance.query()).toBe('');
    expect(input.value).toBe('');
  });
});
