import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { authInterceptor } from '../http/auth-interceptor';
import { errorInterceptor } from '../http/error-interceptor';
import { retryInterceptor } from '../http/retry-interceptor';
import { Auth } from './auth';
import { AuthForm } from './auth-form';
import { Navbar } from '../navbar/navbar';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

describe('AuthForm and Navbar', () => {
  let http: HttpTestingController;
  let auth: Auth;
  let fixture: ReturnType<typeof TestBed.createComponent<AuthForm>>;
  let el: HTMLElement;
  const tokens = { access_token: 'tok', refresh_token: 'r', expires_in: 900 };

  beforeEach(() => {
    localStorage.clear(); // each test starts signed out
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])), provideHttpClientTesting(), provideRouter([{ path: '**', children: [] }])] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(Auth);
    fixture = TestBed.createComponent(AuthForm);
    el = fixture.nativeElement;
    document.body.appendChild(el);
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
    el.remove();
  });

  const submit = () => {
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };
  const fill = (email: string, password: string) => {
    fixture.componentInstance.form.setValue({ email, password });
    fixture.detectChanges();
  };
  const toggle = () => {
    (el.querySelector('.secondary-btn') as HTMLButtonElement).click();
    fixture.detectChanges();
  };

  it('starts in sign-in mode with a Register button', () => {
    expect(el.querySelector('h2')?.textContent).toContain('Sign in');
    expect(el.querySelector('.secondary-btn')?.textContent).toContain('Register');
  });

  it('invalid form shows errors, focuses the email and sends nothing', () => {
    submit();
    expect(el.querySelector('#email-error')?.textContent).toContain('Email is required.');
    expect(el.querySelector('#password-error')?.textContent).toContain('Password is required.');
    expect(document.activeElement).toBe(el.querySelector('#email'));
    http.expectNone(() => true);
  });

  it('sign in posts to /api/auth/login and signs the user in', () => {
    fill('a@b.com', 'secret');
    submit();
    const req = http.expectOne('/api/auth/login');
    expect(req.request.body).toEqual({ email: 'a@b.com', password: 'secret' });
    req.flush(tokens);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('wrong password shows an alert and stays signed out', () => {
    fill('a@b.com', 'secret');
    submit();
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Incorrect email or password.');
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('Register button switches mode and enforces the 5-character password minimum', () => {
    toggle();
    expect(el.querySelector('h2')?.textContent).toContain('Create an account');
    expect(el.querySelector('#password-hint')).not.toBeNull();
    fill('a@b.com', 'abcd');
    submit();
    expect(el.querySelector('#password-error')?.textContent).toContain('at least 5');
    expect(el.querySelector('#password')?.getAttribute('aria-describedby')).toBe('password-hint password-error');
    http.expectNone(() => true);
  });

  it('register posts to /api/auth/register, then signs in automatically', () => {
    toggle();
    fill('new@b.com', 'secret1');
    submit();
    http.expectOne('/api/auth/register').flush({ id: '1', email: 'new@b.com' }, { status: 201, statusText: 'Created' });
    http.expectOne('/api/auth/login').flush(tokens);
    expect(auth.isLoggedIn()).toBe(true);
  });

  it('shows a message when the email is already registered', () => {
    toggle();
    fill('new@b.com', 'secret1');
    submit();
    http.expectOne('/api/auth/register').flush({ error: 'exists' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('already exists');
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('navbar: app name on the left, Sign in switches back to login, Sign out after login', () => {
    const nav = TestBed.createComponent(Navbar);
    nav.detectChanges();
    const navEl: HTMLElement = nav.nativeElement;
    expect(navEl.querySelector('.brand')?.textContent).toContain('Quotes App');
    auth.mode.set('register');
    (navEl.querySelector('a.primary-btn') as HTMLAnchorElement).click();
    expect(auth.mode()).toBe('login');
    fixture.detectChanges(); // the mode effect resets the form, so fill in after it

    fill('a@b.com', 'secret');
    submit();
    http.expectOne('/api/auth/login').flush(tokens);
    nav.detectChanges();
    expect(navEl.querySelector('button')?.textContent).toContain('Sign out');
  });
});
