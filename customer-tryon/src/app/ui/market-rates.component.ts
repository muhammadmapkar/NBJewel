// Role: Loads timestamped market reference quotes for the header's rates ticker; they never change ERP selling prices.
import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CustomerSession } from '../customer/customer-session';
interface Market { status: string; provider: string; quotes: { metal: string; perGram: number; currency: string; asOf: string }[]; }
@Injectable({ providedIn: 'root' })
export class MarketRates {
  private readonly http = inject(HttpClient); private readonly session = inject(CustomerSession);
  readonly value = signal<Market>({ status: 'unconfigured', provider: '', quotes: [] }); private requested = false;
  load(force = false): void { if (this.requested && !force) return; this.requested = true; const base = this.session.base; if (!base) return;
    this.http.get<Market>(`${base}/api/storefront/spot-rates`).subscribe({ next: result => this.value.set(result), error: () => this.value.set({ status: 'unavailable', provider: '', quotes: [] }) }); }
}
