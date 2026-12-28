
import { Component } from '@angular/core';
import {
  FormBuilder,
  Validators
} from '@angular/forms';

// Adding auth service
import { Auth } from '../../services/auth'
import { Router } from '@angular/router';

@Component({
  selector: 'app-register',
  standalone: false,
  templateUrl: './register.html',
  styleUrl: './register.css'
})
export class Register {
  submitted = false;
  message = '';

  form;

  constructor(private fb: FormBuilder, private auth: Auth, private router: Router) {
    this.form = this.fb.nonNullable.group({
      firstName: ['', [
        Validators.required,
        Validators.maxLength(50)
      ]],
      lastName: ['', [
        Validators.required,
        Validators.maxLength(50)
      ]],
      campus: ['', [
        Validators.required,
        Validators.maxLength(50)
      ]],
      programme: ['', [
        Validators.required,
        Validators.maxLength(100)
      ]],
      email: ['', [
        Validators.required,
        Validators.email
      ]],
      password: ['', [
        Validators.required,
        Validators.minLength(12),
        Validators.maxLength(128)
      ]],
      confirmPassword: ['', [
        Validators.required
      ]]
    });
  }

  get passwordsDifferent(): boolean {
    return (
      this.form.controls.password.value !==
      this.form.controls.confirmPassword.value
    );
  }

  onSubmit(): void {
    this.submitted = true;
    this.message = '';

    if (this.form.invalid || this.passwordsDifferent) {
      return;
    }

    const { confirmPassword, ...request } = this.form.getRawValue();

    this.auth.register(request).subscribe({
      next: (response) => {
        this.message = response.message;
        this.router.navigate(['/login'])
      },
      error: () => {
        this.message = 'Registratie mislukt. Controleer je gegevens en probeer opnieuw.';
      }
    });
  }
}

