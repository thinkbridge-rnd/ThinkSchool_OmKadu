import { Injectable, signal } from '@angular/core';

export interface Toast {
  id: number;
  kind: 'success' | 'error';
  message: string;
}

// Success toasts disappear on their own. Error toasts stay until the user closes them.
const SUCCESS_DURATION_MS = 4000;

// One instance for the whole app: any component can inject it and show a toast.
@Injectable({ providedIn: 'root' })
export class ToastService {
  private nextId = 1;
  private list = signal<Toast[]>([]);

  // Read-only for everyone else: toasts are added and removed only through the methods below.
  readonly toasts = this.list.asReadonly();

  success(message: string) {
    const id = this.add('success', message);
    setTimeout(() => this.dismiss(id), SUCCESS_DURATION_MS);
  }

  error(message: string) {
    this.add('error', message);
  }

  dismiss(id: number) {
    this.list.update((toasts) => toasts.filter((toast) => toast.id !== id));
  }

  private add(kind: Toast['kind'], message: string): number {
    const id = this.nextId++;
    // The same message again replaces the old one, so errors do not pile up.
    this.list.update((toasts) => [...toasts.filter((t) => t.message !== message), { id, kind, message }]);
    return id;
  }
}
