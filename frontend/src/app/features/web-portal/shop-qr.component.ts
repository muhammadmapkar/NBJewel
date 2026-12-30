// Role: Shows a QR code for the signed-in owner's public shop website, to print for the counter or scan with a phone.
import { Component, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import * as QRCode from 'qrcode';
import { AuthService } from '../../core/auth/auth.service';
import { WidgetCardComponent } from '../../shared/ui/widget-card.component';
import { PortalAdminService } from './portal-admin.service';

@Component({ selector: 'nb-shop-qr', standalone: true, imports: [WidgetCardComponent], template: `
<h1>Shop QR</h1>
@if (error()) { <p role="status">{{ error() }}</p> }
@else if (url(); as link) {
  <nb-widget-card [title]="auth.identity()?.business?.name ?? 'Shop'">
    <div class="qr">
      @if (qr(); as image) { <img [src]="image" width="280" height="280" alt="QR code that opens {{ link }}" /> }
      <p>Customers scan this to open your shop website.</p>
      <a [href]="link" target="_blank" rel="noopener noreferrer">{{ link }}</a>
      <div><button type="button" (click)="open(link)">Open website ↗</button>
      @if (qr(); as image) { <a class="button" [href]="image" [attr.download]="fileName()">Download QR</a> }</div>
    </div>
  </nb-widget-card>
} @else { <p>Loading…</p> }`, styles: [`.qr { display:grid; justify-items:center; gap:12px; text-align:center; padding:12px; } img { background:#fff; padding:8px; border-radius:8px; }
button, .button { margin:4px; padding:9px 14px; border:1px solid var(--gold); border-radius:5px; background:var(--widget); color:var(--gold); text-decoration:none; cursor:pointer; font:inherit; }`] })
export class ShopQrComponent {
  readonly auth = inject(AuthService); private readonly api = inject(PortalAdminService);
  readonly url = signal(''); readonly qr = signal(''); readonly error = signal('');
  constructor() { void this.load(); }
  fileName(): string { return `${this.auth.identity()?.business?.slug ?? 'shop'}-qr.png`; }
  private async load(): Promise<void> {
    const slug = this.auth.identity()?.business?.slug;
    if (!slug) { this.error.set('This account is not linked to a shop.'); return; }
    try {
      await firstValueFrom(this.api.configuration());
      const link = this.api.shopUrl(slug); this.url.set(link);
      this.qr.set(await QRCode.toDataURL(link, { margin: 1, width: 560 }));
    } catch { this.error.set('The shop website address is not available. Check portal-config.json.'); }
  }
  open(link: string): void { window.open(link, '_blank', 'noopener,noreferrer'); }
}
