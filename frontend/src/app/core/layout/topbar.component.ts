// Role: Shows the fixed location, financial year, date, metal ticker, and
// authenticated identity and sign-out across the application shell. On phone widths,
// while the sidebar is closed, it shows the NB Jewel logo as a button that opens it.

import { Component, computed, inject, input, output, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { RateTicker, rateAgeDays } from '../data/rate-ticker.service';

@Component({
  selector: 'nb-topbar', standalone: true,
  template: `<header class="topbar">@if (collapsed()) { <button type="button" class="menu" (click)="menu.emit()" title="Toggle menu" aria-label="Toggle menu"><span>NB <small>JEWEL</small></span></button> }<div class="context"><span>⌖ <b>Business:</b> {{ auth.identity()?.business?.name ?? 'NB Jewel' }}</span><span>▣ <b>Date:</b> {{ today }}</span></div><div class="ticker">{{ tickerText() }}</div><div class="user"><span class="avatar">{{ auth.identity()?.email?.charAt(0)?.toUpperCase() }}</span><div><b>{{ auth.identity()?.email }}</b><small>{{ auth.identity()?.accountType }}</small></div><button type="button" [disabled]="signingOut()" (click)="signOut()">Sign out</button>@if (signOutError()) { <span role="alert">{{ signOutError() }}</span> }</div></header>`,
  styles: [`
    .menu { display:none; flex:none; border:0; background:transparent; color:var(--gold); padding:4px 2px; font:inherit; font-size:20px; font-weight:800; line-height:.8; text-align:left; cursor:pointer; } .menu small { display:block; font-size:6px; letter-spacing:3px; } .menu:hover { opacity:.8; } .menu:focus-visible { outline:2px solid var(--gold); outline-offset:3px; }
    .topbar { height:58px; display:flex; align-items:center; gap:20px; padding: 0 18px; background:white; border-bottom:1px solid #eee; color:var(--ink); }
    .context { display:flex; gap:18px; flex:none; color:var(--gold); font-size:12px; white-space:nowrap; } .context b { color:var(--gold); } .ticker { flex:1; overflow:hidden; white-space:nowrap; font-size:12px; color:#333; }
    .user { display:flex; align-items:center; gap:9px; white-space:nowrap; } .user small { display:block; } .avatar { display:grid; place-items:center; width:34px; height:34px; border-radius:50%; background:#ead9aa; color:var(--gold); font-weight:800; }
    @media (max-width: 900px) { .menu { display:block; } .topbar { gap:8px; } .context span:nth-child(2), .context span:nth-child(3), .ticker { display:none; } .context { flex:1; overflow:hidden; } }
  `]
})
export class TopbarComponent {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  readonly signingOut = signal(false);
  readonly signOutError = signal('');
  constructor() { this.rateTicker.refresh(); }

  signOut(): void {
    this.signingOut.set(true);
    this.signOutError.set('');
    this.auth.logout().subscribe({
      next: () => void this.router.navigateByUrl('/sign-in'),
      error: (error: Error) => { this.signOutError.set(error.message); this.signingOut.set(false); }
    });
  }
  private readonly rateTicker = inject(RateTicker);
  readonly today = new Date().toLocaleDateString('en-GB');
  // Real recorded rates, newest per metal and purity. An old rate is marked so nobody reads it as today's.
  readonly tickerText = computed(() => this.rateTicker.rates().length === 0 ? 'No rates recorded'
    : this.rateTicker.rates().map(r => `${r.metalType.toUpperCase()} (${r.purity}): ${r.ratePerGram.toFixed(2)}${rateAgeDays(r.effectiveDate) > 3 ? ' (old)' : ''}`).join('  *  '));
  // True while the sidebar is closed. The logo button only shows then, on phone widths.
  readonly collapsed = input(false);
  // Phone widths only: asks the shell to open the sidebar.
  readonly menu = output<void>();
}
