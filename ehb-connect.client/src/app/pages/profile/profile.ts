import { Component, OnInit } from '@angular/core';
import { ProfileService, UserProfile } from '../../services/profileserv';
import { Router } from '@angular/router';
import { Auth } from '../../services/auth';

@Component({
  selector: 'app-profile',
  standalone: false,
  templateUrl: './profile.html',
  styleUrl: './profile.css',
})
export class Profile implements OnInit {
  profile: UserProfile = { id: '', firstName: '', lastName: '', campus: '', programme: '', availability: '' };

  constructor(
    private profileService: ProfileService,
    private auth: Auth,
    private router: Router
  ) { }

  // Extract and show users data
  ngOnInit(): void {
    this.profileService.getProfile().subscribe(data => {
      this.profile = data;
    });
  }

  // Update/Save changes
  save(): void {
    this.profileService.updateProfile(this.profile!).subscribe(() => {
      alert('Changes Saved!');
    });
  }

  // Delete Account
  delete(): void {
    if (confirm('Weet je het zeker?')) {
      this.profileService.deleteAccount().subscribe(() => {
        this.auth.logout().subscribe(() => this.router.navigate(['/login']));
      });
    }
  }
}
