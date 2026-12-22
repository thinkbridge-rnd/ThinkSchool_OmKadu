import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, inject, output, signal, viewChild } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidatorFn } from '@angular/forms';
import { QUOTE_LIMITS } from '../quotes/create-quote-request';
import { QuotesApi } from '../quotes/quotes-api';

// The API trims both values before checking them, so we check the trimmed value too.
// "   " counts as empty (required), and the length rules apply to the trimmed text.
function trimmedLength(min: number, max: number): ValidatorFn {
  return (control: AbstractControl) => {
    const length = String(control.value ?? '').trim().length;
    if (length === 0) return { required: true };
    if (length < min) return { minlength: true };
    if (length > max) return { maxlength: true };
    return null;
  };
}

@Component({
  selector: 'app-create-quote',
  imports: [ReactiveFormsModule],
  templateUrl: './create-quote.html',
  styleUrl: './create-quote.css',
})
export class CreateQuote {
  private api = inject(QuotesApi);

  readonly limits = QUOTE_LIMITS;

  // Tells the parent (the quotes list) that a quote was created, so it can reload.
  created = output<void>();

  // Typed form: control values are string, never null (nonNullable).
  form = new FormGroup({
    author: new FormControl('', {
      nonNullable: true,
      validators: [trimmedLength(QUOTE_LIMITS.authorMin, QUOTE_LIMITS.authorMax)],
    }),
    text: new FormControl('', {
      nonNullable: true,
      validators: [trimmedLength(QUOTE_LIMITS.textMin, QUOTE_LIMITS.textMax)],
    }),
  });

  submitting = signal(false);
  success = signal(false);
  serverError = signal<string | null>(null);

  // Used to move focus to the first invalid field.
  private authorInput = viewChild.required<ElementRef<HTMLInputElement>>('authorInput');
  private textInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('textInput');

  authorError(): string | null {
    return this.errorFor(this.form.controls.author, 'Author', QUOTE_LIMITS.authorMin, QUOTE_LIMITS.authorMax);
  }

  textError(): string | null {
    return this.errorFor(this.form.controls.text, 'Quote text', QUOTE_LIMITS.textMin, QUOTE_LIMITS.textMax);
  }

  // An error message is shown only after the user touched the field (or tried to submit).
  private errorFor(control: FormControl<string>, label: string, min: number, max: number): string | null {
    if (!control.touched || !control.errors) return null;
    if (control.errors['required']) return `${label} is required.`;
    if (control.errors['minlength']) return `${label} must be at least ${min} characters.`;
    return `${label} must be at most ${max} characters.`;
  }

  submit() {
    // Ignore a second submit while the first request is still running.
    if (this.submitting()) return;

    this.success.set(false);
    this.serverError.set(null);

    if (this.form.invalid) {
      this.form.markAllAsTouched(); // makes every error message appear
      const firstInvalid = this.form.controls.author.invalid ? this.authorInput() : this.textInput();
      firstInvalid.nativeElement.focus();
      return; // no HTTP request for an invalid form
    }

    const { author, text } = this.form.getRawValue();
    this.submitting.set(true);

    this.api.createQuote({ author: author.trim(), text: text.trim() }).subscribe({
      next: () => {
        this.form.reset(); // only on success
        this.submitting.set(false);
        this.success.set(true);
        this.created.emit();
      },
      error: (error: HttpErrorResponse) => {
        // The typed values stay in the form so the user can try again.
        this.submitting.set(false);
        this.serverError.set(this.messageFor(error));
      },
    });
  }

  private messageFor(error: HttpErrorResponse): string {
    switch (error.status) {
      case 0:
        return 'Could not reach the server. Please check that the API is running.';
      case 400:
        return 'The server rejected this quote. Please check the author and text.';
      case 401:
        return 'You need to sign in before creating a quote.';
      case 403:
        return 'Your account is not allowed to create quotes.';
      default:
        return 'Something went wrong on the server. Please try again.';
    }
  }
}
