// Role: The shop home page: a hero with "Shop" and "Try on" calls to action, a trust row, collection tiles,
// bestsellers, new arrivals, how the camera try-on works, and a visit-our-stores band.

import { Component, computed, effect, inject, untracked } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CatalogService } from '../catalog/catalog.service';
import { StoreDirectoryService } from '../customer/store-directory.service';
import { IconComponent } from '../ui/icon.component';
import { ProductCardComponent } from '../ui/product-card.component';
import { SiteHeaderComponent } from '../ui/site-header.component';

@Component({
  selector: 'ct-home', standalone: true, imports: [RouterLink, ProductCardComponent, SiteHeaderComponent, IconComponent],
  template: `
    <ct-site-header [dark]="true" />
    @if (catalog.portal()?.showBanner !== false) { <section class="hero">
      <div class="hero-in" [class.with-art]="bannerUrl() || featured()">
        <div class="hero-text">
          <p class="eyebrow">{{ catalog.actionEnabled('tryOn') ? 'Virtual try-on' : 'Our collection' }}</p>
          <h1 class="serif">{{ catalog.portal()?.headline }}</h1>
          @if (catalog.portal()?.introduction) { <p class="lead">{{ catalog.portal()?.introduction }}</p> }
          <div class="cta">
            <a class="btn gold" [routerLink]="catalog.link('shop')" [queryParams]="catalog.linkParams()">Shop the collection</a>
            @if (catalog.actionEnabled('tryOn')) { @if (tryPick(); as f) { <a class="btn ghost light" [routerLink]="catalog.link('try', f.id)" [queryParams]="catalog.linkParams()">Try on now</a> } }
          </div>
          @if (cityList(); as places) { <a class="where" [routerLink]="catalog.link('stores')" [queryParams]="catalog.linkParams()"><ct-icon name="location" /> Stores in {{ places }}</a> }
        </div>
        @if (bannerUrl(); as banner) { <div class="art"><img [src]="banner" alt="" width="640" height="480" fetchpriority="high" /></div> }
        @else if (featured(); as f) { <a class="art piece" [routerLink]="catalog.link('p', f.id)" [queryParams]="catalog.linkParams()"><img [src]="catalog.url(f.card)" [alt]="f.name" /></a> }
      </div>
    </section> }

    @if (catalog.actionEnabled('tryOn') || catalog.actionEnabled('reservations') || catalog.showPrices()) { <ul class="trust" aria-label="Why shop here">
      @if (catalog.actionEnabled('tryOn')) { <li><ct-icon name="camera" /><span><b>Try on with your camera</b>See a design on you before you visit.</span></li> }
      @if (catalog.actionEnabled('reservations')) { <li><ct-icon name="location" /><span><b>Reserve in store</b>Send a visit request from your bag.</span></li> }
      @if (catalog.showPrices()) { <li><svg viewBox="0 0 24 24" width="22" height="22" aria-hidden="true"><circle cx="12" cy="12" r="8.5" fill="none" stroke="currentColor" stroke-width="1.6"/><circle cx="12" cy="12" r="4.5" fill="none" stroke="currentColor" stroke-width="1.4"/></svg><span><b>Prices follow the gold rate</b>Based on the shop's recorded rates.</span></li> }
    </ul> }

    <main class="page">
      @switch (catalog.state().status) {
        @case ('loading') { <div class="grid" role="status" aria-label="Loading designs">@for (n of [1, 2, 3, 4]; track n) { <div class="skeleton"></div> }</div> }
        @case ('error') { <p class="empty">The collection could not load. <button type="button" class="link" (click)="catalog.load(true)">Try again</button></p> }
        @default {
          @if (catalog.products().length) {
            @if (catalog.portal()?.showCollections !== false) { <section>
              <div class="head"><h2 class="serif">Shop by collection</h2><a class="more" [routerLink]="catalog.link('shop')" [queryParams]="catalog.linkParams()" aria-label="Shop all designs">All designs <span aria-hidden="true">&rarr;</span></a></div>
              <div class="collections">
                @for (c of collections(); track c.name) {
                  <a class="tile" [routerLink]="catalog.link('shop')" [queryParams]="catalog.contextParams({ collection: c.name })">
                    <img [src]="catalog.url(c.image)" alt="" loading="lazy" />
                    <span class="serif">{{ c.name }}</span>
                  </a>
                }
              </div>
            </section> }

            @if (catalog.portal()?.showFeatured !== false) { <section>
              <div class="head"><h2 class="serif">Bestsellers</h2><a class="more" [routerLink]="catalog.link('shop')" [queryParams]="catalog.contextParams({ sort: 'popular' })" aria-label="See all bestsellers">See all <span aria-hidden="true">&rarr;</span></a></div>
              <div class="row">@for (p of bestsellers(); track p.id) { <ct-product-card [product]="p" /> }</div>
            </section>

            <section>
              <div class="head"><h2 class="serif">New arrivals</h2><a class="more" [routerLink]="catalog.link('shop')" [queryParams]="catalog.contextParams({ sort: 'newest' })" aria-label="See all new arrivals">See all <span aria-hidden="true">&rarr;</span></a></div>
              <div class="row">@for (p of newest(); track p.id) { <ct-product-card [product]="p" /> }</div>
            </section> }
          } @else {
            <p class="empty" role="status">No designs are available right now. Please check back soon.
              <button type="button" class="link" (click)="catalog.load(true)">Refresh collection</button>
            </p>
          }

          @if (catalog.actionEnabled('tryOn')) { <section class="how">
            <p class="eyebrow">Virtual try-on</p>
            <h2 class="serif">How try-on works</h2>
            <ol>
              <li><b>Pick a design</b><span>Any necklace, earrings or full set.</span></li>
              <li><b>Allow the camera</b><span>Face the camera with your ears and neck in view.</span></li>
              <li><b>Move and compare</b><span>Pieces turn and swing with you. Switch designs live, then save a photo.</span></li>
            </ol>
            @if (tryPick(); as f) { <a class="btn gold" [routerLink]="catalog.link('try', f.id)" [queryParams]="catalog.linkParams()"><ct-icon name="camera" /> Try on a design</a> }
          </section> }
        }
      }
      @if (catalog.portal()?.showStores !== false) { <section class="stores">
        <p class="eyebrow">Discover our stores</p><h2 class="serif">Find {{ catalog.portal()?.name }} stores</h2>
        <p>Browse available designs before planning your visit.</p>
        @if (cities().length) { <ul class="cities" aria-label="Store cities">@for (c of cities(); track c) { <li>{{ c }}</li> }</ul> }
        <a class="btn" [routerLink]="catalog.link('stores')" [queryParams]="catalog.linkParams()">Explore stores map</a>
      </section> }
      @if (catalog.portal()?.showStory && catalog.portal()?.story) { <section class="portal-card"><h2 class="serif">About {{ catalog.portal()?.name }}</h2><p>{{ catalog.portal()?.story }}</p></section> }
      <section class="portal-card"><h2 class="serif">Contact {{ catalog.portal()?.name }}</h2>
        @if (catalog.portal()?.phone; as phone) { <p><a class="contact" [href]="'tel:' + phoneDigits(phone)">{{ phone }}</a></p> }
        @if (catalog.portal()?.email; as mail) { <p><a class="contact" [href]="'mailto:' + mail">{{ mail }}</a></p> }
        @if (catalog.portal()?.openingHours) { <p>{{ catalog.portal()?.openingHours }}</p> }
        @if (catalog.enquiry([]); as enquiry) { <a class="btn" [href]="enquiry" target="_blank" rel="noopener">Enquire on WhatsApp</a> }
      </section>
      <footer class="foot">Sample collection. Confirm specifications and availability with this shop.</footer>
    </main>
  `,
  styles: [`
    :host { display: block; min-height: 100vh; }
    .eyebrow { margin: 0; color: var(--maroon); font-size: 12px; letter-spacing: 0.16em; text-transform: uppercase; font-weight: 700; }

    /* Hero: dark theme surface with a soft light, a gold-soft hairline, and the banner framed beside the words. */
    .hero { position: relative; padding: 36px 20px 40px; color: var(--ivory); overflow: hidden;
      background: radial-gradient(110% 90% at 85% 0%, var(--hero-glow, #7d2a36) 0%, var(--maroon-deep) 55%, var(--hero-dark, #2a0d12) 100%); }
    .hero::after { content: ''; position: absolute; left: 0; right: 0; bottom: 0; height: 1px; background: linear-gradient(90deg, transparent, var(--gold-soft), transparent); opacity: 0.7; }
    .hero-in { position: relative; max-width: 1080px; margin: 0 auto; display: grid; gap: 28px; align-items: center; animation: rise 0.6s ease-out both; }
    .hero .eyebrow { color: var(--gold-soft); display: flex; align-items: center; gap: 12px; }
    .hero .eyebrow::before { content: ''; width: 28px; height: 1px; background: var(--gold-soft); }
    h1 { margin: 14px 0 12px; font-size: clamp(38px, 9vw, 66px); line-height: 1.02; font-weight: 600; text-wrap: balance; }
    .lead { margin: 0; max-width: 460px; color: rgba(250, 246, 239, 0.86); font-size: 15px; line-height: 1.6; }
    .cta { display: flex; flex-wrap: wrap; gap: 12px; margin-top: 24px; }
    .hero .btn.gold { background: var(--gold-soft); color: var(--hero-dark, var(--maroon-deep)); }
    .hero .btn.gold:hover { background: #fff; }
    .btn.light { color: var(--ivory); border-color: rgba(250, 246, 239, 0.7); }
    .btn.light:hover { background: rgba(250, 246, 239, 0.12); }
    .btn { transition: background-color 0.2s, color 0.2s; }
    .where { display: inline-flex; align-items: center; gap: 8px; min-height: 44px; margin-top: 14px; color: var(--gold-soft); font-size: 14px; text-decoration: none; }
    .where:hover { text-decoration: underline; }
    .art { position: relative; border-radius: var(--radius); box-shadow: 0 24px 50px rgba(0, 0, 0, 0.35); }
    .art::before { content: ''; position: absolute; inset: 10px -10px -10px 10px; border: 1px solid var(--gold-soft); border-radius: var(--radius); opacity: 0.55; }
    .art img { position: relative; width: 100%; height: auto; aspect-ratio: 4 / 3; max-height: 260px; object-fit: cover; border-radius: var(--radius); }
    .art.piece { display: block; max-width: 230px; width: 100%; justify-self: center; aspect-ratio: 1 / 1; border-radius: 50%; background: radial-gradient(circle at 50% 40%, #fff 0%, var(--cream) 78%); box-shadow: 0 24px 50px rgba(0, 0, 0, 0.35); }
    .art.piece::before { inset: -10px; border-radius: 50%; }
    .art.piece img { position: absolute; inset: 6%; width: 88%; height: 88%; max-height: none; aspect-ratio: auto; object-fit: contain; border-radius: 0; filter: drop-shadow(0 10px 14px rgba(80, 50, 10, 0.25)); }
    @keyframes rise { from { opacity: 0; transform: translateY(12px); } to { opacity: 1; transform: none; } }

    /* Trust row: only shows what this shop really offers. */
    .trust { list-style: none; margin: 0; padding: 14px 16px; display: grid; gap: 4px; background: var(--cream); border-bottom: 1px solid var(--line); }
    .trust li { display: flex; align-items: center; gap: 12px; min-height: 44px; max-width: 1080px; width: 100%; margin: 0 auto; color: var(--maroon); }
    .trust svg, .trust ct-icon { flex: none; width: 22px; height: 22px; }
    .trust span { color: var(--muted); font-size: 13px; line-height: 1.35; }
    .trust b { display: block; color: var(--ink); font-size: 14px; font-weight: 600; }

    .page { max-width: 1080px; margin: 0 auto; padding: 8px 16px 40px; }
    .page > section { margin-top: 40px; }
    .head { display: flex; align-items: flex-end; justify-content: space-between; gap: 12px; margin-bottom: 16px; }
    h2 { margin: 0; font-size: clamp(28px, 5vw, 36px); line-height: 1.1; font-weight: 600; }
    .head h2::after { content: ''; display: block; width: 44px; height: 2px; margin-top: 10px; background: var(--gold); }
    .more { display: inline-flex; align-items: center; gap: 6px; min-height: 44px; color: var(--maroon); font-weight: 600; font-size: 14px; text-decoration: none; white-space: nowrap; }
    .more:hover { text-decoration: underline; }

    .collections { display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 14px; }
    .tile { position: relative; display: block; aspect-ratio: 1 / 1; border-radius: var(--radius); overflow: hidden; background: radial-gradient(circle at 50% 35%, #fff 0%, var(--cream) 75%); text-decoration: none; color: var(--ink); box-shadow: var(--shadow); border: 1px solid var(--line); transition: box-shadow 0.25s, transform 0.25s; }
    .tile img { position: absolute; inset: 10px 10px 44px; width: calc(100% - 20px); height: calc(100% - 54px); object-fit: contain; filter: drop-shadow(0 6px 10px rgba(80, 50, 10, 0.18)); transition: transform 0.4s ease; }
    .tile span { position: absolute; left: 0; right: 0; bottom: 0; padding: 22px 12px 10px; font-size: 21px; font-weight: 600; line-height: 1.1; text-align: center; background: linear-gradient(transparent, var(--card) 55%); }
    @media (hover: hover) { .tile:hover { box-shadow: 0 16px 36px rgba(43, 26, 20, 0.16); transform: translateY(-2px); } .tile:hover img { transform: scale(1.06); } }

    .row { display: grid; grid-auto-flow: column; grid-auto-columns: minmax(170px, 46%); gap: 14px; overflow-x: auto; padding: 4px 20px 28px; margin: 0 -16px -16px; scroll-padding-inline: 20px; scroll-snap-type: x mandatory; scrollbar-width: none; }
    .row::-webkit-scrollbar { display: none; }
    .row > * { scroll-snap-align: start; }

    /* How it works: a dark band that reuses the hero colours. */
    .how { padding: 28px 20px; border-radius: calc(var(--radius) + 6px); color: var(--ivory); background: radial-gradient(110% 120% at 100% 0%, var(--hero-glow, #7d2a36) 0%, var(--maroon-deep) 60%, var(--hero-dark, #2a0d12) 100%); }
    .how .eyebrow { color: var(--gold-soft); }
    .how h2 { margin-top: 8px; }
    .how ol { list-style: none; counter-reset: step; display: grid; gap: 12px; padding: 0; margin: 20px 0 22px; }
    .how li { counter-increment: step; display: grid; grid-template-columns: 40px 1fr; gap: 2px 14px; align-content: start; padding: 16px; border-radius: var(--radius); background: rgba(250, 246, 239, 0.08); border: 1px solid rgba(233, 214, 168, 0.28); }
    .how li::before { content: counter(step); grid-row: span 2; width: 38px; height: 38px; border-radius: 50%; display: grid; place-items: center; border: 1px solid var(--gold-soft); color: var(--gold-soft); font: 600 22px var(--serif); }
    .how b { font-size: 16px; font-weight: 600; }
    .how li span { color: rgba(250, 246, 239, 0.8); font-size: 14px; line-height: 1.5; }
    .how .btn.gold { background: var(--gold-soft); color: var(--hero-dark, var(--maroon-deep)); }
    .how .btn.gold ct-icon { width: 20px; height: 20px; }

    .stores { padding: 28px 20px; border-radius: calc(var(--radius) + 6px); background: var(--cream); border: 1px solid var(--line); text-align: center; }
    .stores h2 { margin: 8px 0 8px; }
    .stores p { margin: 0; color: var(--muted); }
    .stores .eyebrow { color: var(--maroon); }
    .cities { display: flex; flex-wrap: wrap; justify-content: center; gap: 10px; list-style: none; padding: 0; margin: 18px 0 4px; }
    .cities li { padding: 8px 18px; border-radius: 999px; border: 1px solid var(--gold); background: var(--card); color: var(--ink); font: 600 19px var(--serif); }
    .stores .btn { margin-top: 18px; }
    .contact { display: inline-flex; align-items: center; min-height: 44px; color: var(--maroon); font-weight: 600; text-decoration: none; }
    .contact:hover { text-decoration: underline; }

    .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(150px, 1fr)); gap: 14px; margin-top: 32px; }
    .skeleton { aspect-ratio: 0.7; border-radius: var(--radius); background: linear-gradient(90deg, #efe6d6 25%, #f7f1e6 50%, #efe6d6 75%); background-size: 200% 100%; animation: shimmer 1.2s infinite; }
    @keyframes shimmer { from { background-position: 200% 0; } to { background-position: -200% 0; } }
    .empty { padding: 40px 0; text-align: center; color: var(--muted); }
    .link { min-height: 44px; border: 0; background: none; color: var(--maroon); font-weight: 600; text-decoration: underline; padding: 0 6px; }
    .foot { margin-top: 30px; text-align: center; color: var(--muted); font-size: 12px; }

    @media (min-width: 760px) {
      .hero { padding: 72px 48px 68px; }
      .hero-in.with-art { grid-template-columns: 1.15fr 1fr; gap: 56px; }
      .art img { max-height: 380px; }
      .art.piece { max-width: 340px; }
      .lead { font-size: 16px; }
      .trust { grid-auto-flow: column; grid-auto-columns: 1fr; gap: 24px; padding: 18px 48px; }
      .trust li { margin: 0; }
      .page > section { margin-top: 64px; }
      .row { grid-auto-columns: minmax(220px, 24%); }
      .collections { gap: 18px; grid-template-columns: repeat(auto-fill, minmax(280px, 1fr)); } .tile { aspect-ratio: 4 / 3; }
      .how { padding: 48px; }
      .how ol { grid-template-columns: repeat(3, 1fr); }
      .stores { padding: 48px; }
    }
  `]
})
export class HomePage {
  readonly catalog = inject(CatalogService);
  private readonly directory = inject(StoreDirectoryService);
  readonly bannerUrl = computed(() => this.catalog.assetUrl(this.catalog.portal()?.bannerAssetId));
  readonly bestsellers = computed(() => [...this.catalog.products()].filter(p => !this.catalog.portal()?.featuredItemIds.length || this.catalog.portal()!.featuredItemIds.includes(Number(p.id))).sort((a, b) => a.popularity - b.popularity).slice(0, 6));
  readonly newest = computed(() => [...this.catalog.products()].sort((a, b) => b.addedOn.localeCompare(a.addedOn)).slice(0, 6));
  readonly featured = computed(() => this.bestsellers()[0]);
  // Home try-on buttons open the most popular piece the seller left try-on on for.
  readonly tryPick = computed(() => this.bestsellers().find(p => p.tryOnEnabled !== false) ?? this.catalog.tryOnProducts()[0]);
  // One tile per collection, pictured by its most popular design.
  readonly collections = computed(() => {
    const byName = new Map<string, string>();
    for (const p of [...this.catalog.products()].sort((a, b) => a.popularity - b.popularity)) if (!byName.has(p.collection)) byName.set(p.collection, p.card);
    return [...byName].filter(([name]) => !this.catalog.portal()?.visibleCollections.length || this.catalog.portal()!.visibleCollections.includes(name)).map(([name, image]) => ({ name, image }));
  });
  // Store cities come from the shop's own store list, never hard-coded; empty until it loads.
  readonly cities = computed(() => this.catalog.portal()?.showStores === false ? [] : [...new Set(this.directory.stores().map(s => s.location.city?.trim()).filter(Boolean))]);
  readonly cityList = computed(() => new Intl.ListFormat('en', { type: 'conjunction' }).format(this.cities()));

  phoneDigits(phone: string): string { return phone.replace(/[^\d+]/g, ''); }

  constructor() {
    this.catalog.load();
    effect(() => { this.catalog.shopSlug(); this.catalog.preview(); untracked(() => void this.directory.load()); });
  }
}
