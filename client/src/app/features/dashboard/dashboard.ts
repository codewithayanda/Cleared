import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { VatCountdown } from './vat-countdown/vat-countdown';

@Component({
  selector: 'app-dashboard',
  imports: [RouterLink, VatCountdown],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './dashboard.html',
})
export class Dashboard {}
