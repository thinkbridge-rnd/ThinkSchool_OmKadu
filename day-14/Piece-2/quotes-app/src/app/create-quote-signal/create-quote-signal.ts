import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, output, signal } from '@angular/core';
import { FormField, form, minLengthError, maxLengthError, required, requiredError, submit, validate } from '@angular/forms/signals';
import { firstValueFrom } from 'rxjs';
import { CreateQuoteRequest, QUOTE_LIMITS } from '../quotes/create-quote-request';
import { QuotesApi } from '../quotes/quotes-api';

// The API trims both values before checking them, so we check the trimmed value too.
// This returns an error for "   " (whitespace only), a too-short value or a too-long value.
// An empty string is left to required(), so the user does not see two errors.
function trimmedLengthError(value: string, label: string, min: number, max: number) {
  const length = value.trim().length;
  if (value !== '' && length === 0) return requiredError({ message: `${label} is required.` });
  if (length > 0 && length < min) {
    return minLengthError(min, { message: `${label} must be at least ${min} characters.` });
  }
  if (length > max) return maxLengthError(max, { message: `${label} must be at most ${max} characters.` });
  return undefined;
}

@Component({
  selector: 'app-create-quote-signal',
  imports: [FormField], // the directive behind [formField]
  templateUrl: './create-quote-signal.html',
  styleUrl: './create-quote-signal.css',
})
export class CreateQuoteSignal {
  private api = inject(QuotesApi);

  readonly limits = QUOTE_LIMITS;

  // Tells the parent (the quotes list) that a quote was created, so it can reload.
  created = output<void>();

  // 1. The model: a plain signal holding the data. It is the single source of truth.
  model = signal<CreateQuoteRequest>({ author: '', text: '' });

  // 2. The form: wraps the model and adds the validation rules from the schema below.
  quoteForm = form(this.model, (path) => {
    required(path.author, { message: 'Author is required.' });
    validate(path.author, ({ value }) =>
      trimmedLengthError(value(), 'Author', QUOTE_LIMITS.authorMin, QUOTE_LIMITS.authorMax),
    );

    required(path.text, { message: 'Quote text is required.' });
    validate(path.text, ({ value }) =>
      trimmedLengthError(value(), 'Quote text', QUOTE_LIMITS.textMin, QUOTE_LIMITS.textMax),
    );
  });

  // Our own state for the two outcomes. "Submitting" comes from the form itself:
  // quoteForm().submitting() is true while the request runs.
  success = signal(false);
  serverError = signal<string | null>(null);

  // Show the first error message only after the user touched the field (or tried to submit).
  authorError = computed(() => {
    const author = this.quoteForm.author();
    return author.touched() ? (author.errors()[0]?.message ?? null) : null;
  });

  textError = computed(() => {
    const text = this.quoteForm.text();
    return text.touched() ? (text.errors()[0]?.message ?? null) : null;
  });

  onSubmit(event: Event) {
    event.preventDefault(); // stop the browser from reloading the page

    // submit() marks every field touched, runs the action only if the form is valid,
    // runs onInvalid otherwise, and ignores a second call while the action is running.
    return submit(this.quoteForm, {
      action: () => this.save(),
      onInvalid: () => this.focusFirstInvalid(),
    });
  }

  private async save() {
    this.success.set(false);
    this.serverError.set(null);

    try {
      const { author, text } = this.model();
      await firstValueFrom(this.api.createQuote({ author: author.trim(), text: text.trim() }));

      // Only on success: clear the values AND the touched/dirty flags.
      this.quoteForm().reset({ author: '', text: '' });
      this.success.set(true);
      this.created.emit();
    } catch (error) {
      // The model is untouched, so the typed values stay in the form.
      this.serverError.set(this.messageFor(error));
    }
    // Returning nothing tells submit() the action succeeded. Server errors are shown
    // by our serverError signal instead of being attached to a field.
  }

  private focusFirstInvalid() {
    const field = this.quoteForm.author().invalid() ? this.quoteForm.author : this.quoteForm.text;
    field().focusBoundControl();
  }

  private messageFor(error: unknown): string {
    const status = error instanceof HttpErrorResponse ? error.status : -1;
    switch (status) {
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
