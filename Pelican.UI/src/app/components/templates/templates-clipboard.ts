import {paperReceiptImageTypes} from '../common/paper-receipt-document';

export interface TemplateClipboard {
  text?: string;
  html?: string;
  files: File[];
}

export async function readTemplateClipboard(): Promise<TemplateClipboard> {
  const data: TemplateClipboard = {files: []};
  if (!navigator.clipboard.read) {
    data.text = await navigator.clipboard.readText();
    return data;
  }

  for (const item of await navigator.clipboard.read()) {
    if (!data.text && item.types.includes('text/plain')) data.text = await (await item.getType('text/plain')).text();
    if (!data.html && item.types.includes('text/html')) data.html = await (await item.getType('text/html')).text();
    const imageType = item.types.find(type => paperReceiptImageTypes.includes(type));
    if (imageType) {
      data.files.push(new File([await item.getType(imageType)], 'clipboard-image', {type: imageType}));
    }
  }
  return data;
}

export async function writeTemplateClipboard({html, text}: {html: string; text: string}): Promise<void> {
  if (typeof ClipboardItem === 'undefined' || !navigator.clipboard.write) {
    await navigator.clipboard.writeText(text);
    return;
  }

  await navigator.clipboard.write([new ClipboardItem({
    'text/plain': new Blob([text], {type: 'text/plain'}),
    'text/html': new Blob([html], {type: 'text/html'}),
  })]);
}
