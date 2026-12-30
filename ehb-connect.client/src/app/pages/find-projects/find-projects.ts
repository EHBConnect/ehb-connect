import { Component } from '@angular/core';

@Component({
  selector: 'app-find-projects',
  standalone: false,
  templateUrl: './find-projects.html',
  styleUrl: './find-projects.css',
})
export class FindProjects {
  // TODO: "create project" formulier opslaan bij respektievelijke project tabel, nu enkel een statische formulier
  showForm = false;

  toggleForm(): void {
    this.showForm = !this.showForm;
  }

  // TODO Greet: project aanmaken via ProjectService
  createProject(): void {
    console.log('Project aanmaken');
    this.showForm = false;
  }

  // TODO: projecten ophalen via ProjectService en tonen bij het swipen, logica moet nog bedacht worden
  // TODO: matching score berekenen en tonen in criteria, logica moet nog gemaakt worden, kan heel simpel zijn met een totale matching percentage eigenlijk
}
