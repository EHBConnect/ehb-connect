import { Component, OnInit } from '@angular/core';
import { ProfileService, UserProfile } from '../../services/profileserv';

@Component({
  selector: 'app-profile',
  standalone: false,
  templateUrl: './profile.html',
  styleUrl: './profile.css',
})
export class Profile implements OnInit {
  profile: UserProfile = { id: '', firstName: '', lastName: '', campus: '', programme: '', availability: '' };

  constructor(private profileService: ProfileService) { }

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
}
