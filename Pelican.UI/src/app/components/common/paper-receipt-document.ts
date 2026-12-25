import Quill, {Delta, Parchment, type Op, type Range} from 'quill';
import Block, {BlockEmbed} from 'quill/blots/block.js';
import Break from 'quill/blots/break.js';
import Embed from 'quill/blots/embed.js';
import {ColorAttributor} from 'quill/formats/color.js';
import Image from 'quill/formats/image.js';
import {TableCell, TableContainer} from 'quill/formats/table.js';

export interface PaperReceiptField {
  key: string;
  label: string;
  group: 'paper' | 'author' | 'payment' | 'shared';
  valueType?: 'text' | 'date' | 'month' | 'time' | 'number' | 'checkbox' | 'choice';
  options?: readonly string[] | null;
}

export interface EmailTemplateAttachment {
  name: string;
  operations?: Op[];
  data?: string;
}

export interface PaperReceiptDocument {
  operations: Op[];
  documentOperations?: Op[];
  attachments?: EmailTemplateAttachment[];
  legacyDocumentRemoved?: boolean;
  attachmentNames?: string[];
  fields?: PaperReceiptField[];
  revision?: string;
}

export class PaperField extends Embed {
  static override blotName = 'paperField';
  static override tagName = 'span';
  static override className = 'paper-receipt__field';

  static override create(key: string): HTMLElement {
    const node = super.create(key) as HTMLElement;
    node.dataset['paperField'] = key;
    node.textContent = `{{${/^\d{4}$/.test(key) ? '#' + key : key}}}`;
    return node;
  }

  static override value(node: HTMLElement): string {
    return node.dataset['paperField'] ?? '';
  }
}

Quill.register(PaperField);

export const templateVisibilityFormat = 'templateVisibility';

export interface TemplateCheck {
  field: string;
  operator: string;
  value: string;
}

export function readTemplateChecks(value: unknown): TemplateCheck[] | null {
  if (typeof value !== 'string') return null;
  try {
    const parsed: unknown = JSON.parse(value);
    const checks = Array.isArray(parsed) ? parsed : [parsed];
    return checks.length > 0 && checks.length <= 12 && checks.every(check =>
      check && typeof check.field === 'string' && typeof check.operator === 'string'
      && ['equals', 'notEquals', 'contains', 'greater', 'less', 'empty', 'filled'].includes(check.operator)
      && typeof check.value === 'string') ? checks as TemplateCheck[] : null;
  } catch {
    return null;
  }
}

class TemplateVisibilityAttributor extends Parchment.Attributor {
  override canAdd(node: HTMLElement, value: unknown): boolean {
    return readTemplateChecks(value) !== null && super.canAdd(node, value);
  }
}

Quill.register(new TemplateVisibilityAttributor(templateVisibilityFormat, 'data-template-visibility', {
  scope: Parchment.Scope.INLINE,
}));

const paragraphAlignments = ['left', 'center', 'right', 'justify'];
const paragraphLists = ['ordered', 'bullet'];
const firstLineIndentValues = ['1'];
// These attributes belong to the break embed. Registered inline attributes
// would be consumed by an enclosing bold, link, or typography wrapper.
const paragraphAttributes = [
  new Parchment.Attributor('paragraphAlign', 'data-paragraph-align', {whitelist: paragraphAlignments}),
  new Parchment.Attributor('paragraphList', 'data-paragraph-list', {whitelist: paragraphLists}),
  new Parchment.Attributor('paragraphFirstLineIndent', 'data-paragraph-first-line-indent', {whitelist: firstLineIndentValues}),
];

export class PaperReceiptLineBreak extends Embed {
  static override blotName = 'lineBreak';
  static override tagName = 'span';
  static override className = 'paper-receipt__line-break';
  declare domNode: HTMLElement;

  static override create(): HTMLElement {
    const node = super.create() as HTMLElement;
    node.appendChild(node.ownerDocument.createElement('br'));
    return node;
  }

  static override value(): true {
    return true;
  }

  static override formats(node: HTMLElement): Record<string, string> {
    return Object.fromEntries(paragraphAttributes.flatMap(attribute => {
      const value = attribute.value(node);
      return value ? [[attribute.attrName, value]] : [];
    }));
  }

  override formatAt(index: number, length: number, name: string, value: unknown): void {
    const attribute = paragraphAttributes.find(candidate => candidate.attrName === name);
    if (!attribute) {
      super.formatAt(index, length, name, value);
    } else if (value) {
      attribute.add(this.domNode, value);
    } else {
      attribute.remove(this.domNode);
    }
  }

  override position(index: number): [Node, number] {
    const next = this.domNode.closest('.paper-receipt__paragraph')?.nextElementSibling;
    if (index > 0 && next) return [next, 0];

    // The right guard keeps the caret on the new line even at the end of the cell.
    return index === 0 ? [this.leftGuard, 0] : [this.rightGuard, this.rightGuard.length];
  }

  html(): string {
    const node = this.domNode.cloneNode(false) as HTMLElement;
    node.appendChild(node.ownerDocument.createElement('br'));
    return node.outerHTML;
  }
}

Quill.register(PaperReceiptLineBreak);

export class PaperReceiptPageBreak extends BlockEmbed {
  static override blotName = 'pageBreak';
  static override tagName = 'div';
  static override className = 'paper-receipt__page-break';

  static override create(): HTMLElement {
    const node = super.create() as HTMLElement;
    node.contentEditable = 'false';
    node.textContent = 'Разрыв страницы';
    return node;
  }

  static override value(): true {
    return true;
  }

  override format(): void {
    // The marker has no formatting in the saved template.
  }
}

Quill.register(PaperReceiptPageBreak);

export class PaperReceiptImage extends Image {
  override format(name: string, value: string): void {
    super.format(name, value);
    if (name !== 'width' && name !== 'height') return;

    const width = Number(this.domNode.getAttribute('width'));
    const height = Number(this.domNode.getAttribute('height'));
    // Keep the chosen ratio when the editor or preview constrains the width.
    const sized = width > 0 && height > 0 && Number.isFinite(width) && Number.isFinite(height);
    this.domNode.style.aspectRatio = sized ? `${width} / ${height}` : '';
    this.domNode.style.height = sized ? 'auto' : '';
  }
}

Quill.register(PaperReceiptImage, true);

export const paperReceiptFonts = [
  {value: 'arial', label: 'Arial'},
  {value: 'georgia', label: 'Georgia'},
  {value: 'times', label: 'Times New Roman'},
  {value: 'verdana', label: 'Verdana'},
  {value: 'courier', label: 'Courier New'},
] as const;

Quill.register(new Parchment.ClassAttributor('font', 'ql-font', {
  scope: Parchment.Scope.INLINE,
  whitelist: paperReceiptFonts.map(font => font.value),
}), true);

export const paperReceiptFontSizes = [8, 9, 10, 11, 12, 14, 16, 18, 20, 22, 24, 26, 28, 36, 48, 72].map(size => `${size}pt`);
export const paperReceiptDefaultFontSize = '12pt';

export const paperReceiptListNumber = /^[1-9]\d{0,8}$/;

class PaperReceiptListNumber extends Parchment.Attributor {
  override canAdd(node: HTMLElement, value: unknown): boolean {
    return node.matches('li[data-list="ordered"]') && typeof value === 'string'
      && paperReceiptListNumber.test(value) && super.canAdd(node, value);
  }

  override add(node: HTMLElement, value: string): boolean {
    if (!super.add(node, value)) return false;
    node.style.setProperty('--paper-receipt-list-number', value);
    return true;
  }

  override remove(node: HTMLElement): void {
    super.remove(node);
    node.style.removeProperty('--paper-receipt-list-number');
  }
}

Quill.register(new PaperReceiptListNumber('listNumber', 'data-list-number', {scope: Parchment.Scope.BLOCK}));

Quill.register(new Parchment.Attributor('listLevel', 'data-list-level', {
  scope: Parchment.Scope.BLOCK,
  whitelist: ['2'],
}));

const paperReceiptMarkerFormats = {
  listMarkerBold: ['data-list-marker-bold', ['1']],
  listMarkerItalic: ['data-list-marker-italic', ['1']],
  listMarkerFont: ['data-list-marker-font', paperReceiptFonts.map(font => font.value)],
  listMarkerSize: ['data-list-marker-size', paperReceiptFontSizes],
} as const;
export const paperReceiptMarkerFormatNames = Object.keys(paperReceiptMarkerFormats);

for (const [name, [attribute, values]] of Object.entries(paperReceiptMarkerFormats)) {
  Quill.register(new Parchment.Attributor(name, attribute, {
    scope: Parchment.Scope.BLOCK, whitelist: [...values],
  }));
}

export function updatePaperReceiptListMarkers(root: HTMLElement, interactive = false): void {
  let parent = 0;
  let child = 0;
  for (const line of root.querySelectorAll<HTMLElement>(':scope > :not(ol), :scope > ol > li')) {
    const marker = line.querySelector<HTMLElement>(':scope > .ql-ui');
    if (line.dataset['list'] !== 'ordered') {
      parent = child = 0;
      marker?.removeAttribute('data-list-marker');
      if (marker?.style.fontSize) marker.style.removeProperty('font-size');
      if (interactive && marker?.hasAttribute('tabindex')) {
        marker.removeAttribute('tabindex');
        marker.removeAttribute('role');
        marker.removeAttribute('aria-label');
        marker.removeAttribute('aria-pressed');
      }
      continue;
    }
    const explicit = Number(line.dataset['listNumber']);
    let label: string;
    if (line.dataset['listLevel'] === '2') {
      parent ||= 1;
      child = explicit || child + 1;
      label = `${parent}.${child}`;
    } else {
      parent = explicit || parent + 1;
      child = 0;
      label = String(parent);
    }
    if (marker) {
      if (marker.dataset['listMarker'] !== label) marker.dataset['listMarker'] = label;
      if (interactive) {
        if (!marker.hasAttribute('tabindex')) {
          marker.tabIndex = 0;
          marker.setAttribute('role', 'button');
          marker.setAttribute('aria-pressed', 'false');
        }
        const accessibleLabel = `Номер пункта ${label}`;
        if (marker.getAttribute('aria-label') !== accessibleLabel) marker.setAttribute('aria-label', accessibleLabel);
      }
      const size = line.dataset['listMarkerSize'] ?? '';
      const fontSize = paperReceiptFontSizes.includes(size) ? size : '';
      if (marker.style.fontSize !== fontSize) marker.style.fontSize = fontSize;
    }
  }
}

Quill.register(new Parchment.StyleAttributor('size', 'font-size', {
  scope: Parchment.Scope.INLINE,
  whitelist: paperReceiptFontSizes,
}), true);

class PaperReceiptColor extends ColorAttributor {
  override value(node: HTMLElement): string {
    const color = super.value(node);
    if (/^#[0-9a-f]{6}$/i.test(color)) return color;
    if (!color || !node.isConnected) return '';

    // Word can paste named CSS colors, which Quill's attributor leaves unchanged.
    const resolved = node.ownerDocument.defaultView?.getComputedStyle(node).color ?? '';
    const rgb = /^rgb\((\d{1,3}),\s*(\d{1,3}),\s*(\d{1,3})\)$/.exec(resolved);
    return rgb ? '#' + rgb.slice(1).map(channel => Number(channel).toString(16).padStart(2, '0')).join('') : '';
  }
}

Quill.register(new PaperReceiptColor('color', 'color', {scope: Parchment.Scope.INLINE}), true);

export const paperReceiptTableBorders = [
  {value: '', label: 'Сплошные'},
  {value: 'dashed', label: 'Штриховые'},
  {value: 'dotted', label: 'Точечные'},
  {value: 'transparent', label: 'Прозрачные'},
] as const;

Quill.register(new Parchment.ClassAttributor('tableBorder', 'ql-table-border', {
  scope: Parchment.Scope.BLOCK,
  whitelist: paperReceiptTableBorders.map(border => border.value).filter(Boolean),
}));

export const paperReceiptTableDimensionLimit = 4096;

class PaperReceiptCellAttribute extends Parchment.Attributor {
  override canAdd(node: HTMLElement, value: unknown): boolean {
    return node.tagName === 'TD' && super.canAdd(node, value);
  }
}

Quill.register(new PaperReceiptCellAttribute('cellAlign', 'data-cell-align', {
  scope: Parchment.Scope.BLOCK, whitelist: paragraphAlignments,
}));
Quill.register(new PaperReceiptCellAttribute('cellList', 'data-cell-list', {
  scope: Parchment.Scope.BLOCK, whitelist: paragraphLists,
}));
Quill.register(new PaperReceiptCellAttribute('cellFirstLineIndent', 'data-cell-first-line-indent', {
  scope: Parchment.Scope.BLOCK, whitelist: firstLineIndentValues,
}));
Quill.register(new Parchment.Attributor('firstLineIndent', 'data-first-line-indent', {
  scope: Parchment.Scope.BLOCK, whitelist: firstLineIndentValues,
}));

// These wrappers render paragraphs without adding Quill line endings to the table cell.
class PaperReceiptParagraph extends Parchment.ParentBlot {
  static override blotName = 'receipt-paragraph';
  static override tagName = 'SPAN';
  static override className = 'paper-receipt__paragraph';
  static override scope = Parchment.Scope.INLINE_BLOT;
  static override allowedChildren = Block.allowedChildren;
  static override defaultChild = Break;
}

Quill.register(PaperReceiptParagraph);

export function paperReceiptCellParagraphs(cell: TableCell) {
  const legacyAlign = cell.formats()['align'] as string | undefined;
  const end = cell.length() - 1;
  const paragraphs = cell.descendants(PaperReceiptLineBreak).map(marker => {
    const {paragraphAlign, paragraphList, paragraphFirstLineIndent} = marker.formats();
    return {
      end: marker.offset(cell), align: paragraphAlign || legacyAlign || 'left',
      list: paragraphList || false, firstLineIndent: paragraphFirstLineIndent || false,
    };
  });
  paragraphs.push({
    end,
    align: cell.domNode.getAttribute('data-cell-align') || legacyAlign || 'left',
    list: cell.domNode.getAttribute('data-cell-list') || false,
    firstLineIndent: cell.domNode.getAttribute('data-cell-first-line-indent') || false,
  });
  return paragraphs;
}

class PaperReceiptCell extends TableCell {
  static override allowedChildren = [...Block.allowedChildren, PaperReceiptParagraph];

  override optimize(context: Record<string, unknown> | MutationRecord[], options?: Record<string, unknown>): void {
    super.optimize(Array.isArray(context) ? options ?? {} : context);
    if (!this.parent) return;

    const paragraphs = paperReceiptCellParagraphs(this);
    const children = this.children.map(child => child);
    const legacyAlign = this.formats()['align'] || 'left';
    const useWrappers = paragraphs.some(paragraph =>
      paragraph.list || paragraph.firstLineIndent || paragraph.align !== legacyAlign);
    if (!useWrappers) {
      children.forEach(child => {
        if (child instanceof PaperReceiptParagraph) child.unwrap();
      });
      return;
    }

    let wrappers: PaperReceiptParagraph[];
    if (children.length === paragraphs.length && children.every((child, index) =>
      child instanceof PaperReceiptParagraph && child.offset(this) === (paragraphs[index - 1]?.end ?? -1) + 1)) {
      wrappers = children as PaperReceiptParagraph[];
    } else {
      children.forEach(child => {
        if (child instanceof PaperReceiptParagraph) child.unwrap();
      });
      let wrapper = this.scroll.create(PaperReceiptParagraph.blotName) as PaperReceiptParagraph;
      this.moveChildren(wrapper);
      this.appendChild(wrapper);
      wrappers = [wrapper];
      let start = 0;
      for (const {end} of paragraphs.slice(0, -1)) {
        wrapper = wrapper.split(end + 1 - start, true) as PaperReceiptParagraph;
        wrappers.push(wrapper);
        start = end + 1;
      }
    }
    let number = 0;
    wrappers.forEach(({domNode}, index) => {
      const {align, list, firstLineIndent} = paragraphs[index];
      number = list === 'ordered' ? number + 1 : 0;
      const marker = number ? `${number}.` : list === 'bullet' ? '•' : '';
      if (domNode.dataset['align'] !== align) domNode.dataset['align'] = align;
      if (domNode.dataset['marker'] !== marker) domNode.dataset['marker'] = marker;
      domNode.toggleAttribute('data-indent-first-line', firstLineIndent === '1');
    });
  }
}

Quill.register(PaperReceiptCell, true);

const cellParagraphFormatSuffix = {
  align: 'Align',
  list: 'List',
  firstLineIndent: 'FirstLineIndent',
} as const;

const cellTextToggles = ['bold', 'italic', 'underline'] as const;
const cellTextFormats: readonly string[] = [...cellTextToggles, 'font', 'size', 'color'];
const listMarkerTypography: Record<string, string> = {
  bold: 'listMarkerBold', italic: 'listMarkerItalic', font: 'listMarkerFont', size: 'listMarkerSize',
};

export class PaperReceiptEditor extends Quill {
  selectedTableCells?: () => readonly TableCell[] | undefined;
  selectedListMarkerIndex?: () => number | undefined;

  getSelectedCellText() {
    return this.selectedTableCells?.()?.filter(cell => !cell.domNode.hidden).flatMap(cell => {
      let index = this.getIndex(cell);
      return this.getContents(index, cell.length() - 1).ops.flatMap(({insert, attributes}) => {
        const length = typeof insert === 'string' ? insert.length : 1;
        const span = {index, length, attributes};
        index += length;
        return typeof insert === 'string' || (insert && 'paperField' in insert) ? [span] : [];
      });
    });
  }

  override getFormat(indexOrRange?: number | Range, length = 0): Record<string, unknown> {
    const range = typeof indexOrRange === 'number' ? {index: indexOrRange, length}
      : indexOrRange ?? this.getSelection();
    if (!range) return {};

    const formats = super.getFormat(range);
    if (this.hasListMarkerSelection(range)) {
      for (const name of cellTextFormats) delete formats[name];
      for (const [name, attribute] of Object.entries(listMarkerTypography)) {
        if (formats[attribute]) formats[name] = name === 'bold' || name === 'italic' ? true : formats[attribute];
      }
      return formats;
    }
    const text = this.getSelectedCellText();
    if (text) {
      for (const name of cellTextToggles) {
        if (text.length && text.every(span => span.attributes?.[name] === true)) formats[name] = true;
        else delete formats[name];
      }
    }
    const paragraphs = this.selectedParagraphs(range);
    if (paragraphs.length && paragraphs.every(paragraph => paragraph.firstLineIndent === '1')) {
      formats['firstLineIndent'] = '1';
    } else {
      delete formats['firstLineIndent'];
    }
    if (paragraphs.some(paragraph => paragraph.cell)) {
      const first = paragraphs[0];
      for (const name of ['align', 'list'] as const) {
        if (first[name] && first[name] !== 'left' && paragraphs.every(paragraph => paragraph[name] === first[name])) {
          formats[name] = first[name];
        } else {
          delete formats[name];
        }
      }
    }
    return formats;
  }

  override format(name: string, value: unknown, source?: Parameters<Quill['format']>[2]): Delta {
    if (cellTextFormats.includes(name)) {
      const markerIndex = this.selectedListMarkerIndex?.();
      if (markerIndex !== undefined) {
        const attribute = listMarkerTypography[name];
        if (!attribute) return new Delta();
        const markerValue = value && (name === 'bold' || name === 'italic') ? '1' : value;
        return this.formatLine(markerIndex, 1, attribute, markerValue, source);
      }
      const text = this.getSelectedCellText();
      if (text) {
        const change = new Delta();
        let offset = 0;
        for (const {index, length} of text) {
          change.retain(index - offset).retain(length, {[name]: value || null});
          offset = index + length;
        }
        if (!change.ops.length) return change;
        this.history.cutoff();
        const applied = this.updateContents(change, source);
        this.history.cutoff();
        return applied;
      }
    }
    if (name !== 'align' && name !== 'list' && name !== 'firstLineIndent') return super.format(name, value, source);
    const range = this.getSelection(true);
    const paragraphs = this.selectedParagraphs(range);
    if (!paragraphs.some(paragraph => paragraph.cell)) return super.format(name, value, source);

    const change = new Delta();
    let offset = 0;
    for (const {index, cell, last} of paragraphs) {
      const suffix = cellParagraphFormatSuffix[name];
      const attribute = cell ? `${last ? 'cell' : 'paragraph'}${suffix}` : name;
      const setting = value || (cell && name === 'align' ? 'left' : null);
      change.retain(index - offset).retain(1, {[attribute]: setting});
      offset = index + 1;
    }
    const applied = this.updateContents(change, source);
    this.setSelection(range, Quill.sources.SILENT);
    return applied;
  }

  private hasListMarkerSelection(range: Range): boolean {
    return range.length === 0 && range.index === this.selectedListMarkerIndex?.();
  }

  private selectedParagraphs(range: Range) {
    const cells = this.selectedTableCells?.()?.filter(cell => !cell.domNode.hidden);
    const lines = cells?.length ? cells : this.getLines(range.index, Math.max(range.length, 1));
    const end = range.index + Math.max(range.length, 1);
    return lines.flatMap(line => {
      if (!(line instanceof Block)) return [];
      const index = this.getIndex(line);
      if (!(line instanceof TableCell)) {
        const {align, list, firstLineIndent} = line.formats();
        return [{index: index + line.length() - 1, cell: false, last: true, align, list, firstLineIndent}];
      }

      let start = index;
      return paperReceiptCellParagraphs(line).flatMap(paragraph => {
        const paragraphEnd = index + paragraph.end;
        const selected = Boolean(cells?.length) || (paragraphEnd >= range.index && start < end);
        start = paragraphEnd + 1;
        return selected ? [{
          ...paragraph, index: paragraphEnd, cell: true, last: paragraph.end === line.length() - 1,
        }] : [];
      });
    });
  }
}

class PaperReceiptCellDimension extends PaperReceiptCellAttribute {
  constructor(name: string, attribute: string, private readonly property: 'width' | 'height') {
    super(name, attribute, {scope: Parchment.Scope.BLOCK});
  }

  override canAdd(node: HTMLElement, value: unknown): boolean {
    return typeof value === 'string' && /^[1-9]\d{0,3}px$/.test(value)
      && Number(value.slice(0, -2)) <= paperReceiptTableDimensionLimit && super.canAdd(node, value);
  }

  override add(node: HTMLElement, value: string): boolean {
    if (!super.add(node, value)) return false;

    node.style[this.property] = value;
    return true;
  }

  override remove(node: HTMLElement): void {
    super.remove(node);
    node.style.removeProperty(this.property);
  }
}

const columnWidthAttribute = 'data-column-width';
Quill.register(new PaperReceiptCellDimension('tableColumnWidth', columnWidthAttribute, 'width'));
Quill.register(new PaperReceiptCellDimension('tableRowHeight', 'data-row-height', 'height'));

export const paperReceiptTableAlignments = [
  {value: 'left', label: 'По левому краю'},
  {value: 'center', label: 'По центру'},
  {value: 'right', label: 'По правому краю'},
] as const;

Quill.register(new PaperReceiptCellAttribute('tableAlignment', 'data-table-alignment', {
  scope: Parchment.Scope.BLOCK,
  whitelist: paperReceiptTableAlignments.map(alignment => alignment.value),
}));

export const paperReceiptVerticalAlignments = [
  {value: 'top', label: 'По верхнему краю'},
  {value: 'middle', label: 'По центру'},
  {value: 'bottom', label: 'По нижнему краю'},
] as const;

Quill.register(new PaperReceiptCellAttribute('tableVerticalAlign', 'data-table-vertical-align', {
  scope: Parchment.Scope.BLOCK,
  whitelist: paperReceiptVerticalAlignments.map(alignment => alignment.value),
}));

class PaperReceiptCellSpan extends PaperReceiptCellAttribute {
  override canAdd(node: HTMLElement, value: unknown): boolean {
    return typeof value === 'string' && /^[1-9]\d{0,2}$/.test(value) && Number(value) > 1
      && super.canAdd(node, value);
  }
}

Quill.register(new PaperReceiptCellSpan('tableColSpan', 'data-table-col-span', {scope: Parchment.Scope.BLOCK}));
Quill.register(new PaperReceiptCellSpan('tableRowSpan', 'data-table-row-span', {scope: Parchment.Scope.BLOCK}));

export interface PaperPdfMargins { top: number; right: number; bottom: number; left: number; }

export function paperPdfMargins(operations: Op[], certificate: boolean): PaperPdfMargins {
  const insert = operations[0]?.insert;
  if (insert && typeof insert === 'object' && 'pageMargins' in insert) {
    return {...insert['pageMargins'] as PaperPdfMargins};
  }
  return certificate ? {top: 10, right: 10, bottom: 10, left: 20} : {top: 16, right: 16, bottom: 16, left: 16};
}

export function isPaperPdfMargins(operation: Op): boolean {
  return !!operation.insert && typeof operation.insert === 'object' && 'pageMargins' in operation.insert;
}

export function setPaperReceiptPdfWidth(editor: Quill, margins?: PaperPdfMargins): void {
  const host = editor.container;
  if (!margins) {
    delete host.dataset['pdfContentWidth'];
    host.style.removeProperty('--receipt-pdf-width');
    host.style.removeProperty('--receipt-pdf-margins');
    host.style.removeProperty('--receipt-pdf-image-height');
    return;
  }
  const millimeters = 210 - margins.left - margins.right;
  host.dataset['pdfContentWidth'] = String(millimeters);
  host.style.setProperty('--receipt-pdf-width', `${millimeters}mm`);
  host.style.setProperty('--receipt-pdf-margins', `${margins.top}mm ${margins.right}mm ${margins.bottom}mm ${margins.left}mm`);
  host.style.setProperty('--receipt-pdf-image-height', `${Math.min(250, 297 - margins.top - margins.bottom)}mm`);
  for (const table of editor.root.querySelectorAll('table')) {
    const blot = Quill.find(table);
    if (blot instanceof PaperReceiptTable) blot.updateLayout();
  }
}

function displayTableSpans(rows: HTMLTableCellElement[][], automaticWidth: string, layoutWidths?: string[]): void {
  const covered = new Set<HTMLTableCellElement>();
  rows.forEach((row, rowIndex) => row.forEach((cell, columnIndex) => {
    let columns = Number(cell.dataset['tableColSpan']) || 1;
    let height = Number(cell.dataset['tableRowSpan']) || 1;
    if (!covered.has(cell) && (columns > 1 || height > 1)) {
      const rectangle = rows.slice(rowIndex, rowIndex + height)
        .map(other => other.slice(columnIndex, columnIndex + columns));
      const rest = rectangle.flat().slice(1);
      if (rectangle.length === height && rectangle.every(cells => cells.length === columns)
        && rest.every(other => !covered.has(other) && !other.textContent && !other.querySelector(':not(br)'))) {
        rest.forEach(other => covered.add(other));
      } else {
        columns = height = 1;
      }
    }
    const hidden = covered.has(cell);
    for (const [attribute, value] of [
      ['colspan', !hidden && columns > 1 ? String(columns) : null],
      ['rowspan', !hidden && height > 1 ? String(height) : null],
      ['hidden', hidden ? '' : null],
    ] as const) {
      if (value === null) {
        if (cell.hasAttribute(attribute)) cell.removeAttribute(attribute);
      } else if (cell.getAttribute(attribute) !== value) {
        cell.setAttribute(attribute, value);
      }
    }
    const widths = columns > 1 && !hidden
      ? layoutWidths?.slice(columnIndex, columnIndex + columns) ??
        rows[0].slice(columnIndex, columnIndex + columns).map(other => other.getAttribute(columnWidthAttribute) || automaticWidth)
      : [];
    const columnWidth = layoutWidths?.[columnIndex] ?? '';
    if (cell.style.getPropertyValue('--receipt-layout-cell-width') !== columnWidth) {
      cell.style.setProperty('--receipt-layout-cell-width', columnWidth);
    }
    const width = widths.length && widths.every(Boolean) ? `calc(${widths.join(' + ')})` : '';
    if (cell.style.getPropertyValue('--receipt-merged-width') !== width) {
      cell.style.setProperty('--receipt-merged-width', width);
    }
  }));
}

class PaperReceiptTable extends TableContainer {
  override optimize(context: Record<string, unknown>): void {
    super.optimize(context);
    this.updateLayout();
  }

  updateLayout(): void {
    const table = this.domNode as HTMLTableElement;
    const rows = Array.from(table.rows, row => Array.from(row.cells));
    const columns = rows[0] ?? [];
    if (table.closest('.templates__editor')) {
      const widths = columns.map((_, index) =>
        rows.map(row => row[index]?.getAttribute(columnWidthAttribute)).find(Boolean));
      const specified = widths.reduce((sum, width) => sum + (width ? Number.parseFloat(width) : 0), 0);
      const automatic = widths.filter(width => !width).length;
      const automaticWidth = `max(0px, (100cqi - ${specified}px) / ${automatic})`;
      this.applyLayout(table, rows, '', widths.map(width => width ?? automaticWidth),
        automatic ? `max(100cqi, ${specified}px)` : `${specified}px`);
      return;
    }

    let automaticColumns = 0;
    let explicitWidth = 0;
    for (const cell of columns) {
      const width = cell.getAttribute(columnWidthAttribute);
      if (width) explicitWidth += Number(width.slice(0, -2));
      else automaticColumns++;
    }

    // Fixed table layout keeps automatic columns at their original share of the editor.
    const automaticWidth = explicitWidth ? `calc(100cqi / ${columns.length})` : '';
    const millimeters = Number(table.closest<HTMLElement>('[data-pdf-content-width]')?.dataset['pdfContentWidth']);
    const pageWidth = millimeters * 96 / 25.4;
    const pdfWidths = pageWidth > 0 && columns.length > 0
      ? columns.map((_, index) => {
          const width = rows.map(row => row[index]?.getAttribute(columnWidthAttribute)).find(Boolean);
          return width ? Number.parseFloat(width) : 0;
        })
      : undefined;
    let pdfTableWidth: number | undefined;
    if (pdfWidths) {
      const specified = pdfWidths.reduce((total, width) => total + width, 0);
      const automatic = pdfWidths.filter(width => !width).length;
      const fallback = automatic ? Math.max((pageWidth - specified) / automatic, pageWidth / pdfWidths.length) : 0;
      const requested = specified + automatic * fallback;
      pdfTableWidth = Math.min(pageWidth, requested);
      const scale = pdfTableWidth / requested;
      pdfWidths.forEach((width, index) => { pdfWidths[index] = (width || fallback) * scale; });
    }
    const tableWidth = pdfTableWidth !== undefined ? `${pdfTableWidth}px` : explicitWidth
      ? `calc(${explicitWidth}px + 100cqi * ${automaticColumns} / ${columns.length})` : '';
    this.applyLayout(table, rows, automaticWidth, pdfWidths?.map(width => `${width}px`), tableWidth);
  }

  private applyLayout(
    table: HTMLTableElement,
    rows: HTMLTableCellElement[][],
    automaticWidth: string,
    layoutWidths: string[] | undefined,
    tableWidth: string,
  ): void {
    displayTableSpans(rows, automaticWidth, layoutWidths);
    for (const [index, row] of Array.from(table.rows).entries()) {
      const cells = rows[index];
      const height = cells.some(cell => cell.hidden || cell.rowSpan > 1)
        ? cells.find(cell => cell.dataset['rowHeight'])?.dataset['rowHeight'] ?? '' : '';
      if (row.style.height !== height) row.style.height = height;
    }
    for (const [property, value] of [
      ['--receipt-auto-column-width', automaticWidth],
      ['--receipt-table-width', tableWidth],
    ]) {
      // Quill observes styles, so writing the same value here would retrigger optimization.
      if (table.style.getPropertyValue(property) !== value) table.style.setProperty(property, value);
    }
  }
}

Quill.register('formats/table-container', PaperReceiptTable, true);

export const paperReceiptFormats = [
  'bold', 'italic', 'underline', 'font', 'size', 'color', 'list', 'align', 'link', 'table', 'tableBorder', 'image', 'paperField',
  'listNumber', 'listLevel', ...paperReceiptMarkerFormatNames,
  'table-container', 'tableColumnWidth', 'tableRowHeight', 'tableAlignment', 'tableVerticalAlign', 'tableColSpan', 'tableRowSpan',
  PaperReceiptLineBreak.blotName,
  PaperReceiptParagraph.blotName, 'cellAlign', 'cellList', 'firstLineIndent', 'cellFirstLineIndent',
];

export const paperReceiptDocumentFormats = [...paperReceiptFormats, PaperReceiptPageBreak.blotName];

export const paperReceiptImageTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
export const paperReceiptImageLimit = 512 * 1024;
export const paperReceiptSizeLimit = 2 * 1024 * 1024;

export function isPaperReceiptImage(value: string): boolean {
  if (value.length > Math.ceil(paperReceiptImageLimit / 3) * 4 + 23) return false;
  const match = /^data:image\/(png|jpeg|gif|webp);base64,([A-Za-z0-9+/]+={0,2})$/.exec(value);
  if (!match) return false;
  const [, format, encoded] = match;
  if (encoded.length % 4 !== 0) return false;
  const padding = encoded.endsWith('==') ? 2 : Number(encoded.endsWith('='));
  if (encoded.length / 4 * 3 - padding > paperReceiptImageLimit) return false;

  const header = atob(encoded.slice(0, 16));
  switch (format) {
    case 'png': return header.startsWith('\x89PNG\r\n\x1a\n');
    case 'jpeg': return header.startsWith('\xff\xd8\xff');
    case 'gif': return header.startsWith('GIF87a') || header.startsWith('GIF89a');
    case 'webp': return header.startsWith('RIFF') && header.slice(8) === 'WEBP';
    default: return false;
  }
}

export function setPaperReceiptContents(editor: Quill, operations: Op[]): void {
  editor.setContents(operations.filter(operation => !isPaperPdfMargins(operation)).map(operation => {
    const source = operation.attributes;
    if (!source || (!('header' in source) && !('table' in source) && source['list'] !== 'ordered')) return operation;

    // Quill initially treats the first line as a paragraph. Create the cell before applying its attributes.
    const {table, list, ...attributes} = source;
    delete attributes['header'];
    return {...operation, attributes: {
      ...(table === undefined ? {} : {table}), ...(list === undefined ? {} : {list}), ...attributes,
    }};
  }));
  updatePaperReceiptListMarkers(editor.root);
}
