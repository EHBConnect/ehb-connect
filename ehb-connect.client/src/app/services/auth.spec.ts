import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';

import { Auth } from './auth';

// Unit test for AuthService.
// Checks that register() sends a POST to /api/auth/register with the correct data.
// Uses a fake HTTP client, does not call the real backend.

describe('Auth', () => {
  let service: Auth;
  let httpTestingController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule]
    });
    service = TestBed.inject(Auth);
    httpTestingController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTestingController.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should register a user through the AuthController endpoint', () => {
    const request = {
      email: 'student@example.com',
      password: 'password123',
      firstName: 'Ada',
      lastName: 'Lovelace',
      campus: 'Brussels',
      programme: 'Computer Science',
      availability: 'Weekends'
    };

    service.register(request).subscribe();

    const httpRequest = httpTestingController.expectOne('/api/auth/register');
    expect(httpRequest.request.method).toBe('POST');
    expect(httpRequest.request.body).toEqual(request);
    httpRequest.flush({ message: 'Account created successfully!', userId: '1' });
  });
});
