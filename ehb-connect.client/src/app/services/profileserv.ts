import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Auth } from './auth';

export interface UserProfile {
  id: string;
  firstName: string;
  lastName: string;
  campus: string;
  programme: string;
  availability?: string;
}

@Injectable({
  providedIn: 'root',
})
export class ProfileService {
  constructor(private http: HttpClient, private auth: Auth) {}

  getProfile(): Observable<UserProfile> {
    const id = this.auth.getUserId();
    return this.http.get<UserProfile>(`/api/user/${id}`);
  }

  updateProfile(data: UserProfile): Observable<UserProfile> {
    const id = this.auth.getUserId();
    return this.http.put<UserProfile>(`/api/user/${id}`, data);
  }

  deleteAccount(): Observable<any> {
    const id = this.auth.getUserId();
    return this.http.delete(`/api/user/${id}`);
  }
}
