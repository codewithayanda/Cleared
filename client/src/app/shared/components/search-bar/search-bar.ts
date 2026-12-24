import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  model,
  viewChild,
} from '@angular/core';

let nextId = 0;

@Component({
  selector: 'app-search-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:keydown)': 'focusOnShortcut($event)' },
  template: `
    <div role="search" class="relative w-full">
      <label [for]="inputId" class="sr-only">{{ label() }}</label>
      <svg
        xmlns="http://www.w3.org/2000/svg"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        stroke-width="1.5"
        aria-hidden="true"
        class="pointer-events-none absolute top-1/2 left-3 size-4 -translate-y-1/2 text-steel-400"
      >
        <path
          stroke-linecap="round"
          stroke-linejoin="round"
          d="m21 21-5.197-5.197m0 0A7.5 7.5 0 1 0 5.196 5.196a7.5 7.5 0 0 0 10.607 10.607Z"
        />
      </svg>
      <input
        #field
        [id]="inputId"
        type="text"
        autocomplete="off"
        aria-keyshortcuts="Control+K"
        [placeholder]="placeholder()"
        [value]="query()"
        (input)="query.set(field.value)"
        (keydown.escape)="clear()"
        class="h-9 w-full rounded-md border border-steel-200 bg-steel-50 pr-16 pl-9 text-sm text-steel-900 placeholder:text-steel-400 focus:border-gold-500 focus:bg-white focus:ring-1 focus:ring-gold-500 focus:outline-none"
      />
      <kbd
        aria-hidden="true"
        class="pointer-events-none absolute top-1/2 right-2 -translate-y-1/2 rounded border border-steel-200 bg-white px-1.5 py-0.5 font-sans text-[11px] font-medium text-steel-500"
      >
        Ctrl K
      </kbd>
    </div>
  `,
})
export class SearchBar {
  readonly placeholder = input('Search');
  readonly label = input('Search');
  readonly query = model('');

  protected readonly inputId = `search-bar-${nextId++}`;
  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  protected focusOnShortcut(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      this.field().nativeElement.focus();
    }
  }

  protected clear(): void {
    const field = this.field().nativeElement;
    field.value = '';
    field.blur();
    this.query.set('');
  }
}
