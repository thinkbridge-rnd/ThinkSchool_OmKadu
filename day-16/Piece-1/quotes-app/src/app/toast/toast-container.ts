import { Component, computed, inject } from '@angular/core';
import { ToastService } from './toast-service';

// Draws the toasts. It is placed once, in the root component.
@Component({
  selector: 'app-toast-container',
  templateUrl: './toast-container.html',
  styleUrl: './toast-container.css',
})
export class ToastContainer {
  private toastService = inject(ToastService);

  successes = computed(() => this.toastService.toasts().filter((t) => t.kind === 'success'));
  errors = computed(() => this.toastService.toasts().filter((t) => t.kind === 'error'));

  dismiss(id: number) {
    this.toastService.dismiss(id);
  }
}
