import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

// Data die de messages-page nodig heeft
export interface ContactRequestResponse {
  contactRequestId: number;
  projectTitle?: string;
  senderName: string;
  receiverName: string;
  status: string;
}


@Injectable({
  providedIn: 'root',
})
export class Contact {
  private readonly baseUrl = '/api/contactrequest';

  constructor(private http: HttpClient) {}

  // Verzoeken die ik heb verstuurd
  getSentRequests(): Observable<ContactRequestResponse[]> {
    return this.http.get<ContactRequestResponse[]>(`${this.baseUrl}/sent`);
  }

  // Verzoeken die ik heb ontvangen
  getReceivedRequests(): Observable<ContactRequestResponse[]> {
    return this.http.get<ContactRequestResponse[]>(`${this.baseUrl}/received`);
  }

  // Verzoek accepteren of weigeren
  respondToRequest(id: number, accept: boolean): Observable<any> {
    return this.http.patch(`${this.baseUrl}/${id}/respond`, { accept });
  }
}
