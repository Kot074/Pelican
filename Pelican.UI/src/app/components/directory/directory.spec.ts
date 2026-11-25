import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {expect, it} from 'vitest';
import {ConfirmService} from '../../services/confirm.service';
import {Directory} from './directory';

it('deletes the selected field only after confirmation', async () => {
  TestBed.configureTestingModule({providers: [provideHttpClient(), provideHttpClientTesting()]});
  const http = TestBed.inject(HttpTestingController);
  const confirmation = TestBed.inject(ConfirmService);
  const fixture = TestBed.createComponent(Directory);
  const endpoint = '/conferencesApi/conferences/template-fields';
  http.expectOne(endpoint).flush([{id: '1', key: '0001', label: 'Организатор', value: 'Редакция'}]);
  fixture.detectChanges();
  expect(fixture.nativeElement.querySelector('.directory__key')?.textContent).toBe('#0001');
  const remove = fixture.nativeElement.querySelector('button[title="Удалить"]') as HTMLButtonElement;

  remove.click();
  expect(confirmation.getConfirmData()()?.message).toContain('«Организатор»');
  http.expectNone({method: 'DELETE', url: endpoint + '/1'});
  confirmation.onCancel();
  await fixture.whenStable();
  http.expectNone({method: 'DELETE', url: endpoint + '/1'});

  remove.click();
  confirmation.onConfirm();
  await Promise.resolve();
  http.expectOne({method: 'DELETE', url: endpoint + '/1'}).flush(null);
  fixture.detectChanges();
  expect(fixture.nativeElement.querySelector('.directory__row')).toBeNull();
  http.verify();
});
