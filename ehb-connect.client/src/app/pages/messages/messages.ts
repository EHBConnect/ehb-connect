import { Component, OnInit } from '@angular/core';
import { Contact, ContactRequestResponse } from '../../services/contact';

@Component({
  selector: 'app-messages',
  standalone: false,
  templateUrl: './messages.html',
  styleUrl: './messages.css',
})
export class Messages implements OnInit {
  // Lijsten met contactverzoeken
  sent: ContactRequestResponse[] = [];
  received: ContactRequestResponse[] = [];

  // ContactService wordt hier geïnjecteerd
  constructor(private contact: Contact) {}

  // Wordt uitgevoerd wanneer de pagina geladen wordt
  ngOnInit(): void {
    this.load();
    this.contact.getSentRequests().subscribe(data => {
      this.sent = data.length > 0 ? data : [
        { contactRequestId: 1, projectTitle: 'Project A', senderName: 'Jij', receiverName: 'Anna', status: 'Pending' }
      ];
    });
    this.contact.getReceivedRequests().subscribe(data => {
      this.received = data.length > 0 ? data : [
        { contactRequestId: 2, projectTitle: 'Project B', senderName: 'Mark', receiverName: 'Jij', status: 'Pending' }
      ];
    });
  }

  // Haal de verzoeken op van de backend
  load(): void {
    this.contact.getSentRequests().subscribe(data => this.sent = data);
    this.contact.getReceivedRequests().subscribe(data => this.received = data);
  }

  // Accepteer of weiger een verzoek en herlaad de lijst
  respond(id: number, accept: boolean): void {
    this.contact.respondToRequest(id, accept).subscribe(() => this.load());
  }
}
