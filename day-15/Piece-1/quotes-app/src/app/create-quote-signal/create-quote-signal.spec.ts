import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { authInterceptor } from '../http/auth-interceptor';
import { errorInterceptor } from '../http/error-interceptor';
import { retryInterceptor } from '../http/retry-interceptor';
import { CreateQuoteSignal } from './create-quote-signal';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void | Promise<void>) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

describe('CreateQuoteSignal (Signal Forms)', () => {
  let http: HttpTestingController;
  let fixture: ReturnType<typeof TestBed.createComponent<CreateQuoteSignal>>;
  let component: CreateQuoteSignal;
  let el: HTMLElement;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CreateQuoteSignal);
    component = fixture.componentInstance;
    el = fixture.nativeElement;
    document.body.appendChild(el); // focus only works on elements inside the document
    fixture.detectChanges();
  });

  afterEach(() => {
    http.verify();
    el.remove();
  });

  const input = () => el.querySelector('#sf-author') as HTMLInputElement;
  const textarea = () => el.querySelector('#sf-text') as HTMLTextAreaElement;

  // Simulates a user typing: set the DOM value, then fire the "input" event.
  function type(control: HTMLInputElement | HTMLTextAreaElement, value: string) {
    control.value = value;
    control.dispatchEvent(new Event('input'));
    fixture.detectChanges();
  }
  function blur(control: HTMLElement) {
    control.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
  }
  async function submit() {
    (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }
  // After flush() the component's async code still has to finish: let pending promises run.
  async function settle(pending: Promise<unknown>) {
    await pending;
    for (let i = 0; i < 10; i++) await Promise.resolve();
    fixture.detectChanges();
  }
  async function fillValid() {
    type(input(), 'Alice');
    type(textarea(), 'Hello world');
  }

  it('starts pristine, untouched and without visible errors', () => {
    const author = component.quoteForm.author();
    expect(author.dirty()).toBe(false);
    expect(author.touched()).toBe(false);
    expect(component.quoteForm().dirty()).toBe(false);
    expect(el.querySelector('.field-error')).toBeNull();
    expect(input().hasAttribute('aria-invalid')).toBe(false);
  });

  it('typing makes the field dirty but not yet touched', () => {
    type(input(), 'Al');
    const author = component.quoteForm.author();
    expect(author.dirty()).toBe(true);
    expect(author.touched()).toBe(false);
    expect(component.model().author).toBe('Al'); // the model signal updated
    expect(component.quoteForm.text().dirty()).toBe(false); // other field unaffected
  });

  it('leaving a field touches it and shows its required error', () => {
    blur(input());
    expect(component.quoteForm.author().touched()).toBe(true);
    expect(el.querySelector('#sf-author-error')?.textContent).toContain('Author is required.');
    expect(el.querySelector('#sf-text-error')).toBeNull(); // text was not touched
    expect(input().getAttribute('aria-invalid')).toBe('true');
    expect(input().getAttribute('aria-describedby')).toBe('sf-author-hint sf-author-error');
  });

  it('applies the backend length rules to the trimmed value', () => {
    type(input(), '   ');
    type(textarea(), ' a ');
    blur(input());
    blur(textarea());
    expect(el.querySelector('#sf-author-error')?.textContent).toContain('required'); // whitespace only
    expect(el.querySelector('#sf-text-error')?.textContent).toContain('at least 5');

    type(input(), 'a'.repeat(101));
    type(textarea(), 'b'.repeat(501));
    expect(el.querySelector('#sf-author-error')?.textContent).toContain('at most 100');
    expect(el.querySelector('#sf-text-error')?.textContent).toContain('at most 500');

    type(input(), 'ab');
    type(textarea(), 'hello');
    expect(component.quoteForm().valid()).toBe(true);
    type(input(), 'a'.repeat(100));
    type(textarea(), 'b'.repeat(500));
    expect(component.quoteForm().valid()).toBe(true);
    expect(el.querySelector('.field-error')).toBeNull();
  });

  it('invalid submit shows errors, focuses the first invalid field and sends nothing', async () => {
    await submit();
    expect(el.querySelector('#sf-author-error')).not.toBeNull();
    expect(el.querySelector('#sf-text-error')).not.toBeNull();
    expect(component.quoteForm.text().touched()).toBe(true); // submit touches everything
    expect(document.activeElement).toBe(input());
    http.expectNone('/api/quotes');

    type(input(), 'Alice'); // now only the text is invalid
    await submit();
    expect(document.activeElement).toBe(textarea());
    http.expectNone('/api/quotes');
  });

  it('valid submit POSTs only { author, text } (trimmed), then resets values and states', async () => {
    let emitted = 0;
    component.created.subscribe(() => emitted++);
    type(input(), '  Alice  ');
    type(textarea(), '  Hello world  ');
    blur(input());

    const pending = submit();
    const req = http.expectOne('/api/quotes');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ author: 'Alice', text: 'Hello world' });
    expect(component.quoteForm().submitting()).toBe(true);
    req.flush({ id: 1, author: 'Alice', text: 'Hello world', createdAt: '', ownerId: 'u1' });
    await settle(pending);

    expect(component.quoteForm().submitting()).toBe(false);
    expect(component.success()).toBe(true);
    expect(emitted).toBe(1);
    expect(component.model()).toEqual({ author: '', text: '' });
    expect(component.quoteForm.author().touched()).toBe(false); // interaction state reset
    expect(component.quoteForm.author().dirty()).toBe(false);
    expect(el.querySelector('.field-error')).toBeNull();
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Quote created');
  });

  it('ignores a second submit while the first request is running', async () => {
    await fillValid();
    const first = submit();
    const second = submit();
    http.expectOne('/api/quotes'); // expectOne fails if a second request was sent
    expect(el.querySelector('button')?.getAttribute('aria-disabled')).toBe('true');
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Saving');
    http.match('/api/quotes'); // nothing left
    void first;
    void second;
  });

  it('failed submit shows an alert, keeps the typed values and allows a retry', async () => {
    await fillValid();
    const pending = submit();
    http.expectOne('/api/quotes').flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(pending);

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('sign in');
    expect(component.model()).toEqual({ author: 'Alice', text: 'Hello world' });
    expect(input().value).toBe('Alice');
    expect(component.success()).toBe(false);
    expect(component.quoteForm().submitting()).toBe(false);

    const retry = submit(); // the form is still usable
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')).toBeNull(); // old error cleared
    http.expectOne('/api/quotes').flush({ id: 2, author: 'Alice', text: 'Hello world', createdAt: '', ownerId: 'u' });
    await settle(retry);
    expect(component.success()).toBe(true);
  });

  it('labels point at their controls and aria-describedby never points at a missing element', async () => {
    expect(el.querySelector('label[for="sf-author"]')).not.toBeNull();
    expect(el.querySelector('label[for="sf-text"]')).not.toBeNull();
    await submit();
    for (const control of [input(), textarea()]) {
      for (const id of control.getAttribute('aria-describedby')!.split(' ')) {
        expect(el.querySelector('#' + id)).not.toBeNull();
      }
    }
    await fillValid();
    expect(input().getAttribute('aria-describedby')).toBe('sf-author-hint');
    expect(input().hasAttribute('aria-invalid')).toBe(false);
  });
});
