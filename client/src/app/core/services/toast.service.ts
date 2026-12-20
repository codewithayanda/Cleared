import { Injectable, signal } from '@angular/core';

export const TOAST_DURATION_MS = 5000;

export interface ToastAction {
  label: string;
  run: () => void;
}

export interface Toast {
  id: number;
  kind: 'success' | 'error';
  message: string;
  action?: ToastAction;
  // Null for errors: they stay until closed, so nobody misses that something failed.
  durationMs: number | null;
}

// One toast at a time. A new one replaces the old, so they never stack up over the page.
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly current = signal<Toast | null>(null);
  private readonly isPaused = signal(false);
  private readonly holds = new Set<string>();
  private nextId = 0;
  private timer: ReturnType<typeof setTimeout> | undefined;
  private remainingMs = 0;
  private startedAt = 0;

  readonly toast = this.current.asReadonly();
  readonly paused = this.isPaused.asReadonly();

  success(message: string, action?: ToastAction): void {
    this.show({ kind: 'success', message, action, durationMs: TOAST_DURATION_MS });
  }

  error(message: string, action?: ToastAction): void {
    this.show({ kind: 'error', message, action, durationMs: null });
  }

  dismiss(): void {
    this.stopTimer();
    this.current.set(null);
  }

  runAction(): void {
    const action = this.current()?.action;

    this.dismiss();
    action?.run();
  }

  // The timer waits while the pointer or the keyboard focus is on the toast, so a slow reader
  // is never cut off. Each reason is held and released separately.
  hold(reason: 'pointer' | 'focus'): void {
    if (this.timer === undefined && !this.isPaused()) {
      return;
    }

    this.holds.add(reason);
    if (this.isPaused()) {
      return;
    }

    clearTimeout(this.timer);
    this.timer = undefined;
    this.remainingMs -= Date.now() - this.startedAt;
    this.isPaused.set(true);
  }

  release(reason: 'pointer' | 'focus'): void {
    if (!this.holds.delete(reason) || this.holds.size > 0) {
      return;
    }

    this.isPaused.set(false);
    this.startTimer();
  }

  private show(toast: Omit<Toast, 'id'>): void {
    this.stopTimer();
    this.current.set({ ...toast, id: ++this.nextId });

    if (toast.durationMs !== null) {
      this.remainingMs = toast.durationMs;
      this.startTimer();
    }
  }

  private startTimer(): void {
    this.startedAt = Date.now();
    this.timer = setTimeout(() => this.dismiss(), this.remainingMs);
  }

  private stopTimer(): void {
    clearTimeout(this.timer);
    this.timer = undefined;
    this.holds.clear();
    this.isPaused.set(false);
  }
}
