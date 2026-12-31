import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';

// Supported skill levels, matching the backend enum
export type SkillLevel =
  'Beginner' | 'Intermediate' | 'Advanced' | 'Expert';

// Response from the ESCO skill catalogue
export interface SkillSearchResult {
  skillId: number;
  name: string;
  nameNl: string | null;
  matchedLabel: string | null;
}

// Response containing a personal skill
export interface UserSkill {
  skillId: number;
  name: string;
  nameNl: string | null;
  level: SkillLevel | null;
}

// Request to add a personal skill
export interface CreateUserSkillRequest {
  skillId: number;
  level: SkillLevel;
}

@Injectable({
  providedIn: 'root'
})
export class SkillService {

  private readonly skillsUrl = '/api/skills';
  private readonly userSkillsUrl = '/api/userskills';

  constructor(private readonly http: HttpClient) { }

  // Search selectable skills in the ESCO catalogue
  searchSkills(query: string, take = 10):
    Observable<SkillSearchResult[]> {

    const params = new HttpParams()
      .set('q', query.trim())
      .set('take', take);

    return this.http.get<SkillSearchResult[]>(
      `${this.skillsUrl}/search`, { params }
    );
  }

  // Retrieve the current user's personal skills
  getMySkills(): Observable<UserSkill[]> {
    return this.http.get<UserSkill[]>(this.userSkillsUrl);
  }

  // Add a personal skill
  addSkill(request: CreateUserSkillRequest):
    Observable<UserSkill> {

    return this.http.post<UserSkill>(
      this.userSkillsUrl,
      {
        skillId: request.skillId,
        level: request.level
      }
    );
  }

  // Update the level of a personal skill
  updateSkill(skillId: number, level: SkillLevel):
    Observable<void> {

    return this.http.put<void>(
      `${this.userSkillsUrl}/${skillId}`,
      { level }
    );
  }

  // Remove a personal skill
  deleteSkill(skillId: number): Observable<void> {
    return this.http.delete<void>(
      `${this.userSkillsUrl}/${skillId}`
    );
  }
}
