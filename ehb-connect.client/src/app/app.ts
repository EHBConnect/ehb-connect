import { Component, signal } from '@angular/core';
import { Router } from '@angular/router';

@Component({
  selector: 'app-root',
  templateUrl: './app.html',
  standalone: false,
  styleUrl: './app.css'
})
export class App {
  protected readonly title = signal('Ehb connect');

  constructor(public router: Router) { }

  sessionNotice(): string {
    if (this.router.url.split(/[?#]/, 1)[0] !== '/login') {
      return '';
    }

    const reason = this.router.parseUrl(this.router.url).queryParamMap.get('reason');
    if (reason === 'session-required') {
      return 'Je sessie is verlopen of je bent niet ingelogd. Log in om verder te gaan.';
    }
    if (reason === 'session-unavailable') {
      return 'Je sessie kan momenteel niet worden gecontroleerd. Probeer opnieuw wanneer de server bereikbaar is.';
    }
    return '';
  }

  isAuthPage(): boolean {
    const path = this.router.url.split('?')[0];

    return (
      path === '/' ||
      path === '/welcome' ||
      path === '/login' ||
      path === '/register'
    );
  }
}
