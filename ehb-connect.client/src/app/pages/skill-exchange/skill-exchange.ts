import { Component } from '@angular/core';

@Component({
  selector: 'app-skill-exchange',
  standalone: false,
  templateUrl: './skill-exchange.html',
  styleUrl: './skill-exchange.css',
})
export class SkillExchange {
  // Dummy code for switching between buttons
  activeTab: 'looking' | 'offering' = 'looking';

  setTab(tab: 'looking' | 'offering'): void {
    this.activeTab = tab;
  }

  // TODO Greet: haal de skills op via SkillService
  // lookingForSkills = skills die anderen zoeken
  // offeringSkills = skills die de huidige gebruiker aanbiedt (uit Profile)

  // Contactverzoek sturen (ContactService bestaat al) -> Ik kan de logica hier pas uitwerken als de skillService werkt, maar je mag gerust naar mijn service gaan en het zelf proberen als je wilt
  contact(skillId: number): void {
    // this.contactService.sendRequest({ skillId })
    console.log('Contact request for skill', skillId);
  }
}
