import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CreateQuote } from './create-quote';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

describe('CreateQuote', () => {
  let http: HttpTestingController;
  let fixture: ReturnType<typeof TestBed.createComponent<CreateQuote>>;
  let component: CreateQuote;
  let el: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CreateQuote);
    component = fixture.componentInstance;
    el = fixture.nativeElement;
    document.body.appendChild(el); // focus only works on elements inside the document
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
    el.remove();
  });

  const input = () => el.querySelector('#author') as HTMLInputElement;
  const textarea = () => el.querySelector('#text') as HTMLTextAreaElement;
  const submit = () => {
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };
  const fill = (author: string, text: string) => {
    component.form.setValue({ author, text });
    fixture.detectChanges();
  };

  it('empty submit shows required errors, focuses the first invalid field, sends nothing', () => {
    submit();
    expect(el.querySelector('#author-error')?.textContent).toContain('Author is required.');
    expect(el.querySelector('#text-error')?.textContent).toContain('Quote text is required.');
    expect(document.activeElement).toBe(input());
    expect(input().getAttribute('aria-invalid')).toBe('true');
    expect(input().getAttribute('aria-describedby')).toBe('author-hint author-error');
    http.expectNone('/api/quotes');
  });

  it('focuses the textarea when only the text is invalid', () => {
    fill('Alice', '');
    submit();
    expect(document.activeElement).toBe(textarea());
  });

  it('rejects whitespace-only and too-short values (checked after trimming)', () => {
    fill('     ', '  a  ');
    submit();
    expect(el.querySelector('#author-error')?.textContent).toContain('required');
    expect(el.querySelector('#text-error')?.textContent).toContain('at least 5');
    http.expectNone('/api/quotes');
  });

  it('rejects values over the backend limits (100 / 500)', () => {
    fill('a'.repeat(101), 'b'.repeat(501));
    submit();
    expect(el.querySelector('#author-error')?.textContent).toContain('at most 100');
    expect(el.querySelector('#text-error')?.textContent).toContain('at most 500');
    http.expectNone('/api/quotes');
  });

  it('accepts exactly the limits', () => {
    fill('ab', 'hello');
    expect(component.form.valid).toBe(true);
    fill('a'.repeat(100), 'b'.repeat(500));
    expect(component.form.valid).toBe(true);
  });

  it('valid submit POSTs only { author, text } (trimmed), resets the form and emits created', () => {
    let emitted = 0;
    component.created.subscribe(() => emitted++);
    fill('  Alice  ', '  Hello world  ');
    submit();
    const req = http.expectOne('/api/quotes');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ author: 'Alice', text: 'Hello world' });
    expect(component.submitting()).toBe(true);
    req.flush({ id: 1, author: 'Alice', text: 'Hello world', createdAt: '', ownerId: 'u1' });
    fixture.detectChanges();
    expect(component.submitting()).toBe(false);
    expect(component.success()).toBe(true);
    expect(emitted).toBe(1);
    expect(component.form.getRawValue()).toEqual({ author: '', text: '' });
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Quote created');
    expect(el.querySelector('#author-error')).toBeNull(); // no errors after reset
  });

  it('ignores a second submit while the first request is in flight', () => {
    fill('Alice', 'Hello world');
    submit();
    submit();
    http.expectOne('/api/quotes'); // expectOne fails if there were two
    expect(el.querySelector('button')?.getAttribute('aria-disabled')).toBe('true');
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Saving');
  });

  it('server error is announced and the typed values are kept', () => {
    fill('Alice', 'Hello world');
    submit();
    http.expectOne('/api/quotes').flush(null, { status: 401, statusText: 'Unauthorized' });
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('sign in');
    expect(component.form.getRawValue()).toEqual({ author: 'Alice', text: 'Hello world' });
    expect(component.submitting()).toBe(false);
    expect(component.success()).toBe(false);
  });

  it('labels point at their controls and aria-describedby never points at a missing element', () => {
    expect(el.querySelector('label[for="author"]')).not.toBeNull();
    expect(el.querySelector('label[for="text"]')).not.toBeNull();
    submit();
    for (const control of [input(), textarea()]) {
      for (const id of control.getAttribute('aria-describedby')!.split(' ')) {
        expect(el.querySelector('#' + id)).not.toBeNull();
      }
    }
    fill('Alice', 'Hello world'); // valid again: error gone, hint still referenced
    expect(input().getAttribute('aria-describedby')).toBe('author-hint');
    expect(input().hasAttribute('aria-invalid')).toBe(false);
  });

  it('shows a specific message for each server error status', () => {
    const cases: [number, string][] = [
      [0, 'Could not reach the server'],
      [400, 'rejected this quote'],
      [403, 'not allowed'],
      [500, 'Something went wrong'],
    ];
    for (const [status, expected] of cases) {
      fill('Alice', 'Hello world');
      submit();
      const req = http.expectOne('/api/quotes');
      if (status === 0) req.error(new ProgressEvent('error'));
      else req.flush(null, { status, statusText: 'x' });
      fixture.detectChanges();
      expect(el.querySelector('[role="alert"]')?.textContent).toContain(expected);
      expect(component.form.getRawValue()).toEqual({ author: 'Alice', text: 'Hello world' });
    }
  });

  it('can retry after a failure: the old error disappears and the second request succeeds', () => {
    fill('Alice', 'Hello world');
    submit();
    http.expectOne('/api/quotes').flush(null, { status: 500, statusText: 'x' });
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')).not.toBeNull();

    submit(); // same values, second try
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')).toBeNull(); // cleared while saving
    http.expectOne('/api/quotes').flush({ id: 2, author: 'Alice', text: 'Hello world', createdAt: '', ownerId: 'u' });
    expect(component.success()).toBe(true);
    expect(component.form.getRawValue()).toEqual({ author: '', text: '' });
  });

  it('clears the success message when the next submit starts', () => {
    fill('Alice', 'Hello world');
    submit();
    http.expectOne('/api/quotes').flush({ id: 1, author: 'Alice', text: 'Hello world', createdAt: '', ownerId: 'u' });
    expect(component.success()).toBe(true);
    submit(); // form is empty again, so this is an invalid submit
    expect(component.success()).toBe(false);
    http.expectNone('/api/quotes');
  });

  it('uses native controls and a submit button, so Tab/Enter/Space work without custom key handling', () => {
    expect(input().tagName).toBe('INPUT');
    expect(textarea().tagName).toBe('TEXTAREA');
    const button = el.querySelector('button') as HTMLButtonElement;
    expect(button.type).toBe('submit');
    expect(button.getAttribute('tabindex')).toBeNull(); // natural tab order
    expect(el.querySelectorAll('[tabindex]').length).toBe(0);
  });
});
