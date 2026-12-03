// Role: One design in a grid: picture with badge and wishlist heart, name, purity and weight,
// price, and a Try on button. Used by the home page, the catalogue and the wishlist.

import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Product } from '../catalog/catalog.models';
import { CatalogService } from '../catalog/catalog.service';
import { StoreService } from '../catalog/store.service';
import { CustomerSession } from '../customer/customer-session';
import { IconComponent } from './icon.component';

@Component({
  selector: 'ct-product-card', standalone: true, imports: [RouterLink, IconComponent],
  template: `
    @let p = product();
    <article class="card">
      <a class="pic" [routerLink]="catalog.link('p', p.id)" [queryParams]="catalog.linkParams()" [attr.aria-label]="p.name">
        <img [src]="catalog.url(p.card)" [alt]="p.name" loading="lazy" />
        @if (p.badge) { <span class="badge" [class.new]="p.badge === 'new'">{{ p.badge === 'new' ? 'New' : 'Bestseller' }}</span> }
      </a>
      <button type="button" class="heart" [disabled]="catalog.preview()" [class.on]="store.inWishlist(p.id)" (click)="store.toggleWishlist(p.id)"
        [attr.aria-label]="store.inWishlist(p.id) ? 'Remove from wishlist' : 'Add to wishlist'" [attr.aria-pressed]="store.inWishlist(p.id)">
        <ct-icon [name]="store.inWishlist(p.id) ? 'heartFull' : 'heart'" />
      </button>
      <div class="info">
        <a class="name serif" [routerLink]="catalog.link('p', p.id)" [queryParams]="catalog.linkParams()">{{ p.name }}</a>
        <span class="meta">{{ p.purity }} {{ p.metal }} · {{ p.grossWeight }} g</span>
        @if (catalog.showPrices()) { <span class="price">{{ catalog.money(total()) }}</span> }
        @if (catalog.actionEnabled('tryOn')) { <a class="btn try" [routerLink]="catalog.link('try', p.id)" [queryParams]="catalog.linkParams()"><ct-icon name="camera" /> {{ p.tryOnRequiresLogin && !session.identity() ? 'Sign in to try on' : 'Try on' }}</a> }
      </div>
    </article>
  `,
  styles: [`
    :host { display: block; min-width: 0; }
    .card { position: relative; display: flex; flex-direction: column; height: 100%; border-radius: var(--radius); background: var(--card); box-shadow: var(--shadow); overflow: hidden; }
    /* Out-of-flow images cannot stretch the frame when source dimensions differ. */
    .pic { position: relative; width: 100%; aspect-ratio: 1 / 1; flex: none; overflow: hidden; background: radial-gradient(circle at 50% 40%, #fff 0%, var(--cream) 75%); }
    .pic img { position: absolute; inset: 6px; width: calc(100% - 12px); height: calc(100% - 12px); object-fit: contain; filter: drop-shadow(0 6px 10px rgba(80, 50, 10, 0.18)); }
    .badge { position: absolute; top: 10px; left: 10px; padding: 3px 9px; border-radius: 999px; background: var(--ink); color: var(--gold-soft); font-size: 10.5px; font-weight: 600; letter-spacing: 0.06em; text-transform: uppercase; }
    .badge.new { background: var(--gold); color: #fff; }
    .heart { position: absolute; top: 6px; right: 6px; width: 38px; height: 38px; display: grid; place-items: center; border: 0; border-radius: 50%; background: rgba(255,255,255,0.85); color: var(--maroon); }
    .heart ct-icon { width: 20px; height: 20px; }
    .info { box-sizing: border-box; display: flex; flex-direction: column; gap: 3px; padding: 11px 12px 13px; height: 160px; flex: none; }
    .name { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow: hidden; overflow-wrap: anywhere; height: 2.3em; flex: none; color: var(--ink); text-decoration: none; font-size: 18px; font-weight: 600; line-height: 1.15; }
    .meta { color: var(--muted); font-size: 12px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; flex: none; }
    .price { margin-top: 2px; font-weight: 600; font-size: 15px; color: var(--maroon); white-space: nowrap; flex: none; }
    .try { margin-top: auto; height: 40px; min-height: 40px; padding: 0 14px; font-size: 14px; flex: none; }
    .try ct-icon { width: 18px; height: 18px; }
  `]
})
export class ProductCardComponent {
  readonly catalog = inject(CatalogService);
  readonly store = inject(StoreService);
  readonly session = inject(CustomerSession);
  readonly product = input.required<Product>();
  readonly total = computed(() => this.catalog.price(this.product()).total);
}
