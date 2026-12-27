import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { AdminMetrics, ChangeLog, HealthItem, PagedResult } from './task.service';
import { environment } from '../../../environments/environment';

@Injectable({
  providedIn: 'root'
})
export class AdminService {
  private readonly base = `${environment.apiUrl}/admin`;
  constructor(private http: HttpClient) { }

  getMetrics(): Observable<AdminMetrics> {
    return this.http.get<AdminMetrics>(`${this.base}/metrics`);
  }

  getHealth(): Observable<HealthItem[]> {
    return this.http.get<HealthItem[]>(`${this.base}/health`);
  }

  getAuditLogs(page = 1, pageSize = 20, changeType = ''): Observable<PagedResult<ChangeLog>> {
    const params = { page, pageSize, ...(changeType && { changeType }) };
    return this.http.get<PagedResult<ChangeLog>>(`${this.base}/audit-logs`, { params });
  }
}
