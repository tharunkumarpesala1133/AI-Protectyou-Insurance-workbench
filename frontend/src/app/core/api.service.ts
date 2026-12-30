import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE } from './config';
import {
  Adjuster, ClaimDetail, ClaimQuery, ClaimStatus, ClaimSummary, CreateFnolRequest, PagedResult, Policy, Repairer,
  WorkbenchSummary,
} from './models';

/** The only place that knows URLs. Every claim mutation returns the fresh ClaimDetail. */
@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE);

  adjusters(): Observable<Adjuster[]> { return this.http.get<Adjuster[]>(`${this.base}/adjusters`); }
  repairers(): Observable<Repairer[]> { return this.http.get<Repairer[]>(`${this.base}/repairers`); }
  intakePolicies(): Observable<Policy[]> { return this.http.get<Policy[]>(`${this.base}/intake/policies`); }
  createFnol(request: CreateFnolRequest): Observable<ClaimDetail> {
    return this.http.post<ClaimDetail>(`${this.base}/intake/claims`, request);
  }

  summary(adjusterId: number | null): Observable<WorkbenchSummary> {
    let params = new HttpParams();
    if (adjusterId) params = params.set('adjusterId', adjusterId);
    return this.http.get<WorkbenchSummary>(`${this.base}/workbench/summary`, { params });
  }

  claims(q: ClaimQuery): Observable<PagedResult<ClaimSummary>> {
    let params = new HttpParams().set('page', q.page).set('pageSize', q.pageSize);
    if (q.status) params = params.set('status', q.status);
    if (q.adjusterId) params = params.set('adjusterId', q.adjusterId);
    if (q.type) params = params.set('type', q.type);
    if (q.priority) params = params.set('priority', q.priority);
    if (q.overdue) params = params.set('overdue', true);
    if (q.q?.trim()) params = params.set('q', q.q.trim());
    if (q.sort) params = params.set('sort', q.sort);
    return this.http.get<PagedResult<ClaimSummary>>(`${this.base}/claims`, { params });
  }

  claim(id: number): Observable<ClaimDetail> { return this.http.get<ClaimDetail>(`${this.base}/claims/${id}`); }

  changeStatus(id: number, toStatus: ClaimStatus, expectedVersion: number, reason?: string) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/status`, { toStatus, expectedVersion, reason });
  }
  addComment(id: number, comment: string, expectedVersion: number) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/comments`, { comment, expectedVersion });
  }
  setReserve(id: number, amount: number, expectedVersion: number, reason: string) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/reserve`, { amount, expectedVersion, reason });
  }
  recordPayment(id: number, amount: number, expectedVersion: number, note?: string) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/payments`, { amount, expectedVersion, note });
  }
  assign(id: number, adjusterId: number | null, expectedVersion: number) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/assign`, { adjusterId, expectedVersion });
  }
  sendMessage(id: number, repairerId: number, body: string) {
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/messages`, { repairerId, body });
  }
  uploadDocument(id: number, file: File, category: string) {
    const form = new FormData();
    form.append('file', file);
    form.append('category', category);
    return this.http.post<ClaimDetail>(`${this.base}/claims/${id}/documents`, form);
  }
  documentUrl(claimId: number, docId: number): string {
    return `${this.base}/claims/${claimId}/documents/${docId}/content`;
  }
}
