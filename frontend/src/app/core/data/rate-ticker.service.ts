// Role: Holds the latest recorded metal rates so the top bar and the Metal Rates screen show the same numbers,
// and measures how old a rate is. Failures leave the list empty: the screens say so instead of inventing rates.

import { Injectable, inject, signal } from '@angular/core';
import { catchError, of } from 'rxjs';
import { MetalRate } from '../models';
import { ItemDataService } from './item-data.service';

// Calendar days between a yyyy-MM-dd rate date and today (local time). Never negative; unparsable dates count as very old.
export function rateAgeDays(effectiveDate: string, now: Date = new Date()): number {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(effectiveDate);
  if (!match) return Number.MAX_SAFE_INTEGER;
  const then = Date.UTC(+match[1], +match[2] - 1, +match[3]);
  const today = Date.UTC(now.getFullYear(), now.getMonth(), now.getDate());
  return Math.max(0, Math.round((today - then) / 86_400_000));
}

// Today's date as yyyy-MM-dd in the browser's own time zone (the Gulf for the real users).
export function localIsoDate(now: Date = new Date()): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`;
}

@Injectable({ providedIn: 'root' })
export class RateTicker {
  private readonly data = inject(ItemDataService);
  readonly rates = signal<MetalRate[]>([]);

  refresh(): void {
    this.data.getLatestMetalRates().pipe(catchError(() => of<MetalRate[]>([]))).subscribe(rates => this.rates.set(rates));
  }
}
