import { TestBed } from '@angular/core/testing';
import { ToastService } from '@core/services/toast.service';
import { Toasts } from './toasts';

describe('Toasts', () => {
  function render() {
    const fixture = TestBed.createComponent(Toasts);
    const toasts = TestBed.inject(ToastService);
    const element = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();

    return {
      toasts,
      element,
      refresh: () => fixture.detectChanges(),
      button: (label: string) =>
        [...element.querySelectorAll<HTMLButtonElement>('button')].find(
          (button) => button.textContent?.trim() === label || button.ariaLabel === label,
        )!,
    };
  }

  it('says good news politely and errors at once, in regions that are always on the page', () => {
    const { toasts, element, refresh } = render();
    const status = element.querySelector('[role="status"]')!;
    const alert = element.querySelector('[role="alert"]')!;

    toasts.success('Beta Co archived.');
    refresh();
    expect(status.textContent).toContain('Beta Co archived.');
    expect(alert.textContent?.trim()).toBe('');

    toasts.error('Could not archive Beta Co.');
    refresh();
    expect(alert.textContent).toContain('Could not archive Beta Co.');
    expect(status.textContent?.trim()).toBe('');
  });

  it('runs the action, and closes on the close button and on Escape', () => {
    const { toasts, element, refresh, button } = render();
    const run = vi.fn();

    toasts.success('Beta Co archived.', { label: 'Undo', run });
    refresh();
    button('Undo').click();
    refresh();
    expect(run).toHaveBeenCalledTimes(1);
    expect(element.textContent).not.toContain('Beta Co archived.');

    toasts.error('Could not archive Beta Co.');
    refresh();
    button('Close notification').click();
    refresh();
    expect(toasts.toast()).toBeNull();

    toasts.success('Beta Co restored.');
    refresh();
    button('Close notification').dispatchEvent(
      new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }),
    );
    expect(toasts.toast()).toBeNull();
  });

  it('pauses the timer bar while the pointer is on the toast, and shows none on an error', () => {
    const { toasts, element, refresh } = render();
    const timer = () => element.querySelector<HTMLElement>('[data-toast-timer]');

    toasts.success('Beta Co archived.');
    refresh();
    timer()!.parentElement!.dispatchEvent(new MouseEvent('mouseenter'));
    refresh();
    expect(timer()!.style.animationPlayState).toBe('paused');

    timer()!.parentElement!.dispatchEvent(new MouseEvent('mouseleave'));
    refresh();
    expect(timer()!.style.animationPlayState).toBe('running');

    toasts.error('Could not archive Beta Co.');
    refresh();
    expect(timer()).toBeNull();
  });
});
