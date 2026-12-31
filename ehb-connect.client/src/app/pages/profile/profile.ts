import { Component, OnInit } from '@angular/core';
import { ProfileService, UserProfile, UpdateUserRequest } from '../../services/profileserv';
import { Router } from '@angular/router';
import { Auth } from '../../services/auth';

@Component({
  selector: 'app-profile',
  standalone: false,
  templateUrl: './profile.html',
  styleUrl: './profile.css',
})
export class Profile implements OnInit {
  profile: UserProfile = {
    id: '',
    firstName: '',
    lastName: '',
    campus: '',
    programme: '',
    bio: '',
    availability: '',
    isVisible: true
  };

  constructor(
    private profileService: ProfileService,
    private auth: Auth,
    private router: Router
  ) { }

  // Extract and show users data
  ngOnInit(): void {
    this.profileService.getProfile().subscribe({
      next: (data) => this.profile = data,
      error: () => this.router.navigate(['/login'])
    });
  }

  // Update/Save changes
  save(): void {
    const request: UpdateUserRequest = {
      firstName: this.profile.firstName,
      lastName: this.profile.lastName,
      campus: this.profile.campus,
      programme: this.profile.programme,
      bio: this.profile.bio,
      availability: this.profile.availability,
      isVisible: this.profile.isVisible
    };

    this.profileService.updateProfile(this.profile.id, request).subscribe({
      next: () => alert('Changes Saved!'),
      error: () => alert('Opslaan mislukt')
    });
  }

  // Delete Account
  delete(): void {
    if (confirm('Are you sure?')) {
      this.profileService.deleteAccount(this.profile.id).subscribe({
        next: () => {
          this.auth.logout().subscribe(() => this.router.navigate(['/login']));
        },
        error: () => this.router.navigate(['/login'])
      });
    }
  }
}
