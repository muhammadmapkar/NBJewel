// Role: The Reservations screen. Shows visit requests customers made on the website, newest first, with an optional
// store filter. Read-only: a request is not a stock hold, and the store still confirms the visit with the customer.

import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { ReservationService } from '../../core/data/reservation.service';
import { ReservationList } from '../../core/models';
import { errorMessage } from '../catalog/item-options';
import { Loadable } from '../catalog/loadable';

@Component({
  selector: 'nb-reservations', standalone: true, imports: [DatePipe],
  template: `
    <section class="card">
      <div class="head">
        <h1>Reservation requests</h1>
        <button type="button" class="refresh" (click)="load()">Refresh</button>
      </div>
      <p class="hint">Visit requests from the website. A request does not hold stock. Call the customer to confirm the visit.</p>
      @switch (state().status) {
        @case ('loading') { <div class="message" aria-busy="true">Loading requests...</div> }
        @case ('error') { <div class="message" role="alert">{{ errorText() }} <button type="button" class="link" (click)="load()">Retry</button></div> }
        @default {
          @if (skipped() > 0) { <p class="warn" role="status">{{ skipped() }} customer record(s) could not be read and are not listed.</p> }
          @if (truncated()) { <p class="warn" role="status">Only the newest 200 requests are shown.</p> }
          @if (stores().length > 1) {
            <label class="filter">Store
              <select (change)="store.set($any($event.target).value)">
                <option value="">All stores</option>
                @for (s of stores(); track s.id) { <option [value]="s.id" [selected]="store() === s.id">{{ s.name }}</option> }
              </select>
            </label>
          }
          @if (rows().length === 0) {
            <div class="message">No reservation requests yet. Requests made on the website appear here.</div>
          } @else {
            <div class="table-scroll">
              <table>
                <thead><tr><th>Reference</th><th>Customer</th><th>Phone</th><th>Store</th><th>Visit date</th><th>Designs</th><th>Requested</th><th>Status</th></tr></thead>
                <tbody>
                  @for (r of rows(); track r.reference) {
                    <tr>
                      <td><b>{{ r.reference }}</b></td><td>{{ r.customer }}</td><td>{{ r.phone }}</td><td>{{ r.store }}</td><td>{{ r.visitDate }}</td>
                      <td class="wrap">@for (i of r.items; track i.id) { <div>{{ i.code }} {{ i.name }}</div> }</td>
                      <td>{{ r.requestedAt | date:'medium' }}</td><td>{{ r.status }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }
        }
      }
    </section>
  `,
  styles: [`
    .card { background:white; padding:16px; border-radius:8px; }
    .head { display:flex; justify-content:space-between; align-items:center; gap:12px; }
    h1 { margin:0 0 6px; font-size:20px; color:var(--gold); }
    .hint { margin:0 0 14px; color:var(--muted); font-size:13px; }
    .refresh { min-height:34px; padding:0 16px; border:0; border-radius:6px; background:var(--button); color:#333; font-weight:700; }
    .warn { margin:0 0 12px; color:var(--danger); font-weight:600; font-size:13px; }
    .filter { display:flex; flex-direction:column; gap:6px; max-width:260px; margin-bottom:14px; color:#6f6d68; font-size:12px; font-weight:700; }
    select { min-height:38px; padding:8px 10px; border:1px solid #cfd1d5; border-radius:6px; background:white; color:#555; }
    .table-scroll { overflow-x:auto; }
    table { width:100%; min-width:760px; border-collapse:collapse; }
    th { padding:10px 12px; text-align:left; font-size:12px; color:var(--gold); background:var(--widget); white-space:nowrap; }
    td { padding:10px 12px; border-top:1px solid var(--line); white-space:nowrap; vertical-align:top; }
    td.wrap { white-space:normal; min-width:200px; }
    .message { text-align:center; color:var(--muted); padding:30px 12px; }
    .link { border:0; background:transparent; padding:0; color:var(--gold); font-weight:700; text-decoration:underline; }
  `]
})
export class ReservationsComponent {
  private readonly service = inject(ReservationService);
  readonly state = signal<Loadable<ReservationList>>({ status: 'loading' });
  readonly store = signal('');
  private readonly all = computed(() => { const s = this.state(); return s.status === 'ready' ? s.value.reservations : []; });
  readonly rows = computed(() => this.all().filter(r => !this.store() || r.storeId === this.store()));
  readonly stores = computed(() => [...new Map(this.all().map(r => [r.storeId, { id: r.storeId, name: r.store }])).values()]);
  readonly skipped = computed(() => { const s = this.state(); return s.status === 'ready' ? s.value.skipped : 0; });
  readonly truncated = computed(() => { const s = this.state(); return s.status === 'ready' && s.value.truncated; });
  readonly errorText = computed(() => { const s = this.state(); return s.status === 'error' ? s.message : ''; });

  constructor() { this.load(); }

  load(): void {
    this.state.set({ status: 'loading' });
    this.service.list().subscribe({
      next: value => this.state.set({ status: 'ready', value }),
      error: (error: unknown) => this.state.set({ status: 'error', message: errorMessage(error) })
    });
  }
}
