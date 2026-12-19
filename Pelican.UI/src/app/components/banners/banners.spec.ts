import {provideHttpClient} from '@angular/common/http';
import {signal} from '@angular/core';
import {TestBed} from '@angular/core/testing';
import {COMPOSITION_BUFFER_MODE} from '@angular/forms';
import {provideRouter} from '@angular/router';
import {of} from 'rxjs';
import {expect, it, vi} from 'vitest';
import {BannersService} from '../../services/banners.service';
import {LoginService} from '../../services/login.service';
import {Banners} from './banners';

it('shows archiving on left banners and opens the prefilled conference dialog on right banners', async () => {
  const right = {
    id: 'right', side: 74, title: 'Научная конференция', type: 'Конференция', url: '', color: 'blue',
    startDate: '2027-05-01T00:00:00Z', endDate: null,
  };
  const banners = [right, {...right, id: 'left', side: 80}];
  TestBed.configureTestingModule({
    imports: [Banners],
    providers: [
      provideHttpClient(),
      provideRouter([]),
      {provide: COMPOSITION_BUFFER_MODE, useValue: true},
      {provide: BannersService, useValue: {getAll: () => signal(banners), loadBanners: () => of(banners)}},
      {provide: LoginService, useValue: {whoAmI: () => () => ({role: 'Admin'})}},
    ],
  });
  const fixture = TestBed.createComponent(Banners);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector<HTMLDialogElement>('.conference-create')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  const selector = 'button[aria-label="Создать конференцию"]';

  const archive = 'button[aria-label="Архивировать"]';
  expect(host.querySelector('.side-right ' + archive)).toBeNull();
  expect(host.querySelector('.side-left ' + archive)).not.toBeNull();
  expect(host.querySelector('.side-left ' + selector)).toBeNull();
  host.querySelector<HTMLButtonElement>('.side-right ' + selector)!.click();
  fixture.detectChanges();
  await fixture.whenStable();

  expect(dialog.open).toBe(true);
  expect(dialog.querySelector<HTMLInputElement>('input[name="conferenceName"]')!.value).toBe(right.title);
  expect(dialog.querySelector<HTMLInputElement>('input[name="eventDate"]')!.value).toBe('2027-05-01');
  expect(host.querySelector('app-banner-editor')).toBeNull();
});
