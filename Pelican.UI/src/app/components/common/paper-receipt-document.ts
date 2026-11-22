import Quill, {Parchment, type Op} from 'quill';
import Embed from 'quill/blots/embed.js';
import {ColorAttributor} from 'quill/formats/color.js';
import Image from 'quill/formats/image.js';

export interface PaperReceiptField {
  key: string;
  label: string;
}

export interface PaperReceiptDocument {
  operations: Op[];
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

class PaperReceiptCellDimension extends Parchment.Attributor {
  constructor(name: string, attribute: string, private readonly property: 'width' | 'height') {
    super(name, attribute, {scope: Parchment.Scope.BLOCK});
  }

  override canAdd(node: HTMLElement, value: unknown): boolean {
    return node.tagName === 'TD' && typeof value === 'string' && /^[1-9]\d{0,3}px$/.test(value)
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

Quill.register(new PaperReceiptCellDimension('tableColumnWidth', 'data-column-width', 'width'));
Quill.register(new PaperReceiptCellDimension('tableRowHeight', 'data-row-height', 'height'));

export const paperReceiptFormats = [
  'bold', 'italic', 'underline', 'font', 'size', 'color', 'list', 'align', 'link', 'table', 'tableBorder', 'image', 'paperField',
  'tableColumnWidth', 'tableRowHeight',
];

export const paperReceiptImageTypes = ['image/png', 'image/jpeg', 'image/gif', 'image/webp'];
export const paperReceiptImageLimit = 512 * 1024;
export const paperReceiptSizeLimit = 2 * 1024 * 1024;

export function isPaperReceiptImage(value: string): boolean {
  return value.length <= Math.ceil(paperReceiptImageLimit / 3) * 4 + 23
    && /^data:image\/(png|jpeg|gif|webp);base64,[A-Za-z0-9+/]+=*$/.test(value);
}

export function setPaperReceiptContents(editor: Quill, operations: Op[]): void {
  editor.setContents(operations.map(operation => {
    if (!operation.attributes || !('header' in operation.attributes)) return operation;
    const attributes = {...operation.attributes};
    delete attributes['header'];
    return {...operation, attributes};
  }));
}
