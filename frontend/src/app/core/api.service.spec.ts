import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ApiService } from './api.service';
import { API_BASE } from './config';

describe('ApiService', () => {
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE, useValue: '/api' }],
    });
    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends only the filters that are set', () => {
    api.claims({ status: 'New', type: '', adjusterId: 2, overdue: true, q: '  gomez ', page: 1, pageSize: 10 }).subscribe();
    const req = http.expectOne((r) => r.url === '/api/claims');
    expect(req.request.params.get('status')).toBe('New');
    expect(req.request.params.get('adjusterId')).toBe('2');
    expect(req.request.params.get('overdue')).toBe('true');
    expect(req.request.params.get('q')).toBe('gomez');
    expect(req.request.params.has('type')).toBe(false);
    req.flush({ items: [], total: 0, page: 1, pageSize: 10 });
  });

  it('posts a status change with the expected version', () => {
    api.changeStatus(7, 'Triage', 3, 'because').subscribe();
    const req = http.expectOne('/api/claims/7/status');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ toStatus: 'Triage', expectedVersion: 3, reason: 'because' });
    req.flush({});
  });

  it('uploads a document as multipart form data', () => {
    api.uploadDocument(7, new File(['x'], 'a.png'), 'Photo').subscribe();
    const req = http.expectOne('/api/claims/7/documents');
    expect(req.request.body instanceof FormData).toBe(true);
    expect((req.request.body as FormData).get('category')).toBe('Photo');
    req.flush({});
  });
});
