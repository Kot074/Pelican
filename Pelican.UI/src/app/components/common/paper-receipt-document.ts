import Quill, {Parchment, type Op} from 'quill';
import {BlockEmbed} from 'quill/blots/block.js';
import Embed from 'quill/blots/embed.js';
import {ColorAttributor} from 'quill/formats/color.js';
import Image from 'quill/formats/image.js';
import {TableContainer} from 'quill/formats/table.js';

export interface PaperReceiptField {
  key: string;
  label: string;
}

export interface PaperReceiptDocument {
  operations: Op[];
  documentOperations?: Op[];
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
    node.textContent = `{{${key}}}`;
    return node;
  }

  static override value(node: HTMLElement): string {
    return node.dataset['paperField'] ?? '';
  }
}

Quill.register(PaperField);

export class PaperReceiptLineBreak extends Embed {
  static override blotName = 'lineBreak';
  static override tagName = 'span';
  static override className = 'paper-receipt__line-break';

  static override create(): HTMLElement {
    const node = super.create() as HTMLElement;
    node.appendChild(node.ownerDocument.createElement('br'));
    return node;
  }

  static override value(): true {
    return true;
  }

  override position(index: number): [Node, number] {
    // The right guard keeps the caret on the new line even at the end of the cell.
    return index === 0 ? [this.leftGuard, 0] : [this.rightGuard, this.rightGuard.length];
  }

  html(): string {
    return `<span class="${PaperReceiptLineBreak.className}"><br></span>`;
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

Quill.register(new Parchment.StyleAttributor('size', 'font-size', {
  scope: Parchment.Scope.INLINE,
  whitelist: paperReceiptFontSizes,
}), true);

class PaperReceiptColor extends ColorAttributor {
  override value(node: HTMLElement): string {
    const color = super.value(node);
    return /^#[0-9a-f]{6}$/i.test(color) ? color : '';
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

function displayTableSpans(rows: HTMLTableCellElement[][], automaticWidth: string): void {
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
      ? rows[0].slice(columnIndex, columnIndex + columns).map(other => other.getAttribute(columnWidthAttribute) || automaticWidth)
      : [];
    const width = widths.length && widths.every(Boolean) ? `calc(${widths.join(' + ')})` : '';
    if (cell.style.getPropertyValue('--receipt-merged-width') !== width) {
      cell.style.setProperty('--receipt-merged-width', width);
    }
  }));
}

class PaperReceiptTable extends TableContainer {
  override optimize(context: Record<string, unknown>): void {
    super.optimize(context);

    const table = this.domNode as HTMLTableElement;
    const rows = Array.from(table.rows, row => Array.from(row.cells));
    const columns = rows[0] ?? [];
    let automaticColumns = 0;
    let explicitWidth = 0;
    for (const cell of columns) {
      const width = cell.getAttribute(columnWidthAttribute);
      if (width) explicitWidth += Number(width.slice(0, -2));
      else automaticColumns++;
    }

    // Fixed table layout keeps automatic columns at their original share of the editor.
    const automaticWidth = explicitWidth ? `calc(100cqi / ${columns.length})` : '';
    displayTableSpans(rows, automaticWidth);
    for (const [index, row] of Array.from(table.rows).entries()) {
      const cells = rows[index];
      const height = cells.some(cell => cell.hidden || cell.rowSpan > 1)
        ? cells.find(cell => cell.dataset['rowHeight'])?.dataset['rowHeight'] ?? '' : '';
      if (row.style.height !== height) row.style.height = height;
    }
    const tableWidth = explicitWidth
      ? `calc(${explicitWidth}px + 100cqi * ${automaticColumns} / ${columns.length})` : '';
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
  'table-container', 'tableColumnWidth', 'tableRowHeight', 'tableAlignment', 'tableVerticalAlign', 'tableColSpan', 'tableRowSpan',
  PaperReceiptLineBreak.blotName,
];

export const paperReceiptDocumentFormats = [...paperReceiptFormats, PaperReceiptPageBreak.blotName];

export const paperReceiptImageTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
export const paperReceiptImageLimit = 512 * 1024;
export const paperReceiptSizeLimit = 2 * 1024 * 1024;

export function isPaperReceiptImage(value: string): boolean {
  return value.length <= Math.ceil(paperReceiptImageLimit / 3) * 4 + 23
    && /^data:image\/(png|jpeg|gif|webp);base64,[A-Za-z0-9+/]+=*$/.test(value);
}

export function setPaperReceiptContents(editor: Quill, operations: Op[]): void {
  editor.setContents(operations.map(operation => {
    const source = operation.attributes;
    if (!source || (!('header' in source) && !('table' in source))) return operation;

    // Quill initially treats the first line as a paragraph. Create the cell before applying its attributes.
    const {table, ...attributes} = source;
    delete attributes['header'];
    return {...operation, attributes: table === undefined ? attributes : {table, ...attributes}};
  }));
}
