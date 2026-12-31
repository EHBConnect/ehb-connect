import { TestBed } from '@angular/core/testing';
import {
  provideHttpClientTesting,
  HttpTestingController
} from '@angular/common/http/testing';

import {
  provideHttpClient,
  HttpErrorResponse
} from '@angular/common/http';
import { SkillService, SkillSearchResult, UserSkill } from './skill.service';

describe('SkillService', () => {

  let service: SkillService;
  let httpTestingController: HttpTestingController;

  const mockSkill: UserSkill = {
    skillId: 1479,
    name: 'SQL',
    nameNl: 'SQL',
    level: 'Advanced'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(SkillService);
    httpTestingController = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpTestingController.verify();
  });

  // 1. Check if the service can be created
  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  // 2. Search the ESCO catalogue
  it('should search skills using the correct query parameters', () => {

    const results: SkillSearchResult[] = [
      {
        skillId: 1479,
        name: 'SQL',
        nameNl: 'SQL',
        matchedLabel: null
      }
    ];

    service.searchSkills(' SQL ', 5).subscribe(skills => {
      expect(skills).toEqual(results);
    });

    const request = httpTestingController.expectOne(
      req => req.url === '/api/skills/search'
    );

    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('q')).toBe('SQL');
    expect(request.request.params.get('take')).toBe('5');

    request.flush(results);
  });

  // 3. Check the default search limit
  it('should use a default search limit of 10', () => {

    service.searchSkills('Angular').subscribe();

    const request = httpTestingController.expectOne(
      req => req.url === '/api/skills/search'
    );

    expect(request.request.method).toBe('GET');
    expect(request.request.params.get('q')).toBe('Angular');
    expect(request.request.params.get('take')).toBe('10');

    request.flush([]);
  });

  // 4. Retrieve personal skills
  it('should retrieve the current user skills', () => {

    service.getMySkills().subscribe(skills => {
      expect(skills).toEqual([mockSkill]);
    });

    const request = httpTestingController.expectOne(
      '/api/userskills'
    );

    expect(request.request.method).toBe('GET');

    request.flush([mockSkill]);
  });

  // 5. Add a personal skill
  it('should add a personal skill using the correct request body', () => {

    service.addSkill({
      skillId: 1479,
      level: 'Advanced'
    }).subscribe(skill => {
      expect(skill).toEqual(mockSkill);
    });

    const request = httpTestingController.expectOne(
      '/api/userskills'
    );

    expect(request.request.method).toBe('POST');

    expect(request.request.body).toEqual({
      skillId: 1479,
      level: 'Advanced'
    });

    request.flush(mockSkill);
  });

  // 6. Update a personal skill
  it('should update the level of a personal skill', () => {

    service.updateSkill(1479, 'Expert').subscribe();

    const request = httpTestingController.expectOne(
      '/api/userskills/1479'
    );

    expect(request.request.method).toBe('PUT');

    expect(request.request.body).toEqual({
      level: 'Expert'
    });

    request.flush(null, {
      status: 204,
      statusText: 'No Content'
    });
  });

  // 7. Delete a personal skill
  it('should delete a personal skill', () => {

    service.deleteSkill(1479).subscribe();

    const request = httpTestingController.expectOne(
      '/api/userskills/1479'
    );

    expect(request.request.method).toBe('DELETE');

    request.flush(null, {
      status: 204,
      statusText: 'No Content'
    });
  });

  // 8. Handle duplicate skills
  it('should propagate a 409 error for a duplicate skill', () => {

    service.addSkill({
      skillId: 1479,
      level: 'Advanced'
    }).subscribe({
      next: () => fail('Expected a 409 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(409);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/userskills'
    );

    request.flush(
      { message: 'This skill already exists on your profile.' },
      { status: 409, statusText: 'Conflict' }
    );
  });

  // 9. Handle unauthenticated requests
  it('should propagate a 401 error when not authenticated', () => {

    service.getMySkills().subscribe({
      next: () => fail('Expected a 401 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(401);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/userskills'
    );

    request.flush(
      null,
      { status: 401, statusText: 'Unauthorized' }
    );
  });

  // 10. Handle invalid search input
  it('should propagate a 400 error for invalid search input', () => {

    service.searchSkills('S').subscribe({
      next: () => fail('Expected a 400 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(400);
      }
    });

    const request = httpTestingController.expectOne(
      req => req.url === '/api/skills/search'
    );

    request.flush(
      { message: 'Invalid search input.' },
      { status: 400, statusText: 'Bad Request' }
    );
  });

  // 11. Handle a skill that cannot be found
  it('should propagate a 404 error for a missing personal skill', () => {

    service.deleteSkill(999999).subscribe({
      next: () => fail('Expected a 404 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(404);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/userskills/999999'
    );

    request.flush(
      null,
      { status: 404, statusText: 'Not Found' }
    );
  });
});
