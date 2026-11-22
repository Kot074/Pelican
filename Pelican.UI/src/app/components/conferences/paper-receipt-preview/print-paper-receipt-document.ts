import Quill, {type Op} from 'quill';
import {paperReceiptDocumentFormats, setPaperReceiptContents} from '../../common/paper-receipt-document';

export async function printPaperReceiptDocument(dialog: HTMLDialogElement, operations: Op[]): Promise<void> {
  const document = dialog.ownerDocument;
  const viewerHost = document.createElement('div');
  viewerHost.className = 'paper-receipt__document';
  const viewer = new Quill(viewerHost, {
    theme: 'snow',
    formats: paperReceiptDocumentFormats,
    modules: {toolbar: false, table: true},
    readOnly: true,
  });
  setPaperReceiptContents(viewer, operations);
  for (const marker of viewer.root.querySelectorAll('.paper-receipt__page-break')) marker.textContent = '';

  const frame = document.createElement('iframe');
  frame.title = 'Печать уведомления';
  frame.setAttribute('aria-hidden', 'true');
  frame.tabIndex = -1;
  frame.style.cssText = 'position: fixed; width: 0; height: 0; border: 0;';
  dialog.append(frame);
  try {
    const printWindow = frame.contentWindow;
    const printDocument = frame.contentDocument;
    if (!printWindow || !printDocument) throw new Error('Print document is unavailable');

    printDocument.title = 'Прием доклада';
    printDocument.documentElement.lang = 'ru';
    const styles = Array.from(document.head.querySelectorAll<HTMLLinkElement>('link[rel="stylesheet"]'), source => {
      const link = printDocument.createElement('link');
      link.rel = 'stylesheet';
      link.href = source.href;
      const loaded = new Promise<void>((resolve, reject) => {
        link.onload = () => resolve();
        link.onerror = () => reject(new Error('Print stylesheet is unavailable'));
      });
      printDocument.head.append(link);
      return loaded;
    });
    const printStyle = printDocument.createElement('style');
    printStyle.textContent = `
      @page { size: A4; margin: 16mm; }
      html, body { width: auto; height: auto; overflow: visible; margin: 0; }
      .paper-receipt__document.ql-container { border: 0; height: auto; font-size: 12pt; }
      .paper-receipt__document .ql-editor { height: auto; overflow: visible; padding: 0; }
      .paper-receipt__page-break { break-after: page; }
    `;
    printDocument.head.append(printStyle);
    printDocument.body.append(viewerHost);
    const images = Array.from(viewerHost.querySelectorAll('img'), image => image.decode());
    await Promise.all([...styles, ...images]);
    await printDocument.fonts.ready;

    printWindow.addEventListener('afterprint', () => frame.remove(), {once: true});
    printWindow.print();
  } catch (error) {
    frame.remove();
    throw error;
  }
}
