import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {signal} from '@angular/core';
import {TestBed} from '@angular/core/testing';
import {COMPOSITION_BUFFER_MODE} from '@angular/forms';
import {provideRouter, Router} from '@angular/router';
import {of} from 'rxjs';
import {expect, it, vi} from 'vitest';
import {BannersService} from '../../services/banners.service';
import {LoginService} from '../../services/login.service';
import {Banners} from './banners';

it.each([null, 'linked-conference'])('opens the appropriate destination for linked conference %s', async linkedId => {
  const right = {
    id: 'right', side: 74, title: 'Научная конференция', type: 'Конференция', url: '', color: 'blue',
    startDate: '2027-05-01T00:00:00Z', endDate: null,
  };
  const banners = [right, {...right, id: 'left', side: 80}];
  TestBed.configureTestingModule({
    imports: [Banners],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      provideRouter([]),
      {provide: COMPOSITION_BUFFER_MODE, useValue: true},
      {provide: BannersService, useValue: {getAll: () => signal(banners), loadBanners: () => of(banners)}},
      {provide: LoginService, useValue: {whoAmI: () => () => ({role: 'Admin'})}},
    ],
  });
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const http = TestBed.inject(HttpTestingController);
  const fixture = TestBed.createComponent(Banners);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector<HTMLDialogElement>('.conference-create')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  dialog.close = vi.fn(() => { dialog.open = false; });
  const selector = 'button[aria-label="Создать конференцию"]';

  expect(host.querySelector('.banner-card__schedule-button--scheduled')).toBeNull();
  const archive = 'button[aria-label="Архивировать"]';
  expect(host.querySelector('.side-right ' + archive)).toBeNull();
  expect(host.querySelector('.side-left ' + archive)).not.toBeNull();
  expect(host.querySelector('.side-left ' + selector)).toBeNull();
  host.querySelector<HTMLButtonElement>('.side-right ' + selector)!.click();
  http.expectOne({method: 'GET', url: '/conferencesApi/conferences/by-banner/right'}).flush({id: linkedId});
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();

  expect(host.querySelector('app-banner-editor')).toBeNull();
  if (linkedId) {
    expect(dialog.open).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/conferences', linkedId]);
    http.verify();
    return;
  }

  expect(dialog.open).toBe(true);
  expect(dialog.querySelector<HTMLInputElement>('input[name="conferenceName"]')!.value).toBe(right.title);
  expect(dialog.querySelector<HTMLInputElement>('input[name="eventDate"]')!.value).toBe('2027-05-01');
  dialog.querySelector('form')!.dispatchEvent(new Event('submit', {cancelable: true}));
  const create = http.expectOne({method: 'POST', url: '/conferencesApi/conferences'});
  expect(create.request.body).toEqual({name: right.title, eventDate: '2027-05-01', bannerId: right.id});
  create.flush({id: 'created'});
  await fixture.whenStable();
  expect(navigate).toHaveBeenCalledWith(['/conferences', 'created']);
  http.verify();
});

it('saves only checked schedule dates and requires a date for each checked action', async () => {
  const banner = {
    id: 'banner', side: 80, title: 'Афиша', type: 'Конференция', url: '', color: 'blue',
    startDate: '2027-05-01T00:00:00Z', endDate: null,
    schedule: { showOn: '2027-04-20', hideOn: null },
  };
  const savePublication = vi.fn(() => of(banner));
  TestBed.configureTestingModule({
    imports: [Banners],
    providers: [
      provideHttpClient(),
      provideRouter([]),
      { provide: COMPOSITION_BUFFER_MODE, useValue: true },
      { provide: BannersService, useValue: {
        getAll: () => signal([banner]), loadBanners: () => of([banner]), savePublication,
      } },
      { provide: LoginService, useValue: { whoAmI: () => () => null } },
    ],
  });
  const fixture = TestBed.createComponent(Banners);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector<HTMLDialogElement>('.banner-schedule')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  dialog.close = vi.fn(() => { dialog.open = false; });
  host.querySelector<HTMLButtonElement>('.banner-card__schedule-button--scheduled')!.click();
  fixture.detectChanges();
  await fixture.whenStable();

  const showEnabled = dialog.querySelector<HTMLInputElement>('input[name="showEnabled"]')!;
  const hideEnabled = dialog.querySelector<HTMLInputElement>('input[name="hideEnabled"]')!;
  const showOn = dialog.querySelector<HTMLInputElement>('input[name="showOn"]')!;
  const hideOn = dialog.querySelector<HTMLInputElement>('input[name="hideOn"]')!;
  const form = dialog.querySelector('form')!;
  expect(showEnabled.checked).toBe(true);
  expect(hideEnabled.checked).toBe(false);
  expect(showOn.disabled).toBe(false);
  expect(hideOn.disabled).toBe(true);

  showEnabled.click();
  hideEnabled.click();
  fixture.detectChanges();
  await fixture.whenStable();
  expect(showOn.disabled).toBe(true);
  expect(showOn.value).toBe('2027-04-20');
  expect(hideOn.disabled).toBe(false);

  form.dispatchEvent(new Event('submit', { cancelable: true }));
  fixture.detectChanges();
  expect(savePublication).not.toHaveBeenCalled();
  expect(dialog.querySelector('[role="alert"]')).not.toBeNull();

  hideOn.value = '2027-05-20';
  hideOn.dispatchEvent(new Event('input'));
  form.dispatchEvent(new Event('submit', { cancelable: true }));
  await fixture.whenStable();
  expect(savePublication).toHaveBeenCalledExactlyOnceWith(banner.id, {
    schedule: { showOn: null, hideOn: '2027-05-20' },
  });
});
