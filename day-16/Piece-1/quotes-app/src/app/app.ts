import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { Navbar } from './navbar/navbar';
import { ToastContainer } from './toast/toast-container';

// The navbar and the toasts are always there. <router-outlet /> is where the current route's component appears.
@Component({
  selector: 'app-root',
  imports: [Navbar, RouterOutlet, ToastContainer],
  template: '<app-navbar /><router-outlet /><app-toast-container />',
})
export class App {}
