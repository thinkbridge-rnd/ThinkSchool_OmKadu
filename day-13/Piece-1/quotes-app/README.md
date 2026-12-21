# QuotesApp

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 21.2.34.

# Flow
1. main.ts bootstraps App with appConfig. That config adds provideHttpClient() and nothing zone-related.
2. App renders <app-quotes />.
3. The Quotes constructor registers the effect() and calls load().
4. load() sets status to loading and calls the service. The service returns an Observable, which is lazy and does nothing until .subscribe().
5. On success, quotes.set(data) and status.set('success'). The error callback sets status to 'error'.
6. Typing in the search box calls search.set(...). filteredQuotes (computed) recalculates, and the template and the effect both react.
7. @switch picks the loading, error or success view. @for ... track quote.id renders the cards, and @empty covers both an empty list and a search with no match.

## Development server

To start a local development server, run:

```bash
ng serve
```

Once the server is running, open your browser and navigate to `http://localhost:4200/`. The application will automatically reload whenever you modify any of the source files.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Vitest](https://vitest.dev/) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

For end-to-end (e2e) testing, run:

```bash
ng e2e
```

Angular CLI does not come with an end-to-end testing framework by default. You can choose one that suits your needs.

## Additional Resources

For more information on using the Angular CLI, including detailed command references, visit the [Angular CLI Overview and Command Reference](https://angular.dev/tools/cli) page.
