import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import Quill from 'quill';
import {afterEach, beforeEach, describe, expect, it, vi} from 'vitest';
import {PaperReceiptPreview} from './paper-receipt-preview';

describe('PaperReceiptPreview recovery', () => {
  const url = '/conferencesApi/conferences/conference/papers/paper/receipt';
  const preview = {
    operations: [{insert: 'Письмо <автору>'}],
    documentOperations: [{insert: 'Подтверждение'}],
    revision: 'A'.repeat(64),
  };
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [PaperReceiptPreview],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    http.verify();
  });

  function setup() {
    const fixture = TestBed.createComponent(PaperReceiptPreview);
    fixture.componentRef.setInput('canSend', true);
    fixture.detectChanges();
    const dialog: HTMLDialogElement = fixture.nativeElement.querySelector('dialog');
    dialog.showModal = () => { dialog.open = true; };
    return {fixture, dialog, loading: fixture.componentInstance.open('conference', 'paper')};
  }

  it('retries the GET once and allows a manual retry after another transient failure', async () => {
    vi.useFakeTimers();
    const {fixture, dialog, loading} = setup();
    http.expectOne({method: 'GET', url}).error(new ProgressEvent('error'));
    await vi.advanceTimersByTimeAsync(750);
    http.expectOne({method: 'GET', url}).flush(null, {status: 503, statusText: 'Unavailable'});
    await loading;
    await vi.advanceTimersByTimeAsync(750);
    http.expectNone(url);
    vi.useRealTimers();
    fixture.detectChanges();
    expect(dialog.querySelector('[role="alert"]')?.textContent).toContain('временно недоступен');

    const retry = Array.from(dialog.querySelectorAll('button'))
      .find(button => button.textContent.trim() === 'Повторить загрузку')!;
    retry.click();
    http.expectOne({method: 'GET', url}).flush(preview);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(dialog.querySelector('[role="alert"]')).toBeNull();
    expect(dialog.querySelector<HTMLButtonElement>('[aria-label="Отправить"]')?.disabled).toBe(false);
  });

  it('renders both tabs as plain text and blocks sending if Quill fails', async () => {
    vi.spyOn(Quill.prototype, 'setContents').mockImplementation(() => { throw new Error('render failure'); });
    const {fixture, dialog, loading} = setup();
    http.expectOne({method: 'GET', url}).flush(preview);
    await loading;
    fixture.detectChanges();

    const panels = Array.from(dialog.querySelectorAll('.paper-receipt__plain'));
    expect(panels.map(panel => panel.textContent?.trim())).toEqual(['Письмо <автору>', 'Подтверждение']);
    expect(dialog.querySelector('автору')).toBeNull();
    expect(dialog.querySelector<HTMLButtonElement>('[aria-label="Отправить"]')?.disabled).toBe(true);
    http.expectNone({method: 'POST', url: url + '/send'});
  });

  it('shows rendered documents and local files on separate tabs before sending', async () => {
    const {fixture, dialog, loading} = setup();
    http.expectOne({method: 'GET', url}).flush({
      ...preview,
      attachments: [
        {name: 'Справка.pdf', operations: [{insert: 'Сформированный документ'}]},
        {name: 'Диаграмма', originalName: 'chart.png', data: 'AAE='},
      ],
    });
    await loading;
    fixture.detectChanges();

    const documentTab = dialog.querySelector<HTMLButtonElement>('#paper-receipt-tab-document')!;
    const generatedTab = dialog.querySelector<HTMLButtonElement>('#paper-receipt-tab-attachment-0')!;
    const fileTab = dialog.querySelector<HTMLButtonElement>('#paper-receipt-tab-attachment-1')!;
    const panel = dialog.querySelector<HTMLElement>('#paper-receipt-panel-document')!;

    generatedTab.click();
    fixture.detectChanges();
    expect(panel.textContent).toContain('Сформированный документ');
    expect(panel.hidden).toBe(false);

    fileTab.click();
    fixture.detectChanges();
    expect(panel.querySelector('a')?.download).toBe('Диаграмма');
    expect(panel.querySelector('img')?.alt).toBe('Диаграмма');

    documentTab.click();
    fixture.detectChanges();
    expect(panel.textContent).toContain('Подтверждение');
    expect(panel.querySelector('a')).toBeNull();
    expect(dialog.querySelector<HTMLButtonElement>('[aria-label="Отправить"]')?.disabled).toBe(false);
  });

  it('explains a missing template without an automatic retry', async () => {
    const {fixture, dialog, loading} = setup();
    http.expectOne({method: 'GET', url}).flush(null, {status: 409, statusText: 'Conflict'});
    await loading;
    fixture.detectChanges();

    expect(dialog.querySelector('[role="alert"]')?.textContent).toContain('шаблон уведомления отсутствует');
    expect(dialog.querySelector<HTMLButtonElement>('[aria-label="Отправить"]')?.disabled).toBe(true);
  });
});
