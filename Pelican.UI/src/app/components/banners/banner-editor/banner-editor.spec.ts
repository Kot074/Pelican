import { TestBed } from '@angular/core/testing';
import { COMPOSITION_BUFFER_MODE } from '@angular/forms';
import { of } from 'rxjs';
import { expect, it, vi } from 'vitest';
import { BannersService } from '../../../services/banners.service';
import { ConfirmService } from '../../../services/confirm.service';
import { EventsService } from '../../../services/events.service';
import { ToastService } from '../../../services/toast.service';
import { BannerEditor } from './banner-editor';

it.each([false, true])('creates a banner with the selected visibility (%s)', async isVisible => {
  const create = vi.fn<BannersService['create']>(dto => of({ id: 'banner', ...dto }));
  TestBed.configureTestingModule({
    imports: [BannerEditor],
    providers: [
      { provide: COMPOSITION_BUFFER_MODE, useValue: true },
      { provide: BannersService, useValue: { create } },
      { provide: ToastService, useValue: { success: vi.fn() } },
      { provide: ConfirmService, useValue: {} },
      { provide: EventsService, useValue: {} },
    ],
  });
  const fixture = TestBed.createComponent(BannerEditor);
  fixture.componentRef.setInput('bannerId', null);
  fixture.detectChanges();
  await fixture.whenStable();

  const host: HTMLElement = fixture.nativeElement;
  const toggle = host.querySelector<HTMLButtonElement>('[role="switch"]')!;
  expect(toggle.getAttribute('aria-checked')).toBe('false');
  if (isVisible) {
    toggle.click();
  }
  host.querySelector<HTMLButtonElement>('.btn-save-header')!.click();

  expect(create).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ isVisible }));
});

it.each([false, true])('applies draft visibility only when the editor saves (%s)', async shouldSave => {
  const banner = {
    id: 'banner', side: 74, title: 'Афиша', type: 'Конференция', url: '', color: 'blue',
    startDate: '2027-05-01T00:00:00Z', endDate: null, isVisible: true,
  };
  const save = vi.fn<BannersService['save']>(() => of(banner));
  const savePublication = vi.fn();
  TestBed.configureTestingModule({
    imports: [BannerEditor],
    providers: [
      { provide: COMPOSITION_BUFFER_MODE, useValue: true },
      { provide: BannersService, useValue: { getOne: () => banner, save, savePublication } },
      { provide: ToastService, useValue: { success: vi.fn() } },
      { provide: ConfirmService, useValue: {} },
      { provide: EventsService, useValue: {} },
    ],
  });
  const fixture = TestBed.createComponent(BannerEditor);
  fixture.componentRef.setInput('bannerId', banner.id);
  fixture.detectChanges();
  await fixture.whenStable();

  const host: HTMLElement = fixture.nativeElement;
  const toggle = host.querySelector<HTMLButtonElement>('[role="switch"]')!;
  expect(toggle.getAttribute('aria-checked')).toBe('true');
  toggle.click();
  fixture.detectChanges();
  expect(toggle.getAttribute('aria-checked')).toBe('false');
  expect(save).not.toHaveBeenCalled();
  expect(savePublication).not.toHaveBeenCalled();

  const action = shouldSave ? '.btn-save-header' : '.btn-close';
  host.querySelector<HTMLButtonElement>(action)!.click();

  if (shouldSave) {
    expect(save).toHaveBeenCalledExactlyOnceWith(banner.id, expect.objectContaining({ isVisible: false }));
    expect(save.mock.calls[0]?.[1]).not.toHaveProperty('schedule');
  } else {
    expect(save).not.toHaveBeenCalled();
  }
  expect(savePublication).not.toHaveBeenCalled();
});
