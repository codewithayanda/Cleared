import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env';
import { CurrentVatPeriodResponse } from '@core/models/vat.model';

@Injectable({ providedIn: 'root' })
export class VatService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/vat`;

  getCurrentPeriod(): Observable<CurrentVatPeriodResponse> {
    return this.http.get<CurrentVatPeriodResponse>(`${this.baseUrl}/periods/current`);
  }
}
