// Role: Declares the application-wide router, HTTP client, error handling,
// and the data service used by the screens. The customer try-on (/tryon) sits outside the shell;
// the owner try-on page (/owner/jewelry) sits inside it.

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { ApplicationConfig } from '@angular/core';
import { provideRouter, Routes } from '@angular/router';
import { HttpItemDataService } from './core/data/http-item-data.service';
import { InMemorySampleDataService } from './core/data/in-memory-sample-data.service';
import { ItemDataService } from './core/data/item-data.service';
import { errorInterceptor } from './core/http/error.interceptor';
import { ShellComponent } from './core/layout/shell.component';
import { authInterceptor } from './core/auth/auth.interceptor';
import { erpGuard } from './core/auth/erp.guard';

const routes: Routes = [
  { path: 'sign-in', loadComponent: () => import('./features/auth/sign-in.component').then(m => m.SignInComponent) },
  { path: 'verify-email', loadComponent: () => import('./features/auth/verify-email.component').then(m => m.VerifyEmailComponent) },
  { path: 'register', data: { register: true }, loadComponent: () => import('./features/auth/sign-in.component').then(m => m.SignInComponent) },
  { path: 'access-denied', loadComponent: () => import('./features/auth/access-denied.component').then(m => m.AccessDeniedComponent) },
  // Public try-on and its customer assistant sit outside the protected ERP shell.
  { path: 'tryon', loadChildren: () => import('./features/tryon/tryon.routes').then(m => m.TRYON_ROUTES) },
  {
  path: '', component: ShellComponent, canActivate: [erpGuard], canActivateChild: [erpGuard], children: [
    { path: '', pathMatch: 'full', redirectTo: 'home' },
    { path: 'home', loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent) },
    { path: 'scheme-master', loadComponent: () => import('./features/gold-scheme/scheme-master.component').then(m => m.SchemeMasterComponent) },
    { path: 'chit-master', loadComponent: () => import('./features/gold-scheme/chit-master.component').then(m => m.ChitMasterComponent) },
    { path: 'catalog', loadChildren: () => import('./features/catalog/catalog.routes').then(m => m.CATALOG_ROUTES) },
    { path: 'change-financial-year', loadComponent: () => import('./features/settings/financial-year.component').then(m => m.FinancialYearComponent) },
    { path: 'change-password', loadComponent: () => import('./features/settings/change-password.component').then(m => m.ChangePasswordComponent) },
    { path: 'reservations', loadComponent: () => import('./features/reservations/reservations.component').then(m => m.ReservationsComponent) },
    { path: 'rates', loadComponent: () => import('./features/catalog/metal-rates.component').then(m => m.MetalRatesComponent) },
    { path: 'shop-qr', loadComponent: () => import('./features/web-portal/shop-qr.component').then(m => m.ShopQrComponent) },
    { path: 'web-portal', loadComponent: () => import('./features/web-portal/web-portal.component').then(m => m.WebPortalComponent) },
    { path: 'owner/jewelry', loadComponent: () => import('./features/tryon/owner-jewelry.component').then(m => m.OwnerJewelryComponent) }
  ]
}];

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes),
    provideHttpClient(withInterceptors([errorInterceptor, authInterceptor])),
    // To swap the data source, change useClass here (for example to a SQL or real ERP service).
    InMemorySampleDataService,
    { provide: ItemDataService, useClass: HttpItemDataService }
  ]
};
