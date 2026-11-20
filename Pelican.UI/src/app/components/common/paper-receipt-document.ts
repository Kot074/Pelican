import Quill, {Parchment, type Op} from 'quill';
import Embed from 'quill/blots/embed.js';

export interface PaperReceiptField {
  key: string;
  label: string;
}

export interface PaperReceiptDocument {
  operations: Op[];
  fields?: PaperReceiptField[];
}

class PaperField extends Embed {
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

export const paperReceiptFormats = ['bold', 'italic', 'underline', 'font', 'list', 'align', 'link', 'table', 'image', 'paperField'];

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
