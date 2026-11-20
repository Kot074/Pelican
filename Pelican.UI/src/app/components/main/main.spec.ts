import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {Component, signal} from '@angular/core';
import {TestBed} from '@angular/core/testing';
import {provideRouter, Router} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import Quill from 'quill';
import {of} from 'rxjs';
import {afterEach, beforeEach, describe, expect, it, vi} from 'vitest';
import {routes} from '../../app.routes';
import {HealthCheckService} from '../../services/health-check.service';
import {LoginService} from '../../services/login.service';
import {Main} from './main';

@Component({template: ''})
class Placeholder {}

describe('Administration navigation', () => {
  const user = signal({role: 'Admin', lastName: 'Иванов', name: 'Иван'});
  const templateUrl = '/conferencesApi/conferences/templates/paper-receipt';

  beforeEach(() => {
    user.update(value => ({...value, role: 'Admin'}));
    const templates = routes[0].children!.find(route => route.path === 'templates')!;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{
          path: '', component: Main, children: [
            {path: 'banners', component: Placeholder},
            {path: 'users', component: Placeholder},
            {path: 'monitoring', component: Placeholder},
            templates,
          ],
        }]),
        {provide: LoginService, useValue: {whoAmI: () => user}},
        {provide: HealthCheckService, useValue: {checkService: () => of(null), isServiceAvailable: () => true}},
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('opens the submenu and closes it with Escape, an outside click or navigation', async () => {
    const harness = await RouterTestingHarness.create('/banners');
    const host = harness.routeNativeElement!;
    const button = host.querySelector<HTMLButtonElement>('.menu__toggle')!;
    const submenu = host.querySelector<HTMLElement>('#administration-navigation')!;
    expect(button.textContent.trim()).toBe('Администрирование');
    expect(submenu.hidden).toBe(true);

    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(submenu.hidden).toBe(false);
    const links = Array.from(submenu.querySelectorAll('a'));
    expect(links.map(link => [link.textContent.trim(), link.getAttribute('href')])).toEqual([
      ['Пользователи', '/users'],
      ['Мониторинг', '/monitoring'],
      ['Шаблоны', '/templates'],
    ]);

    links[0].dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true, cancelable: true}));
    harness.detectChanges();
    expect(submenu.hidden).toBe(true);

    button.click();
    host.querySelector<HTMLElement>('.content')!.click();
    harness.detectChanges();
    expect(submenu.hidden).toBe(true);

    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    links[2].click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(host.querySelector('.content h1')?.textContent).toBe('Шаблоны');
    expect(submenu.hidden).toBe(true);
    expect(host.querySelector('.menu')?.classList.contains('open')).toBe(false);
    expect(button.parentElement?.classList.contains('active')).toBe(true);
  });

  it('hides administration and redirects direct access to templates for a non-admin', async () => {
    user.update(value => ({...value, role: 'User'}));
    const harness = await RouterTestingHarness.create('/templates');
    expect(TestBed.inject(Router).url).toBe('/banners');
    expect(harness.routeNativeElement?.querySelector('.menu__administration')).toBeNull();
  });

  it('opens the paper receipt dialog from the templates page', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const button = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const dialog = page.querySelector('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });

    expect(button.textContent.trim()).toBe('Прием доклада');
    expect(dialog.open).toBe(false);
    button.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: []});
    await harness.fixture.whenStable();
    expect(dialog.open).toBe(true);
    expect(dialog.querySelector('h2')?.textContent).toBe('Прием доклада');
    expect(dialog.querySelector('[aria-label="Текст шаблона"]')?.getAttribute('contenteditable')).toBe('true');
    expect(dialog.querySelector('button[aria-label="Жирный"] svg')).toBeTruthy();
  });

  it('loads, saves and reopens the shared paper receipt template with formatting', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const dialog = page.querySelector('dialog')!;
    const http = TestBed.inject(HttpTestingController);
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    const operations = [{insert: 'Доклад принят', attributes: {bold: true}}, {insert: '\n'}];

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: []});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(dialog.querySelector('.templates__editor')!) as Quill;
    editor.setContents(operations);
    dialog.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body).toEqual({operations});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    expect(dialog.open).toBe(false);

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations});
    await harness.fixture.whenStable();
    expect(editor.root.querySelector('strong')?.textContent).toBe('Доклад принят');
    editor.setText('Несохранённый текст');
    dialog.close();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations});
    await harness.fixture.whenStable();
    expect(editor.root.querySelector('strong')?.textContent).toBe('Доклад принят');
  });
});
