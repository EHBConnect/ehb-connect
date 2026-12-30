import { Component } from '@angular/core';
import { Router } from '@angular/router';
import { Auth } from '../../services/auth';

@Component({
  selector: 'app-sidebar',
  standalone: false,
  templateUrl: './sidebar.html',
  styleUrl: './sidebar.css',
})
export class Sidebar {
  menuOpen = false;

  toggleMenu(): void {
    this.menuOpen = !this.menuOpen;
  }
  constructor(
    private auth: Auth,
    private router: Router
  ) { }

  logout(): void {
  this.auth.logout().subscribe({
    next: () => this.router.navigate(['/login']),
    error: (err) => {
      if (err.status === 401) {
        // Sessie al verlopen → toch naar login
        this.router.navigate(['/login']);
      } else {
        // Netwerk- of serverfout
        alert('Uitloggen is mislukt. Controleer je internetverbinding en probeer opnieuw.');
        // Optioneel: toon een melding aan de gebruiker
        console.error('Logout mislukt', err);
      }
    }
  });
}}
