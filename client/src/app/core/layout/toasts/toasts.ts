import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Toast, ToastService } from '@core/services/toast.service';

// Both live regions are always on the page and only their contents change, because a screen
// reader can miss a region that appears at the same moment as its message.
@Component({
  selector: 'app-toasts',
  imports: [NgTemplateOutlet],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './toasts.html',
  // Focus can only be on the toast's buttons, and their Escape presses bubble up to here.
  host: { '(keydown.escape)': 'toasts.dismiss()' },
})
export class Toasts {
  protected readonly toasts = inject(ToastService);

  // A list of at most one, keyed by id, so a replacing toast is drawn afresh and its timer bar restarts.
  protected readonly news = computed(() => this.only('success'));
  protected readonly problems = computed(() => this.only('error'));

  protected onFocusOut(event: FocusEvent): void {
    const card = event.currentTarget as HTMLElement;

    if (!card.contains(event.relatedTarget as Node | null)) {
      this.toasts.release('focus');
    }
  }

  private only(kind: Toast['kind']): Toast[] {
    const toast = this.toasts.toast();

    return toast?.kind === kind ? [toast] : [];
  }
}
