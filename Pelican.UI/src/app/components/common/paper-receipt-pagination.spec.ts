import Quill from 'quill';
import {expect, it, vi} from 'vitest';
import './paper-receipt-document';
import {observePaperReceiptPagination} from './paper-receipt-pagination';

it('fits a manual break in the gap after a full A4 sheet', async () => {
  const dialog = document.createElement('dialog');
  const host = document.createElement('div');
  dialog.append(host);
  document.body.append(dialog);
  dialog.open = true;
  host.dataset['pdfContentWidth'] = '178';
  const editor = new Quill(host, {formats: ['pageBreak']});
  editor.setContents([{insert: 'Первая страница\n'}, {insert: {pageBreak: true}}, {insert: 'Вторая страница\n'}]);
  const root = editor.root;
  root.style.padding = '60px 0';
  root.style.setProperty('--templates-page-gap', '16px');
  const [first, marker, second] = Array.from(root.children) as HTMLElement[];
  const pageEnd = 297 * 96 / 25.4;
  const markerTop = pageEnd - 60;
  vi.spyOn(root, 'getClientRects').mockReturnValue({length: 1} as DOMRectList);
  vi.spyOn(root, 'getBoundingClientRect').mockReturnValue(new DOMRect());
  vi.spyOn(first, 'getBoundingClientRect').mockReturnValue(new DOMRect(0, 60, 600, markerTop - 60));
  vi.spyOn(marker, 'getBoundingClientRect').mockReturnValue(new DOMRect(0, markerTop, 600, 16));
  vi.spyOn(second, 'getBoundingClientRect').mockReturnValue(new DOMRect(0, markerTop + 16, 600, 18));
  const original = editor.getContents();
  const pagination = observePaperReceiptPagination(editor, dialog);
  try {
    pagination.schedule();
    await new Promise<void>(resolve => requestAnimationFrame(() => resolve()));
    expect(marker.style.getPropertyValue('--templates-page-offset')).toBe('60px');
    expect(marker.style.getPropertyValue('--templates-break-padding')).toBe('60px');
    expect(root.style.getPropertyValue('--templates-pages-height')).toBe(`${Math.ceil(2 * pageEnd + 16)}px`);
    expect(editor.getContents()).toEqual(original);
  } finally {
    pagination.dispose();
    dialog.remove();
  }
});
