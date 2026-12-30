// Role: Proves the Reservations screen lists requests, filters by store, reports unreadable rows and shows an empty state and errors.
import '@angular/compiler';
import { createEnvironmentInjector, EnvironmentInjector, ɵINJECTOR_SCOPE, provideZonelessChangeDetection, runInInjectionContext } from '@angular/core';
import { of, throwError } from 'rxjs';
import { expect, it } from 'vitest';
import { ReservationService } from '../../core/data/reservation.service';
import { Reservation, ReservationList } from '../../core/models';
import { ReservationsComponent } from './reservations.component';

const row = (reference: string, storeId: string, store: string): Reservation => ({
  reference, customer: 'Customer ' + reference, phone: '1234567', store, storeId, visitDate: '2026-12-01',
  requestedAt: '2026-11-19T08:00:00Z', status: 'requested', items: [{ id: '7', code: 'MAA-NKL-107', name: 'Seven Strand Satlari' }]
});

function open(result: ReservationList | Error) {
  const injector = createEnvironmentInjector([
    provideZonelessChangeDetection(), { provide: ɵINJECTOR_SCOPE, useValue: 'root' },
    { provide: ReservationService, useValue: { list: () => (result instanceof Error ? throwError(() => result) : of(result)) } }
  ], null as unknown as EnvironmentInjector);
  return { injector, component: runInInjectionContext(injector, () => new ReservationsComponent()) };
}

it('lists every request, then filters by the chosen store', () => {
  const { injector, component } = open({ reservations: [row('A', '1', 'Dubai'), row('B', '2', 'Chennai')], skipped: 0, truncated: false });
  try {
    expect(component.rows().map(r => r.reference)).toEqual(['A', 'B']);
    expect(component.stores().map(s => s.name)).toEqual(['Dubai', 'Chennai']);
    component.store.set('2');
    expect(component.rows().map(r => r.reference)).toEqual(['B']);
  } finally { injector.destroy(); }
});

it('reports unreadable customer records and truncation instead of hiding them', () => {
  const { injector, component } = open({ reservations: [], skipped: 2, truncated: true });
  try {
    expect(component.skipped()).toBe(2); expect(component.truncated()).toBe(true); expect(component.rows()).toEqual([]);
  } finally { injector.destroy(); }
});

it('shows the API message when loading fails', () => {
  const { injector, component } = open(new Error('Customer services are unavailable.'));
  try {
    expect(component.state().status).toBe('error'); expect(component.errorText()).toBe('Customer services are unavailable.');
  } finally { injector.destroy(); }
});
