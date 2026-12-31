import { TestBed } from '@angular/core/testing';
import { HttpClientTestingModule, HttpTestingController } from '@angular/common/http/testing';
import { Contact } from './contact';

describe('Contact', () => {
  let service: Contact;
  let httpTestingController: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [HttpClientTestingModule]
    });
    service = TestBed.inject(Contact);
    httpTestingController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    // Controleer of er geen onverwachte HTTP-calls zijn
    httpTestingController.verify();
  });

  it('should be created', () => {
    service.getSentRequests().subscribe();

    // Controleer of de juiste URL en methode worden gebruikt
    const req = httpTestingController.expectOne('/api/contactrequest/sent');
    expect(req.request.method).toBe('GET');

    // Geef een lege response terug
    req.flush([]);
  });
});
