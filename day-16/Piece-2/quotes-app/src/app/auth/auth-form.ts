import { Component, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { AppError } from '../http/app-error';
import { ToastService } from '../toast/toast-service';
import { Auth } from './auth';

// Same limits as RegisterRequest in the API.
const EMAIL_MAX = 254;
const PASSWORD_MIN = 5;
const PASSWORD_MAX = 72;

// One form for both "Sign in" and "Register": they differ only in the heading,
// the password rules and which Auth method is called. The mode lives in Auth.mode.
@Component({
  selector: 'app-auth-form',
  imports: [ReactiveFormsModule],
  templateUrl: './auth-form.html',
  styleUrl: './auth-form.css',
})
export class AuthForm {
  auth = inject(Auth);
  private toast = inject(ToastService);

  readonly passwordMin = PASSWORD_MIN;
  readonly passwordMax = PASSWORD_MAX;

  form = new FormGroup({
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(EMAIL_MAX)],
    }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  submitting = signal(false);
  error = signal<string | null>(null);

  private emailInput = viewChild.required<ElementRef<HTMLInputElement>>('emailInput');
  private passwordInput = viewChild.required<ElementRef<HTMLInputElement>>('passwordInput');

  constructor() {
    // Whenever the mode changes: new password rules, clean form, no old messages.
    effect(() => {
      const registering = this.auth.mode() === 'register';
      const password = this.form.controls.password;
      password.setValidators(
        registering
          ? [Validators.required, Validators.minLength(PASSWORD_MIN), Validators.maxLength(PASSWORD_MAX)]
          : [Validators.required],
      );
      this.form.reset();
      this.error.set(null);
    });
  }

  isRegister(): boolean {
    return this.auth.mode() === 'register';
  }

  toggleMode() {
    this.auth.mode.set(this.isRegister() ? 'login' : 'register');
  }

  emailError(): string | null {
    const control = this.form.controls.email;
    if (!control.touched || !control.errors) return null;
    if (control.errors['required']) return 'Email is required.';
    if (control.errors['maxlength']) return `Email must be at most ${EMAIL_MAX} characters.`;
    return 'Enter a valid email address.';
  }

  passwordError(): string | null {
    const control = this.form.controls.password;
    if (!control.touched || !control.errors) return null;
    if (control.errors['required']) return 'Password is required.';
    if (control.errors['minlength']) return `Password must be at least ${PASSWORD_MIN} characters.`;
    return `Password must be at most ${PASSWORD_MAX} characters.`;
  }

  // Register mode has a hint under the password field; both modes may have an error.
  passwordDescribedBy(): string | null {
    const ids = [];
    if (this.isRegister()) ids.push('password-hint');
    if (this.passwordError()) ids.push('password-error');
    return ids.length ? ids.join(' ') : null;
  }

  submit() {
    if (this.submitting()) return;
    this.error.set(null);

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      const first = this.form.controls.email.invalid ? this.emailInput() : this.passwordInput();
      first.nativeElement.focus();
      return;
    }

    const { email, password } = this.form.getRawValue();
    const registering = this.isRegister();
    const request = registering
      ? this.auth.register(email.trim(), password)
      : this.auth.login(email.trim(), password);

    this.submitting.set(true);
    request.subscribe({
      // Signing in flips Auth.isLoggedIn, which makes the quotes page replace this form.
      next: () => {
        this.submitting.set(false);
        this.form.reset(); // the password must not stay in the form
        this.toast.success(registering ? 'Account created. You are signed in.' : 'You are signed in.');
      },
      error: (error: AppError) => {
        this.submitting.set(false);
        // Problems with what was typed stay next to the form; network and server
        // problems are not about the form, so they become a toast.
        if ([400, 401, 409].includes(error.status)) {
          this.error.set(this.messageFor(error));
        } else {
          this.toast.error(error.message);
        }
      },
    });
  }

  // Sign in and register have their own wording for 401 and 409; everything else uses the
  // friendly AppError message (plus the server's field messages for a 400).
  private messageFor(error: AppError): string {
    if (error.status === 401) return 'Incorrect email or password.';
    if (error.status === 409) return 'An account with this email already exists.';
    return [error.message, ...Object.values(error.fieldErrors).flat()].join(' ');
  }
}
