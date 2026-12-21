import { Component } from '@angular/core';
import { Quotes } from './quotes/quotes';

@Component({
  selector: 'app-root',
  imports: [Quotes],
  template: '<app-quotes />',
})
export class App {}
