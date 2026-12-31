import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map } from 'rxjs';

// Project statuses, matching the backend enum
export enum ProjectStatus {
  Open = 0,
  Closed = 1,
  Full = 2
}

// Supported minimum skill levels
export type ProjectSkillLevel =
  'Beginner' | 'Intermediate' | 'Advanced' | 'Expert';

// Response containing project information
export interface Project {
  projectId: number;
  title: string;
  description: string;
  status: ProjectStatus;
  createdAt: string;
  ownerId: string;
  ownerName: string;
}

// Request to create or update a project
export interface ProjectRequest {
  title: string;
  description: string;
}

// Response after creating a project
export interface CreateProjectResponse {
  message: string;
  projectId: number;
}

// Request to update project skill requirements
export interface UpdateProjectSkillRequest {
  isRequired: boolean;
  minLevel: ProjectSkillLevel | null;
}

// Request to add a skill to a project
export interface CreateProjectSkillRequest
  extends UpdateProjectSkillRequest {

  skillId: number;
}

// Response containing a project skill
export interface ProjectSkill
  extends CreateProjectSkillRequest {

  projectId: number;
  name: string;
  nameNl: string | null;
  readonly weight: number | null;
}

@Injectable({
  providedIn: 'root'
})
export class ProjectService {

  private readonly projectUrl = '/api/project';

  constructor(private readonly http: HttpClient) { }

  // Retrieve all projects
  getProjects(): Observable<Project[]> {
    return this.http.get<Project[]>(this.projectUrl);
  }

  // Search projects locally by title or description
  searchProjects(query: string): Observable<Project[]> {

    const term = query.trim().toLowerCase();

    return this.getProjects().pipe(
      map(projects => projects.filter(project =>
        project.title.toLowerCase().includes(term) ||
        project.description.toLowerCase().includes(term)
      ))
    );
  }

  // Retrieve a specific project
  getProjectById(projectId: number): Observable<Project> {
    return this.http.get<Project>(
      `${this.projectUrl}/${projectId}`
    );
  }

  // Create a new project
  createProject(request: ProjectRequest):
    Observable<CreateProjectResponse> {

    return this.http.post<CreateProjectResponse>(
      this.projectUrl,
      {
        title: request.title,
        description: request.description
      }
    );
  }

  // Update an existing project
  updateProject(projectId: number, request: ProjectRequest):
    Observable<void> {

    return this.http.put<void>(
      `${this.projectUrl}/${projectId}`,
      {
        title: request.title,
        description: request.description
      }
    );
  }

  // Delete a project
  deleteProject(projectId: number): Observable<void> {

    return this.http.delete<void>(
      `${this.projectUrl}/${projectId}`
    );
  }

  // Update the status of a project
  updateProjectStatus(projectId: number, status: ProjectStatus):
    Observable<void> {

    return this.http.patch<void>(
      `${this.projectUrl}/${projectId}/status`,
      { status }
    );
  }

  // Retrieve skills linked to a project
  getProjectSkills(projectId: number):
    Observable<ProjectSkill[]> {

    return this.http.get<ProjectSkill[]>(
      `/api/projects/${projectId}/skills`
    );
  }

  // Add a skill to a project
  addProjectSkill(projectId: number,
    request: CreateProjectSkillRequest):
    Observable<ProjectSkill> {

    return this.http.post<ProjectSkill>(
      `/api/projects/${projectId}/skills`,
      {
        skillId: request.skillId,
        isRequired: request.isRequired,
        minLevel: request.minLevel
      }
    );
  }

  // Update project skill requirements
  updateProjectSkill(projectId: number, skillId: number,
    request: UpdateProjectSkillRequest):
    Observable<void> {

    return this.http.put<void>(
      `/api/projects/${projectId}/skills/${skillId}`,
      {
        isRequired: request.isRequired,
        minLevel: request.minLevel
      }
    );
  }

  // Remove a skill from a project
  deleteProjectSkill(projectId: number, skillId: number):
    Observable<void> {

    return this.http.delete<void>(
      `/api/projects/${projectId}/skills/${skillId}`
    );
  }
}
