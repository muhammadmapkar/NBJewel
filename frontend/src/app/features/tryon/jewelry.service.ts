// Role: Calls the .NET try-on jewelry endpoints. Owner calls rely on the ERP session cookie
// (the API checks permission and CSRF); there is no separate PIN.
// When there is no API, the legacy gallery is empty and the owner page is disabled.

import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map, of, throwError } from 'rxjs';
import { ApiError } from '../../core/http/error.interceptor';
import { environment } from '../../../environments/environment';
import { JewelryItem, JewelryType } from './jewelry.models';

@Injectable({ providedIn: 'root' })
export class JewelryService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiBaseUrl;
  readonly sampleMode = !environment.apiBaseUrl;

  imageSrc(item: JewelryItem): string {
    if (/^https?:\/\//.test(item.imageUrl)) return item.imageUrl;
    return this.sampleMode ? new URL(item.imageUrl.replace(/^\//, ''), document.baseURI).href : `${this.baseUrl}${item.imageUrl}`;
  }

  listActive(): Observable<JewelryItem[]> {
    if (this.sampleMode) return of([]);
    return this.http.get<JewelryItem[]>(`${this.baseUrl}/api/jewelry`);
  }

  getActive(id: string): Observable<JewelryItem | undefined> {
    return this.listActive().pipe(map(items => items.find(x => x.id === id)));
  }

  listAll(): Observable<JewelryItem[]> {
    if (this.sampleMode) return throwError(() => new ApiError('The owner page needs the API. Set NBJEWEL_API_URL and deploy again.', 0));
    return this.http.get<JewelryItem[]>(`${this.baseUrl}/api/jewelry/all`);
  }

  upload(name: string, type: JewelryType, file: Blob, fileName: string): Observable<JewelryItem> {
    const form = new FormData();
    form.append('name', name);
    form.append('type', type);
    form.append('file', file, fileName);
    return this.http.post<JewelryItem>(`${this.baseUrl}/api/jewelry`, form);
  }

  setActive(id: string, active: boolean): Observable<JewelryItem> {
    return this.http.patch<JewelryItem>(`${this.baseUrl}/api/jewelry/${encodeURIComponent(id)}/active`, { active });
  }

  remove(id: string): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/api/jewelry/${encodeURIComponent(id)}`);
  }
}
