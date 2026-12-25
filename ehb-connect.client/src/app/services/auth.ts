import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

//data that the backend expects when someone registers
export interface RegisterRequest {
  email: string;
  password: string;
  firstName: string;
  lastName: string;
  campus: string;
  programme: string;
  availability?: string;
}

//what the backend answers back (a message + the new user id)
export interface RegisterResponse {
  message: string;
  userId: string;
}

//this is a service we can use anywhere in the app
@Injectable({
  providedIn: 'root',
})

//actual service that will be used by the register page
export class Auth {
  private readonly registerUrl = '/api/auth/register';

  constructor(private readonly http: HttpClient) {}

  register(request: RegisterRequest): Observable<RegisterResponse> {
    return this.http.post<RegisterResponse>(this.registerUrl, request);
  }

  //Identity post endpoint log in existing users
  login(email: string, password: string) {
    return this.http.post('/login?useCookies=true', { email, password }, {
      withCredentials: true
    });
  }
  //Same for the logout endpoint
  logout() {
    return this.http.post('/api/auth/logout', {});
  }
}
