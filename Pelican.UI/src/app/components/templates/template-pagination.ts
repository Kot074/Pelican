import type Quill from 'quill';

const pageHeight = 297 * 96 / 25.4;
const pageGap = 16;
const pageBackground = '#fff';
const gapBackground = '#e1e6eb';
const pageOffset = '--templates-page-offset';

export function observeTemplatePagination(editor: Quill, dialog: HTMLDialogElement) {
  const root = editor.root;
  let shifted: HTMLElement[] = [];
  let frame = 0;

  const layout = () => {
    frame = 0;
    if (!root.isConnected || !dialog.open || !root.getClientRects().length) return;

    for (const block of shifted) block.style.removeProperty(pageOffset);
    shifted = [];
    if (!editor.container.hasAttribute('data-pdf-content-width')) {
      root.style.removeProperty('--templates-pages-height');
      root.style.removeProperty('--templates-pages-background');
      return;
    }

    const {paddingTop, paddingBottom} = getComputedStyle(root);
    const top = parseFloat(paddingTop);
    const bottom = parseFloat(paddingBottom);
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
      const manual = element.classList.contains('paper-receipt__page-break');
      // Keep a tall block intact, including a table with merged rows.
      if (!manual && blockBottom > end - bottom + 0.5 && blockTop > start + top + 0.5) {
        nextPage();
        const advance = start + top - blockTop;
        element.style.setProperty(pageOffset, `${advance}px`);
        shifted.push(element);
        offset += advance;
        end = Math.max(end, blockBottom + advance + bottom);
      } else {
        end = Math.max(end, blockBottom + bottom);
      }
      if (manual) {
        nextPage();
        const advance = start + top - blockBottom;
        element.style.setProperty(pageOffset, `${advance}px`);
        shifted.push(element);
        offset += advance;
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
