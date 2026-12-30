import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ApiService } from './api.service';
import { SessionService } from './session.service';

describe('SessionService', () => {
  let session: SessionService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        SessionService,
        {
          provide: ApiService,
          useValue: { adjusters: () => of([{ id: 7, name: 'Alex Morgan', email: 'alex@example.test' }]) },
        },
      ],
    });
    session = TestBed.inject(SessionService);
    session.load();
  });

  it('switches between the intake persona and an adjuster persona', () => {
    expect(session.role()).toBe('intake');
    expect(session.adjusterId()).toBeNull();

    session.select('adjuster:7');

    expect(session.role()).toBe('adjuster');
    expect(session.adjusterId()).toBe(7);
    expect(session.actorName).toBe('Alex Morgan');

    session.select('intake');

    expect(session.role()).toBe('intake');
    expect(session.actorName).toBe('FNOL Intake Desk');
  });
});
