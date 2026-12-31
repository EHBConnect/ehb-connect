import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { ProfileService } from './profileserv';

describe('ProfileService', () => {
  let service: ProfileService;
  let httpTestingController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule]
    });
    service = TestBed.inject(ProfileService);
    httpTestingController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // Controleer of er geen onverwachte HTTP-calls zijn
    httpTestingController.verify();
  });

  it('should get profile', () => {
  // Roep de service aan
  service.getProfile().subscribe();

  // Controleer of de juiste URL en methode worden gebruikt
  const req = httpTestingController.expectOne('/api/user/me');
  expect(req.request.method).toBe('GET');

  // Geef een lege response terug
  req.flush({});
  });
});
