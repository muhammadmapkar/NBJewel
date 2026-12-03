// Role: The Metal Rates screen. Lists the latest recorded rate per metal and purity with its age, and lets
// staff enter today's rate. Every shop price is worked out from the newest rate, so a saved rate moves prices on the next read.

import { Component, computed, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ItemDataService } from '../../core/data/item-data.service';
import { RateTicker, localIsoDate, rateAgeDays } from '../../core/data/rate-ticker.service';
import { errorMessage } from './item-options';

@Component({
  selector: 'nb-metal-rates', standalone: true, imports: [ReactiveFormsModule],
  template: `
    <section class="card">
      <h1>Metal rates</h1>
      <p class="hint">Prices on the website use the newest rate below. Enter the day's rate each morning. Rates are in {{ currency() }} per gram.</p>
      @if (ticker.rates().length === 0) {
        <div class="message">No rates are recorded, or they could not be loaded.</div>
      } @else {
        <div class="table-scroll">
          <table>
            <thead><tr><th>Metal</th><th>Purity</th><th class="num">{{ currency() }} per gram</th><th>Date</th><th>Age</th></tr></thead>
            <tbody>
              @for (r of ticker.rates(); track r.id) {
                <tr>
                  <td>{{ r.metalType }}</td><td>{{ r.purity }}</td><td class="num">{{ r.ratePerGram.toFixed(2) }}</td><td>{{ r.effectiveDate }}</td>
                  <td [class.old]="age(r.effectiveDate) > 3">{{ ageLabel(r.effectiveDate) }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        <form class="entry" [formGroup]="form" (ngSubmit)="save()" novalidate>
          <h2>Set today's rate</h2>
          <div class="fields">
            <label>Metal and purity
              <select formControlName="pair" [class.invalid]="invalid('pair')">
                <option value="">Select</option>
                @for (p of pairs(); track p) { <option [value]="p">{{ p.replace('|', ' ') }}</option> }
              </select>
              @if (invalid('pair')) { <span class="err">Choose a metal and purity.</span> }
            </label>
            <label>Rate per gram ({{ currency() }})
              <input type="number" step="0.01" min="0.01" formControlName="rate" [class.invalid]="invalid('rate')">
              @if (invalid('rate')) { <span class="err">Enter a rate above 0.</span> }
            </label>
            <label>Effective date
              <input type="date" formControlName="date" [class.invalid]="invalid('date')">
              @if (invalid('date')) { <span class="err">Choose a date.</span> }
            </label>
          </div>
          @if (saveError()) { <p class="save-error" role="alert">{{ saveError() }}</p> }
          @if (saveNote()) { <p class="save-note" role="status">{{ saveNote() }}</p> }
          <button type="submit" class="save" [disabled]="saving()">{{ saving() ? 'Saving...' : 'Save rate' }}</button>
        </form>
      }
    </section>
  `,
  styles: [`
    .card { background:white; padding:16px; border-radius:8px; }
    h1 { margin:0 0 6px; font-size:20px; color:var(--gold); }
    h2 { margin:0 0 12px; font-size:16px; color:var(--gold); }
    .hint { margin:0 0 14px; color:var(--muted); font-size:13px; }
    .table-scroll { overflow-x:auto; }
    table { width:100%; min-width:520px; border-collapse:collapse; }
    th { padding:10px 12px; text-align:left; font-size:12px; color:var(--gold); background:var(--widget); white-space:nowrap; }
    td { padding:10px 12px; border-top:1px solid var(--line); white-space:nowrap; }
    .num { text-align:right; } th.num { text-align:right; }
    .old { color:var(--danger); font-weight:700; }
    .message { text-align:center; color:var(--muted); padding:30px 12px; }
    .entry { margin-top:20px; padding-top:16px; border-top:1px solid var(--line); }
    .fields { display:grid; grid-template-columns:repeat(auto-fit, minmax(180px, 1fr)); gap:15px 22px; }
    label { display:flex; flex-direction:column; gap:6px; color:#6f6d68; font-size:12px; font-weight:700; }
    input, select { width:100%; min-height:38px; padding:8px 10px; border:1px solid #cfd1d5; border-radius:6px; background:white; color:#555; outline:none; }
    input:focus, select:focus { border-color:var(--button); }
    input.invalid, select.invalid { border-color:var(--danger); }
    .err { color:var(--danger); font-size:12px; font-weight:600; }
    .save-error { margin:12px 0 0; color:var(--danger); font-weight:600; }
    .save-note { margin:12px 0 0; color:#1e6b3a; font-weight:600; }
    .save { margin-top:14px; min-height:38px; padding:0 24px; border:0; border-radius:6px; background:var(--button); color:#333; font-weight:700; }
    button:disabled { opacity:.5; cursor:default; }
  `]
})
export class MetalRatesComponent {
  private readonly data = inject(ItemDataService);
  readonly ticker = inject(RateTicker);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly saveNote = signal<string | null>(null);
  readonly form = new FormGroup({
    pair: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    rate: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01)]),
    date: new FormControl(localIsoDate(), { nonNullable: true, validators: [Validators.required] })
  });
  // Only metals and purities that already exist can be priced, the same rule the API applies.
  // A shop records every rate in its own currency (AED in Dubai, INR in India).
  readonly currency = computed(() => this.ticker.rates()[0]?.currency ?? 'AED');
  readonly pairs = computed(() => this.ticker.rates().map(r => `${r.metalType}|${r.purity}`));

  constructor() { this.ticker.refresh(); }

  age(date: string): number { return rateAgeDays(date); }
  ageLabel(date: string): string { const n = this.age(date); return n === 0 ? 'Today' : n === 1 ? '1 day ago' : n > 100000 ? 'Unknown' : `${n} days ago`; }
  invalid(name: 'pair' | 'rate' | 'date'): boolean { const c = this.form.controls[name]; return c.invalid && (c.touched || c.dirty); }

  save(): void {
    this.form.markAllAsTouched();
    this.saveNote.set(null);
    if (this.form.invalid || this.saving()) return;
    const v = this.form.getRawValue();
    const [metalType, purity] = v.pair.split('|');
    this.saving.set(true);
    this.saveError.set(null);
    this.data.addMetalRate({ metalType, purity, ratePerGram: v.rate as number, effectiveDate: v.date }).subscribe({
      next: saved => {
        this.saving.set(false);
        this.saveNote.set(`${saved.metalType} ${saved.purity} set to ${saved.currency} ${saved.ratePerGram.toFixed(2)} per gram. Website prices use it on their next refresh.`);
        this.form.controls.rate.reset(null);
        this.ticker.refresh();
      },
      error: (error: unknown) => { this.saving.set(false); this.saveError.set(errorMessage(error)); }
    });
  }
}
