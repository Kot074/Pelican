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
