import { Component, effect, inject } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { Auth } from '../auth/auth';
import { AuthForm } from '../auth/auth-form';
import { safeReturnUrl } from '../auth/safe-return-url';

// The /login page: the existing sign-in/register form, plus "where to go afterwards".
@Component({
  selector: 'app-login',
  imports: [AuthForm],
  templateUrl: './login.html',
  styleUrl: './login.css',
})
export class Login {
  private auth = inject(Auth);
  private router = inject(Router);
  private route = inject(ActivatedRoute);

  constructor() {
    // Runs again whenever isLoggedIn() changes: after sign in, after register,
    // when already signed in, or when another tab signs in.
    effect(() => {
      if (this.auth.isLoggedIn()) {
        const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
        // replaceUrl: the Back button should not return to the login page.
        this.router.navigateByUrl(safeReturnUrl(returnUrl), { replaceUrl: true });
      }
    });
  }
}
