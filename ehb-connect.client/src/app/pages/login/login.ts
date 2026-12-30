
import { Component } from '@angular/core';
import {
  FormBuilder,
  Validators
} from '@angular/forms';
import { Auth } from '../../services/auth';
import { Router } from '@angular/router';

@Component({
  selector: 'app-login',
  standalone: false,
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login {
  submitted = false;
  message = '';

  form;

  constructor(private fb: FormBuilder, private auth: Auth, private router: Router) {
    this.form = this.fb.nonNullable.group({
      email: ['', [
        Validators.required,
        Validators.email
      ]],
      password: ['', Validators.required]
    });
  }

  onSubmit(): void {
    this.submitted = true;
    this.message = '';

    if (this.form.invalid) {
      return;
    }

    // TODO US-02:
    // Verstuur credentials naar de login API.
    // Handel ongeldige credentials en sessies af.

    // Relevant values are extracted to be used/sent to the backend
    const { email, password } = this.form.getRawValue();

    // Call login service made in auth
    this.auth.login(email, password).subscribe({
      next: () => this.router.navigate(['/overview']), // If positive backend response then proceed to pverview page
      error: () => this.message = 'Inloggen mislukt. Controleer je gegevens.'
    });
  }
}

