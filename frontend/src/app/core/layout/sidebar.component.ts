// Role: Renders the visual navigation menu and its allowed collapse and
// submenu interactions without performing navigation logic. The NB Jewel logo
// is the only sidebar toggle. It is a real button and stays visible when the
// sidebar is collapsed. On phone widths the topbar shows the logo too.

import { Component, EventEmitter, Input, Output, computed, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../auth/auth.service';
import { menuItems, MenuItem } from '../mock/mock-data';

@Component({
  selector: 'nb-sidebar', standalone: true, imports: [RouterLink, RouterLinkActive],
  template: `
    <aside class="sidebar" [class.collapsed]="collapsed">
      <div class="brand"><button class="brand-toggle" type="button" title="Toggle menu" aria-label="Toggle menu" [attr.aria-expanded]="!collapsed" (click)="collapseChange.emit(!collapsed)"><span class="brand-name">NB <small>JEWEL</small></span></button></div>
      <nav>
        @for (item of items(); track item.label) {
          <div class="nav-group">
            <a class="nav-item" [routerLink]="item.route || null" routerLinkActive="active" [class.has-children]="!!item.children" (click)="item.children && toggle(item.label)">
              <span class="nav-icon">{{ item.icon }}</span><span class="nav-label">{{ item.label }}</span><span class="chevron">{{ item.children ? (expanded() === item.label ? '⌄' : '›') : (item.route ? '' : '›') }}</span>
            </a>
            @if (item.children && expanded() === item.label) {
              <div class="submenu">
                @for (child of item.children; track child) {
                  <a [routerLink]="child === 'Scheme Master' ? '/scheme-master' : child === 'Chit Master' ? '/chit-master' : child === 'Item Catalog' ? '/catalog' : null" routerLinkActive="active" [class.active]="(child === 'Scheme Master' && currentPage === 'scheme') || (child === 'Chit Master' && currentPage === 'chit')">{{ child }}<span>›</span></a>
                }
              </div>
            }
          </div>
        }
      </nav>
      <div class="sidebar-bottom"><div class="font-tools"><button>A−</button><span>•••••••</span><button>A+</button></div><button class="logout">↻ <span class="nav-label">Logout</span></button></div>
    </aside>
  `,
  styles: [`
    .sidebar { position: fixed; inset: 0 auto 0 0; z-index: 20; width: var(--sidebar-width); padding: 14px 10px; color: white; background: var(--sidebar); transition: width .2s; overflow-y: auto; }
    .sidebar.collapsed { width: 74px; } .brand { height: 68px; display:flex; justify-content:flex-start; align-items:center; padding: 0 12px; border-bottom:1px solid #fff4; margin-bottom: 14px; }
    .brand-name { font-size: 26px; font-weight: 800; line-height: .7; } .brand-name small { display:block; font-size:7px; letter-spacing: 3px; margin-left: 3px; }
    .brand-toggle { border:0; background:transparent; color:white; padding:4px 0; font:inherit; text-align:left; cursor:pointer; } .brand-toggle:hover { color:var(--gold); } .brand-toggle:focus-visible { outline:2px solid var(--gold); outline-offset:3px; } .collapsed .brand { height:auto; flex-direction:column; justify-content:center; gap:10px; padding:10px 0; } .collapsed .brand-name small { margin-left:0; } .collapsed .brand-name { line-height:1; }
    .nav-item, .logout { width:100%; display:flex; align-items:center; gap:12px; min-height:45px; padding: 0 14px; border-radius:5px; color:white; text-decoration:none; font-weight:600; }
    .nav-item:hover, .nav-item.active { color: var(--gold); background: var(--pale); } .nav-icon { width:18px; text-align:center; font-size:16px; } .nav-label { white-space:nowrap; overflow:hidden; }
    .chevron { margin-left:auto; font-size:19px; } .submenu { margin-left: 27px; border-left: 1px solid #fff6; } .submenu a { display:flex; justify-content:space-between; color:white; padding: 10px 10px; text-decoration:none; font-size:13px; border-radius: 4px; }
    .submenu a:hover, .submenu a.active { background: var(--pale); color:var(--gold); } .collapsed .nav-label, .collapsed .chevron, .collapsed .submenu { display:none; } .collapsed .nav-item { justify-content:center; padding:0; }
    .sidebar-bottom { margin-top: 26px; } .font-tools { display:flex; justify-content:space-around; align-items:center; font-size:16px; margin: 15px 0 28px; } .font-tools span { font-size:13px; letter-spacing:2px; }
    .font-tools button, .logout { border:0; background:transparent; color:white; } .logout { text-align:left; } .collapsed .logout { justify-content:center; padding:0; }
    @media (max-width: 900px) { .sidebar { transform:translateX(-100%); } .sidebar:not(.collapsed) { transform:translateX(0); box-shadow: 8px 0 25px #0004; } .sidebar.collapsed { transform:translateX(-100%); } }
  `]
})
export class SidebarComponent {
  @Input() collapsed = false;
  @Output() collapseChange = new EventEmitter<boolean>();
  private readonly auth = inject(AuthService);
  // Menu entries that need a permission are hidden from staff who lack it. The API enforces the same rules.
  private visible(item: MenuItem): boolean {
    const me = this.auth.identity();
    if (item.route === '/owner/jewelry') return me?.business?.slug === 'nb-jewel-demo' && !!me.allStores && me.permissions.includes('jewelry.manage');
    if (item.route === '/web-portal' || item.route === '/shop-qr') return !!me?.business && !!me.permissions.includes('portal.manage');
    if (item.route === '/reservations') return !!me && ['items.read', 'stock.read'].every(p => me.permissions.includes(p));
    if (item.route === '/rates') return !!me?.allStores && ['reference.read', 'prices.read', 'items.write'].every(p => me.permissions.includes(p));
    return true;
  }
  readonly items = computed(() => menuItems.filter(item => this.visible(item)));
  readonly expanded = signal('Gold Scheme');
  currentPage = '';
  toggle(label: string): void { this.expanded.set(this.expanded() === label ? '' : label); }
}
