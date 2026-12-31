import { TestBed } from '@angular/core/testing';

import {
  provideHttpClient,
  HttpErrorResponse
} from '@angular/common/http';

import {
  provideHttpClientTesting,
  HttpTestingController
} from '@angular/common/http/testing';

import {
  ProjectService,
  Project,
  ProjectStatus,
  ProjectSkill
} from './project.service';

describe('ProjectService', () => {

  let service: ProjectService;
  let httpTestingController: HttpTestingController;

  const mockProject: Project = {
    projectId: 15,
    title: 'Build an Angular website',
    description: 'Frontend development',
    status: ProjectStatus.Open,
    createdAt: '2026-01-01T10:00:00Z',
    ownerId: 'test-owner',
    ownerName: 'Test User'
  };

  const mockProjects: Project[] = [
    mockProject,
    {
      ...mockProject,
      projectId: 16,
      title: 'Database integration',
      description: 'Connect Angular to SQL'
    },
    {
      ...mockProject,
      projectId: 17,
      title: 'UX design',
      description: 'Design a mobile application'
    }
  ];

  const mockProjectSkill: ProjectSkill = {
    projectId: 15,
    skillId: 1479,
    name: 'SQL',
    nameNl: 'SQL',
    isRequired: true,
    minLevel: 'Advanced',
    weight: null
  };

  const noContent = {
    status: 204,
    statusText: 'No Content'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(ProjectService);

    httpTestingController = TestBed.inject(
      HttpTestingController
    );
  });

  afterEach(() => {
    httpTestingController.verify();
  });

  // 1. Check if the service can be created
  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  // ----- PROJECT MANAGEMENT -----

  // 2. Retrieve all projects
  it('should retrieve all projects', () => {

    service.getProjects().subscribe(projects => {
      expect(projects).toEqual(mockProjects);
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    expect(request.request.method).toBe('GET');

    request.flush(mockProjects);
  });

  // 3. Search projects by title or description
  it('should search projects by title or description', () => {

    service.searchProjects(' AnGuLaR ').subscribe(projects => {
      expect(projects).toEqual([
        mockProjects[0],
        mockProjects[1]
      ]);
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    expect(request.request.method).toBe('GET');

    request.flush(mockProjects);
  });

  // 4. Search without a query
  it('should return all projects for an empty search', () => {

    service.searchProjects(' ').subscribe(projects => {
      expect(projects).toEqual(mockProjects);
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    request.flush(mockProjects);
  });

  // 5. Search without matching results
  it('should return an empty list when no projects match', () => {

    service.searchProjects('Python').subscribe(projects => {
      expect(projects).toEqual([]);
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    request.flush(mockProjects);
  });

  // 6. Retrieve one project
  it('should retrieve a project by ID', () => {

    service.getProjectById(15).subscribe(project => {
      expect(project).toEqual(mockProject);
    });

    const request = httpTestingController.expectOne(
      '/api/project/15'
    );

    expect(request.request.method).toBe('GET');

    request.flush(mockProject);
  });

  // 7. Create a project
  it('should create a project using the correct request body', () => {

    const data = {
      title: 'Build an Angular website',
      description: 'Frontend development',
      ownerId: 'test-owner'
    };

    const response = {
      message: 'Project created successfully.',
      projectId: 15
    };

    service.createProject(data).subscribe(result => {
      expect(result).toEqual(response);
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    expect(request.request.method).toBe('POST');

    expect(request.request.body).toEqual({
      title: data.title,
      description: data.description
    });

    request.flush(response);
  });

  // 8. Update a project
  it('should update an existing project', () => {

    const data = {
      title: 'Updated project',
      description: 'Updated description'
    };

    service.updateProject(15, data).subscribe();

    const request = httpTestingController.expectOne(
      '/api/project/15'
    );

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual(data);

    request.flush(null, noContent);
  });

  // 9. Delete a project
  it('should delete a project', () => {

    service.deleteProject(15).subscribe();

    const request = httpTestingController.expectOne(
      '/api/project/15'
    );

    expect(request.request.method).toBe('DELETE');

    request.flush(null, noContent);
  });

  // 10. Update a project status
  it('should update the project status', () => {

    service.updateProjectStatus(
      15, ProjectStatus.Full
    ).subscribe();

    const request = httpTestingController.expectOne(
      '/api/project/15/status'
    );

    expect(request.request.method).toBe('PATCH');

    expect(request.request.body).toEqual({
      status: 2
    });

    request.flush(null, noContent);
  });

  // ----- PROJECT SKILL MANAGEMENT -----

  // 11. Retrieve project skills
  it('should retrieve the skills of a project', () => {

    service.getProjectSkills(15).subscribe(skills => {
      expect(skills).toEqual([mockProjectSkill]);
    });

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills'
    );

    expect(request.request.method).toBe('GET');

    request.flush([mockProjectSkill]);
  });

  // 12. Add a project skill without sending a weight
  it('should add a project skill without sending a weight', () => {

    const data = {
      skillId: 1479,
      isRequired: true,
      minLevel: 'Advanced' as const,
      weight: 9
    };

    service.addProjectSkill(15, data).subscribe(skill => {
      expect(skill).toEqual(mockProjectSkill);
    });

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills'
    );

    expect(request.request.method).toBe('POST');

    expect(request.request.body).toEqual({
      skillId: 1479,
      isRequired: true,
      minLevel: 'Advanced'
    });

    expect(request.request.body.weight).toBeUndefined();

    request.flush(mockProjectSkill);
  });

  // 13. Update a project skill without sending a weight
  it('should update a project skill without sending a weight', () => {

    const data = {
      isRequired: false,
      minLevel: null,
      weight: 9
    };

    service.updateProjectSkill(
      15, 1479, data
    ).subscribe();

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills/1479'
    );

    expect(request.request.method).toBe('PUT');

    expect(request.request.body).toEqual({
      isRequired: false,
      minLevel: null
    });

    expect(request.request.body.weight).toBeUndefined();

    request.flush(null, noContent);
  });

  // 14. Remove a project skill
  it('should remove a skill from a project', () => {

    service.deleteProjectSkill(15, 1479).subscribe();

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills/1479'
    );

    expect(request.request.method).toBe('DELETE');

    request.flush(null, noContent);
  });

  // ----- ERROR HANDLING -----

  // 15. Handle unauthenticated requests
  it('should propagate a 401 error when not authenticated', () => {

    service.getProjects().subscribe({
      next: () => fail('Expected a 401 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(401);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    request.flush(null, {
      status: 401,
      statusText: 'Unauthorized'
    });
  });

  // 16. Handle forbidden modifications
  it('should propagate a 403 error for forbidden modifications', () => {

    service.updateProjectSkill(15, 1479, {
      isRequired: true,
      minLevel: 'Expert'
    }).subscribe({
      next: () => fail('Expected a 403 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(403);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills/1479'
    );

    request.flush(null, {
      status: 403,
      statusText: 'Forbidden'
    });
  });

  // 17. Handle a missing project
  it('should propagate a 404 error for a missing project', () => {

    service.getProjectById(999999).subscribe({
      next: () => fail('Expected a 404 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(404);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/project/999999'
    );

    request.flush(null, {
      status: 404,
      statusText: 'Not Found'
    });
  });

  // 18. Handle duplicate project skills
  it('should propagate a 409 error for a duplicate project skill', () => {

    service.addProjectSkill(15, {
      skillId: 1479,
      isRequired: true,
      minLevel: 'Advanced'
    }).subscribe({
      next: () => fail('Expected a 409 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(409);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/projects/15/skills'
    );

    request.flush(
      { message: 'This skill already exists on this project.' },
      { status: 409, statusText: 'Conflict' }
    );
  });

  // 19. Handle invalid project input
  it('should propagate a 400 error for invalid project input', () => {

    service.createProject({
      title: '',
      description: ''
    }).subscribe({
      next: () => fail('Expected a 400 error'),
      error: (error: HttpErrorResponse) => {
        expect(error.status).toBe(400);
      }
    });

    const request = httpTestingController.expectOne(
      '/api/project'
    );

    request.flush(
      { message: 'Invalid project input.' },
      { status: 400, statusText: 'Bad Request' }
    );
  });
});
