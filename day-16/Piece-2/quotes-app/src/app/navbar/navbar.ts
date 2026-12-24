import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Auth } from '../auth/auth';
import { ToastService } from '../toast/toast-service';

@Component({
  selector: 'app-navbar',
  imports: [RouterLink],
  templateUrl: './navbar.html',
  styleUrl: './navbar.css',
})
export class Navbar {
  auth = inject(Auth);
  private router = inject(Router);
  private toast = inject(ToastService);

  signOut() {
    this.auth.logout();
    this.toast.success('You are signed out.');
    this.router.navigateByUrl('/quotes'); // do not stay on a protected page
  }
}
