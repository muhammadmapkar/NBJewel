// Role: Reads customers' reservation requests for staff. Read-only: the store still confirms each visit.

import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ReservationList } from '../models';

@Injectable({ providedIn: 'root' })
export class ReservationService {
  private readonly http = inject(HttpClient);
  list(): Observable<ReservationList> {
    return this.http.get<ReservationList>(`${environment.apiBaseUrl}/api/reservations`);
  }
}
