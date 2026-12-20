import { TestBed } from '@angular/core/testing';
import { TOAST_DURATION_MS, ToastService } from './toast.service';

describe('ToastService', () => {
  let toasts: ToastService;

  beforeEach(() => {
    vi.useFakeTimers();
    toasts = TestBed.inject(ToastService);
  });

  afterEach(() => vi.useRealTimers());

  it('lets good news go by itself once its time is up', () => {
    toasts.success('Saved.');

    vi.advanceTimersByTime(TOAST_DURATION_MS - 1);
    expect(toasts.toast()?.message).toBe('Saved.');

    vi.advanceTimersByTime(1);
    expect(toasts.toast()).toBeNull();
  });

  it('keeps an error until someone closes it', () => {
    toasts.error('Could not save.');

    vi.advanceTimersByTime(TOAST_DURATION_MS * 10);
    expect(toasts.toast()?.message).toBe('Could not save.');

    toasts.dismiss();
    expect(toasts.toast()).toBeNull();
  });

  it('waits while held, and then runs only for the time that was left', () => {
    toasts.success('Saved.');
    vi.advanceTimersByTime(3000);

    toasts.hold('pointer');
    toasts.hold('focus');
    vi.advanceTimersByTime(TOAST_DURATION_MS * 10);
    expect(toasts.paused()).toBe(true);

    toasts.release('pointer');
    vi.advanceTimersByTime(TOAST_DURATION_MS);
    expect(toasts.toast()).not.toBeNull();

    toasts.release('focus');
    vi.advanceTimersByTime(TOAST_DURATION_MS - 3000 - 1);
    expect(toasts.toast()).not.toBeNull();
    vi.advanceTimersByTime(1);
    expect(toasts.toast()).toBeNull();
  });

  it('replaces the toast showing with a new one that gets its full time', () => {
    toasts.success('First.');
    vi.advanceTimersByTime(4000);
    toasts.success('Second.');

    vi.advanceTimersByTime(TOAST_DURATION_MS - 1);
    expect(toasts.toast()?.message).toBe('Second.');
  });

  it('closes the toast and then runs its action', () => {
    const run = vi.fn(() => expect(toasts.toast()).toBeNull());
    toasts.success('Archived.', { label: 'Undo', run });

    toasts.runAction();

    expect(run).toHaveBeenCalledTimes(1);
  });
});
