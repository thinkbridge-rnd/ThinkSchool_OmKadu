import { Component } from '@angular/core';
import { Navbar } from './navbar/navbar';
import { Quotes } from './quotes/quotes';

@Component({
  selector: 'app-root',
  imports: [Navbar, Quotes],
  template: '<app-navbar /><app-quotes />',
})
export class App { }
