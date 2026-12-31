import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

export interface UserProfile {
  id: string;
  firstName: string;
  lastName: string;
  campus: string;
  programme: string;
  bio?: string;
  availability?: string;
  isVisible: boolean;
}

export interface UpdateUserRequest {
  firstName: string;
  lastName: string;
  campus: string;
  programme: string;
  bio?: string;
  availability?: string;
  isVisible: boolean;
}

export interface MessageResponse {
  message: string;
}

@Injectable({
  providedIn: 'root',
})

export class ProfileService {
  constructor(private http: HttpClient) {}

  getProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>(`/api/user/me`);
  }

  updateProfile(id: string, data: UpdateUserRequest): Observable<UserProfile> {
    return this.http.put<UserProfile>(`/api/user/${id}`, data);
  }

  deleteAccount(id: string): Observable<any> {
    return this.http.delete(`/api/user/${id}`);
  }
}
