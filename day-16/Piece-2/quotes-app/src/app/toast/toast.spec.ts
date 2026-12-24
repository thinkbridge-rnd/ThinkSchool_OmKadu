import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { ToastContainer } from './toast-container';
import { ToastService } from './toast-service';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

describe('Toasts', () => {
  let service: ToastService;

  beforeEach(() => {
    vi.useFakeTimers();
    service = TestBed.inject(ToastService);
  });
  afterEach(() => vi.useRealTimers());

  it('removes a success toast after 4 seconds', () => {
    service.success('Saved');
    vi.advanceTimersByTime(3999);
    expect(service.toasts().length).toBe(1);
    vi.advanceTimersByTime(1);
    expect(service.toasts().length).toBe(0);
  });

  it('keeps an error toast until it is dismissed', () => {
    service.error('Failed');
    vi.advanceTimersByTime(60_000);
    expect(service.toasts().length).toBe(1);
    service.dismiss(service.toasts()[0].id);
    expect(service.toasts().length).toBe(0);
  });

  it('does not stack the same message twice', () => {
    service.error('Failed');
    service.error('Failed');
    expect(service.toasts().length).toBe(1);
  });

  it('shows each kind in its own live region, with a working close button', () => {
    const fixture = TestBed.createComponent(ToastContainer);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;
    expect(el.querySelector('[role="status"]')).not.toBeNull(); // present before any toast
    expect(el.querySelector('[role="alert"]')).not.toBeNull();

    service.success('Saved');
    service.error('Failed');
    fixture.detectChanges();
    expect(el.querySelector('[role="status"]')?.textContent).toContain('Saved');
    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Failed');

    (el.querySelector('[role="alert"] button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(el.querySelector('[role="alert"]')?.textContent).not.toContain('Failed');
  });
});
