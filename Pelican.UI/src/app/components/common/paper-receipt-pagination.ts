import type Quill from 'quill';

const pageHeight = 297 * 96 / 25.4;
const pageBackground = '#fff';
const gapBackground = '#e1e6eb';
const pageOffset = '--templates-page-offset';
const breakPadding = '--templates-break-padding';

export function observePaperReceiptPagination(editor: Quill, dialog: HTMLDialogElement) {
  const root = editor.root;
  let shifted: HTMLElement[] = [];
  let frame = 0;

  const layout = () => {
    frame = 0;
    if (!root.isConnected || !dialog.open || !root.getClientRects().length) return;

    for (const block of shifted) {
      block.style.removeProperty(pageOffset);
      block.style.removeProperty(breakPadding);
    }
    shifted = [];
    if (!editor.container.hasAttribute('data-pdf-content-width')) {
      root.style.removeProperty('--templates-pages-height');
      root.style.removeProperty('--templates-pages-background');
      return;
    }

    const style = getComputedStyle(root);
    const top = parseFloat(style.paddingTop);
    const bottom = parseFloat(style.paddingBottom);
    const pageGap = parseFloat(style.getPropertyValue('--templates-page-gap'));
    const origin = root.getBoundingClientRect().top;
    const blocks = Array.from(root.children).flatMap(element =>
      element.matches('ol, ul') ? Array.from(element.children) : [element],
    ).filter((element): element is HTMLElement => element instanceof HTMLElement)
      .map(element => ({element, bounds: element.getBoundingClientRect()}));
    const stops: string[] = [];
    let start = 0;
    let end = pageHeight;
    let offset = 0;

    const nextPage = () => {
      stops.push(`${pageBackground} ${start}px ${end}px`,
        `${gapBackground} ${end}px ${end + pageGap}px`);
      start = end + pageGap;
      end = start + pageHeight;
    };

    for (const {element, bounds} of blocks) {
      const blockTop = bounds.top - origin + offset;
      const blockBottom = blockTop + bounds.height;
      if (element.classList.contains('paper-receipt__page-break')) {
        end = Math.max(end, blockTop + bottom);
        const advance = end - blockTop;
        element.style.setProperty(pageOffset, `${advance}px`);
        element.style.setProperty(breakPadding, `${top}px`);
        shifted.push(element);
        offset += advance + top;
        nextPage();
        continue;
      }
      // Keep a tall block intact, including a table with merged rows.
      if (blockBottom > end - bottom + 0.5 && blockTop > start + top + 0.5) {
        nextPage();
        const advance = start + top - blockTop;
        element.style.setProperty(pageOffset, `${advance}px`);
        shifted.push(element);
        offset += advance;
        end = Math.max(end, blockBottom + advance + bottom);
      } else {
        end = Math.max(end, blockBottom + bottom);
      }
    }

    stops.push(`${pageBackground} ${start}px ${end}px`);
    root.style.setProperty('--templates-pages-height', `${Math.ceil(end)}px`);
    root.style.setProperty('--templates-pages-background', stops.length === 1
      ? pageBackground : `linear-gradient(to bottom, ${stops.join(', ')})`);
  };

  const schedule = () => {
    if (!frame) frame = requestAnimationFrame(layout);
  };
  const observer = typeof ResizeObserver === 'undefined' ? undefined : new ResizeObserver(schedule);
  observer?.observe(root);
  document.fonts?.addEventListener('loadingdone', schedule);
  root.addEventListener('load', schedule, true);
  const onEditorChange = (event: string) => {
    if (event === 'text-change') schedule();
  };
  editor.on('editor-change', onEditorChange);
  const dispose = () => {
    cancelAnimationFrame(frame);
    observer?.disconnect();
    document.fonts?.removeEventListener('loadingdone', schedule);
    root.removeEventListener('load', schedule, true);
    editor.off('editor-change', onEditorChange);
  };
  return {schedule, dispose};
}
